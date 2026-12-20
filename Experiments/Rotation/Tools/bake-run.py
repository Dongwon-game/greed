"""Extract the ACCAD C03 Vicon take, using only the bvh data in the official archive."""
from pathlib import Path
from zipfile import ZipFile
import hashlib
import json
import sys
import numpy as np

def decode(raw):
    text, frames = raw.decode("ascii").split("MOTION")
    skeleton, stack, name = [], [], None
    for line in text.splitlines():
        words = line.strip().split()
        if not words:
            continue
        if words[0] in ("JOINT","ROOT"):
            name=words[1]
        elif words[0]=="End":
            name=stack[-1]+"End"
        elif words[0]=="{":
            stack.append(name)
        elif words[0]=="}":
            stack.pop()
        elif words[0]=="OFFSET":
            skeleton.append((name, stack[-2] if len(stack)>1 else None, np.array(words[1:],float)))
        elif words[0]=="CHANNELS":
            assert words[-3:]==["Zrotation","Xrotation","Yrotation"]
    rows=frames.strip().splitlines()
    data=np.array([row.split() for row in rows[2:] if row.strip()],float)
    assert len(data)==int(rows[0].split()[-1]) and abs(float(rows[1].split()[-1])-1/30)<1e-6
    rot,xyz={},{}
    i=3
    for name,parent,offset in skeleton:
        if parent:
            xyz[name]=xyz[parent]+rot[parent]@offset
        else:
            xyz[name]=data[:,:3]
        if name.endswith('End'):continue
        R=np.broadcast_to(np.eye(3),(len(data),3,3))
        for axis in (2,0,1):
            a,b=(axis+1)%3,(axis+2)%3
            c=np.cos(np.deg2rad(data[:,i]))
            s=np.sin(np.deg2rad(data[:,i]))
            i+=1
            M=np.broadcast_to(np.eye(3),R.shape).copy()
            M[:,a,a]=M[:,b,b]=c
            M[:,a,b]=-s
            M[:,b,a]=s
            R=R@M
        rot[name]=rot[parent]@R if parent else R
    assert i==data.shape[1]
    forward=xyz['Hips'][-1]-xyz['Hips'][0]
    forward[1]=0
    forward/=np.linalg.norm(forward)
    up=np.array([0,1,0])
    basis=np.stack([np.cross(up,forward),up,forward],axis=1)
    return {key:pos@basis*.01 for key,pos in xyz.items()}

ARCHIVE_SHA256 = "1cd26aeac2ee7f20e3c0fe5082e633201bb136a714ae8f684a4f34c4421f4627"


def read(path):
    if hashlib.sha256(Path(path).read_bytes()).hexdigest() != ARCHIVE_SHA256:
        raise ValueError("Expected the ACCAD Male1_bvh.zip described in OPEN-MOTION.txt")
    with ZipFile(path) as z:
        return decode(z.read("Male1_C03_Run.bvh"))

# Four detected foot strikes and the following left strike. Preserve differences
# between strides. The five samples after deceleration aren't used for the loop.
STRIKES = [0., 9.8, 19.4, 29., 39.2]


def unit(v):
    return v / np.linalg.norm(v, axis=1, keepdims=True)


def degrees(y, x):
    return np.rad2deg(np.arctan2(y, x))


def center(track, scale=1.):
    # Remove the slow start/stop trend, retaining within-stride asymmetry.
    return (track - np.polyval(np.polyfit(times, track, 1), times)) * scale


times = np.arange(41)


def curves(raw):
    x = {name: value[:len(times)] for name, value in raw.items()}
    hips = (x['LeftUpLeg'] + x['RightUpLeg']) * .5
    shoulders = x['LeftArm'] - x['RightArm']
    belt = x['LeftUpLeg'] - x['RightUpLeg']
    torso = x['Neck'] - hips
    look = x['HeadEnd'] - x['Neck']
    out = []

    def add(*xyz):
        out.append(np.column_stack(xyz))

    # The GREED bind pose faces +Z, .L is on +X in both of these specific rigs.
    add(center(hips[:,0], .88), .798 + center(hips[:,1], .85), .016 + center(hips[:,2], .77))
    add(5 + center(degrees(torso[:,2],torso[:,1]), .3),
        center(degrees(-belt[:,2],belt[:,0])), center(degrees(belt[:,1],belt[:,0])))
    add(14 + center(degrees(torso[:,2],torso[:,1])),
        center(degrees(-shoulders[:,2],shoulders[:,0])), center(degrees(-torso[:,0],torso[:,1])))
    add(4 + center(degrees(look[:,2],look[:,1]), .63),
        center(degrees(-shoulders[:,2],shoulders[:,0]), .18), center(degrees(-look[:,0],look[:,1]), .65))

    for side, sign in [('Left',1), ('Right',-1)]:
        def bone(name):
            return x[side+name]

        add(unit(bone('ForeArm')-bone('Arm')))
        add(unit(bone('Hand')-bone('ForeArm')))
        add(unit(bone('HandEnd')-bone('Hand')))
        ankle = bone('Foot')
        relative = ankle-hips
        # Match the avatar proportions and move the two support tracks apart.
        add(.086*sign + center(relative[:,0], .68), ankle[:,1]*.875, relative[:,2]*.88)
        axis = unit(ankle-bone('UpLeg'))
        thigh = bone('Leg')-bone('UpLeg')
        add(unit(thigh-axis*np.sum(thigh*axis, axis=1, keepdims=True)))
        toe = bone('ToeBase')-ankle
        pitch = degrees(-toe[:,1],toe[:,2])-25.
        add(pitch*.86, 3*sign + center(degrees(toe[:,0],np.hypot(toe[:,1],toe[:,2])),.55), np.zeros(len(toe)))
    return np.column_stack(out)


def bake(source):
    channels = curves(read(source))
    keys = np.interp(times, [0,10,20,30,40], STRIKES)
    loop = np.stack([np.interp(keys, times, ch) for ch in channels.T],axis=1)
    # Crossfade the two endpoints with a short cosine window. Use circular
    # smoothing so the derivative at the wrap is continuous under cubic sampling.
    gap = loop[-1] - loop[0]
    window = (1 + np.cos(np.linspace(0, np.pi, 6))) * .25
    loop[:6] += window[:,None]*gap
    loop[-6:] -= window[::-1,None]*gap
    loop = loop[:-1]
    loop = .2*np.roll(loop,1,axis=0)+.6*loop+.2*np.roll(loop,-1,axis=0)
    assert loop.shape == (40,48) and np.isfinite(loop).all()
    rows = [json.dumps(row.round(6).tolist(),separators=(',',':'))[1:-1] for row in loop]
    return ('{\n"credit":"Open Motion Project by ACCAD/The Ohio State University, C03 Run, '
            'CC BY 3.0, adapted for GREED. See OPEN-MOTION.txt",\n"samples":[\n'
            + ',\n'.join(rows) + '\n]}\n')


if __name__ == '__main__':
    output = Path(__file__).resolve().parents[1] / "Source/Resources/AccadRun.json"
    output.write_bytes(bake(sys.argv[1]).encode('utf-8'))
