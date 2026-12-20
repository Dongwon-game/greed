"""Retarget the five ACCAD action takes to four short motion tracks for GREED."""
from pathlib import Path
from zipfile import ZipFile
import hashlib
import json
import runpy
import sys
import numpy as np

run = runpy.run_path(str(Path(__file__).with_name("bake-run.py")))
unit, degrees = run["unit"], run["degrees"]
times = np.linspace(0, 1, 31)
takes = {20: "Run2Jump2Walk", 24: "QuickSideStepLeft", 25: "QuickSideStepRight",
         26: "RunToCrouch", 27: "CrouchToRun"}


def sample(z, number, knots, frames):
    raw = run["decode"](z.read(f"Male1_C{number}_{takes[number]}.bvh"))
    keys = np.interp(times, knots, frames)
    result = {}
    for name, track in raw.items():
        if number in (24, 25):
            # decode aligns *travel* to Z. Restore facing, then reflect both
            # the skeleton and joint labels to match rear-view screen input.
            s = 1 if number == 24 else -1
            track = track[:, [2, 1, 0]] * [-s, 1, -s]
            if name.startswith("Left"):
                name = "Right" + name[4:]
            elif name.startswith("Right"):
                name = "Left" + name[5:]
        result[name] = np.column_stack([np.interp(keys, np.arange(len(v)), v) for v in track.T])
    return result


def curves(x, action):
    h = (x["LeftUpLeg"] + x["RightUpLeg"]) / 2
    belt = x["LeftUpLeg"] - x["RightUpLeg"]
    shoulders = x["LeftArm"] - x["RightArm"]
    torso, head = x["Neck"]-h, x["HeadEnd"]-x["Neck"]
    low = action == "duck"
    side = action in ("left", "right")
    jump = action == "jump"
    air = np.maximum(h[:, 1] - .92, 0) if jump else np.zeros_like(times)
    travel = np.zeros_like(times)
    if side:
        delta = h[:, 0] - h[0, 0]
        assert delta[-1] * (-1 if action == "left" else 1) > 1.
        travel = .66 * delta / abs(delta[-1])
    height = (h[:, 1]-air)*.865
    if low:
        height = .36 + np.maximum(h[:, 1]-.32, 0)*.74
    out = []

    def add(*values):
        out.append(np.column_stack(values))

    pitch = degrees(torso[:, 2], torso[:, 1])
    roll = degrees(-torso[:, 0], torso[:, 1])
    yaw = degrees(-shoulders[:, 2], shoulders[:, 0])
    add(travel, height, air*1.99)
    add(.25*pitch, degrees(-belt[:, 2], belt[:, 0])*.8, degrees(belt[:, 1], belt[:, 0])*.6)
    add(np.clip(pitch + (22 if low else 2), 6, 64), yaw, roll*.85)
    add(np.clip(degrees(head[:, 2], head[:, 1])*.6, -8, 20), yaw*.27,
        degrees(-head[:, 0], head[:, 1])*.45)
    for limb, sign in (("Left", 1), ("Right", -1)):
        def bone(name):
            return x[limb+name]

        add(unit(bone("ForeArm")-bone("Arm")))
        add(unit(bone("Hand")-bone("ForeArm")))
        add(unit(bone("HandEnd")-bone("Hand")))
        ankle = bone("Foot")
        offset = ankle-h
        lateral = offset[:, 0]*(.57 if side else .78)
        add(sign*np.maximum(.067, lateral*sign), (ankle[:, 1]-air)*.875, offset[:, 2]*.86)
        axis = unit(ankle-bone("UpLeg"))
        thigh = bone("Leg")-bone("UpLeg")
        add(unit(thigh-axis*np.sum(thigh*axis, axis=1, keepdims=True)))
        toe = bone("ToeBase")-ankle
        add(np.clip(degrees(-toe[:, 1], toe[:, 2])-25., -15, 76),
            np.clip(degrees(toe[:, 0], np.hypot(toe[:, 1], toe[:, 2]))*.6, -24, 24),
            np.zeros_like(times))
    return np.column_stack(out)


def bake(path):
    if hashlib.sha256(Path(path).read_bytes()).hexdigest() != run["ARCHIVE_SHA256"]:
        raise ValueError("Expected the ACCAD Male1_bvh.zip described in OPEN-MOTION.txt")
    with ZipFile(path) as z:
        leap = sample(z, 20, [0, .06, .40, .73, .86, 1], [27, 31, 39, 46, 52, 56])
        down = sample(z, 26, [0, .22, .38, .55], [55, 74, 82, 84])
        up = sample(z, 27, [.34, .50, .68, .82, 1], [25, 28, 35, 40, 47])
        blend = np.clip((times[:, None]-.34)/.21, 0, 1)
        blend = blend*blend*(3-2*blend)
        duck = {k: down[k]*(1-blend)+up[k]*blend for k in down}
        left = sample(z, 24, [0, .12, .25, .39, .58, 1], [29, 36, 42, 49, 53, 56])
        right = sample(z, 25, [0, .12, .25, .39, .58, 1], [32, 40, 46, 54, 58, 63])
    data = np.vstack([curves(leap, "jump"), curves(duck, "duck"),
                      curves(left, "left"), curves(right, "right")])
    assert data.shape == (124, 48) and np.isfinite(data).all()
    rows = [json.dumps(row.round(6).tolist(), separators=(',', ':'))[1:-1] for row in data]
    return ('{\n"credit":"Open Motion Project by ACCAD/The Ohio State University, C20 C24-C27, '
            'CC BY 3.0, adapted for GREED. See OPEN-MOTION.txt",\n"samples":[\n'
            + ',\n'.join(rows) + '\n]}\n')


if __name__ == "__main__":
    output = Path(__file__).resolve().parents[1] / "Source/Resources/AccadActions.json"
    output.write_bytes(bake(sys.argv[1]).encode("utf-8"))
