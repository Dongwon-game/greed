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

            public readonly bool Previous;

            public StrideSample(float cycles,bool previous)
            {
                Previous=previous;
                if (values==null)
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

        void CaptureBody(StrideSample sample,float push)
        {
            var pelvis=sample.At(0);
            var belt=sample.At(1);
            var shoulders=sample.At(2);
            var gaze=sample.At(3);
            if(sample.Previous)
            {
                belt.z*=.56f;
                shoulders.y*=1.24f;
            }
            else
            {
                // Keep the actor's asymmetric contacts. The close chase camera
                // magnifies vertical travel and the belt amplifies pelvic roll.
                var center=new Vector3(0,.798f,.016f);
                pelvis=center+Vector3.Scale(pelvis-center,new Vector3(.80f,.67f,.74f));
                belt.y*=.65f;
                belt.z*=.36f;
                shoulders.x=Mathf.Lerp(14,shoulders.x,.70f);
                shoulders.z*=.72f;
                gaze=Vector3.Lerp(new Vector3(4,0,0),gaze,.46f);
            }
            float bank=push*9;
            var hipsQ=Quaternion.Euler(belt+new Vector3(0,5*push,-.28f*bank));
            var chestQ=Quaternion.Euler(shoulders+new Vector3(0,5*push,-1.28f*bank));
            var gazeQ=Quaternion.Euler(gaze+new Vector3(0,5*push,-.61f*bank));
            // Rig pivot is behind the midpoint of the two femurs.
            var offset=pelvis-new Vector3(0,restHips.y,0);
            offset+=Vector3.forward*.09f-hipsQ*(Vector3.forward*.09f);
            hips.localPosition=restHips+offset;
            hips.localRotation=hipsQ;
            spine.localRotation=Quaternion.Inverse(hipsQ)*chestQ;
            head.localRotation=Quaternion.Inverse(chestQ)*gazeQ;
        }

        private sealed partial class Leg
        {
            // C03 crosses a narrow footprint on the way into stance. Preserve its
            // recovery arc. During support, pin a single point under the forefoot.
            void Transfer(StrideSample sample,float phase,float sign,
                out Vector3 path,out float pitch,out float yaw,out float roll,out Vector3 knee)
            {
                int start=sign>0 ? 7 : 13;
                Vector3 ankle=sample.At(start);
                Vector3 rotation=sample.At(start+2);
                float lockFoot=1-Ease(.205f,.345f,phase)+Ease(.845f,1,phase);
                if(!sample.Previous)
                {
                    // Only soften the free leg. The support point below still
                    // travels back by exactly the distance the runner advances.
                    ankle.y-=.21f*Mathf.Max(0,ankle.y-.10f);
                    rotation.x-=.39f*Mathf.Max(0,rotation.x-70);
                }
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
                path=Vector3.Lerp(free,planted,lockFoot);
                pitch=pitchTarget;
                yaw=yawTarget;
                roll=Mathf.InverseLerp(-.06f,.176f,toe);
                knee=Vector3.Lerp(new Vector3(sign*.085f,0,1),sample.At(start+1),.8f);
            }
        }
    }
}
