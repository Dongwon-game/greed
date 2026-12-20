using System;
using UnityEngine;

namespace GreedLast
{
    internal sealed partial class GreedLastCorridorRunner
    {
        // Sample two recorded strides by distance, including across endless-room rebases.
        // Channels and the exact C03 source are documented by Tools/bake-run.py.
        [Serializable]
        sealed class StrideData
        {
            public float[] samples = null;
        }

        readonly struct StrideSample
        {
            const int Count=40, Channels=48;
            static float[] values;
            readonly int a,b,c,d;
            readonly float t;
            public readonly bool Live;

            public StrideSample(float cycles,bool previous)
            {
                Live=!previous;
                if (Live && values==null)
                {
                    var clip=Resources.Load<TextAsset>("AccadRun");
                    if(!clip)throw new InvalidOperationException("Missing ACCAD C03 Run");
                    var data=JsonUtility.FromJson<StrideData>(clip.text);
                    if(data?.samples?.Length!=Count*Channels)
                        throw new InvalidOperationException("Malformed ACCAD C03 Run");
                    values=data.samples;
                }
                float key=Mathf.Repeat(cycles,2)*20;
                int k=Mathf.FloorToInt(key);
                t=key-k;
                a=(k+Count-1)%Count*Channels;
                b=k%Count*Channels;
                c=(k+1)%Count*Channels;
                d=(k+2)%Count*Channels;
            }
            Vector3 Read(int i) => new Vector3(values[i],values[i+1],values[i+2]);

            public Vector3 At(int channel)
            {
                int i=channel*3;
                var v0=Read(a+i);
                var v1=Read(b+i);
                var v2=Read(c+i);
                var v3=Read(d+i);
                return v1+.5f*t*((v2-v0)+t*((2*v0-5*v1+4*v2-v3)+t*(3*(v1-v2)+v3-v0)));
            }
        }

        void CaptureBody(StrideSample sample,float weight,float push,float bank,float lean,float cut,float land)
        {
            var pelvis=sample.At(0);
            // The wide one-piece belt magnifies the performer's pelvic roll.
            var belt=sample.At(1);
            belt.z*=.56f;
            var shoulders=sample.At(2);
            shoulders.y*=1.24f;
            var hipsQ=Quaternion.Euler(belt+new Vector3(0,5*push,-.28f*bank));
            var chestQ=Quaternion.Euler(shoulders+new Vector3(7*land,5*push+14*lean,-1.28f*bank));
            var gazeQ=Quaternion.Euler(sample.At(3)+new Vector3(3*land,5*push,-.61f*bank));
            // Rig pivot is behind the midpoint of the two femurs.
            var offset=pelvis-new Vector3(0,restHips.y,0);
            offset.y-=.064f*Mathf.Abs(cut)+.067f*land;
            offset+=Vector3.forward*.09f-hipsQ*(Vector3.forward*.09f);
            hips.localPosition=Vector3.Lerp(hips.localPosition,restHips+offset,weight);
            hips.localRotation=Quaternion.Slerp(hips.localRotation,hipsQ,weight);
            spine.localRotation=Quaternion.Slerp(spine.localRotation,Quaternion.Inverse(hipsQ)*chestQ,weight);
            head.localRotation=Quaternion.Slerp(head.localRotation,Quaternion.Inverse(chestQ)*gazeQ,weight);
        }

        private sealed partial class Leg
        {
            // C03 crosses a narrow footprint on the way into stance. Preserve its
            // recovery arc. During support, pin a single point under the forefoot.
            void Transfer(StrideSample sample,float weight,float phase,float sign,
                ref Vector3 path,ref float pitch,ref float yaw,ref float roll,ref Vector3 knee)
            {
                int start=sign>0 ? 7 : 13;
                Vector3 ankle=sample.At(start);
                Vector3 rotation=sample.At(start+2);
                float lockFoot=1-Ease(.205f,.345f,phase)+Ease(.845f,1,phase);
                float plantedPitch=6-5*Ease(0,.085f,phase)+38*Ease(.085f,.25f,phase);
                // Approach the same pitch on either side of the loop.
                if(phase>.5f)plantedPitch=6;
                float pitchTarget=Mathf.Lerp(Mathf.Clamp(rotation.x,-16,111),plantedPitch,lockFoot);
                float yawTarget=Mathf.Lerp(rotation.y,sign*3,lockFoot);
                // Match the toe pivot of the planted sandal through the contact window.
                float toe=Mathf.Lerp(-.06f,.176f,Ease(-5,1,pitchTarget));
                Vector3 pivot=new Vector3(0,-bindFoot.y,toe);
                Quaternion shoe=Quaternion.Euler(pitchTarget,yawTarget,0);
                Vector3 free=ankle+shoe*pivot-Vector3.forward*toe;
                free.y=Mathf.Max(0,free.y);
                float mark=phase>.5f ? phase-1 : phase;
                Vector3 planted=new Vector3(sign*.044f,0,.135f-Cycle*mark);
                var target=Vector3.Lerp(free,planted,lockFoot);
                path=Vector3.Lerp(path,target,weight);
                pitch=Mathf.Lerp(pitch,pitchTarget,weight);
                yaw=Mathf.Lerp(yaw,yawTarget,weight);
                roll=Mathf.Lerp(roll,Mathf.InverseLerp(-.06f,.176f,toe),weight);
                knee=Vector3.Lerp(knee,sample.At(start+1),weight*.8f);
            }
        }
    }
}
