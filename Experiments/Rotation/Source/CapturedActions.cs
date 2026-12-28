using System;
using UnityEngine;
using Move = GreedLast.GreedLastAvoidanceType;

namespace GreedLast
{
    internal sealed partial class GreedLastCorridorRunner
    {
        internal Vector3 MotionOffset => root.localPosition;
        internal Vector3 HeadPoint => root.InverseTransformPoint(head.position);

        // Four non-looping clips. Time is the existing response clock. Only the
        // visual root moves sideways/up, never the lane, gate or scoring clock.
        readonly struct ActionSample
        {
            const int Keys=31, Channels=48;
            static float[] original,filtered;
            readonly float[] values;
            readonly int a,b,first;
            readonly float fraction,age;
            readonly bool mirror;
            public readonly bool Side,Low,Previous;
            public readonly float Weight,Bank,Lead;
            public readonly Vector3 Offset;

            // One symmetric pass on load. Never smooth across take boundaries
            // or accumulate frame-time lag on a new button press.
            static float[] FilterTakes(float[] raw)
            {
                var result=(float[])raw.Clone();
                for(int clip=0;clip<4;clip++)
                for(int key=1;key<Keys-1;key++)
                for(int ch=0;ch<Channels;ch++)
                {
                    int index=(clip*Keys+key)*Channels+ch;
                    float f=raw[index]*6+4*(raw[index-Channels]+raw[index+Channels]);
                    f+=raw[index-Mathf.Min(2,key)*Channels]+raw[index+Mathf.Min(2,Keys-1-key)*Channels];
                    result[index]=f/16;
                }
                return result;
            }

            public ActionSample(Move move,float direction,float t,bool flip,bool previous)
            {
                if(original==null)
                {
                    var file=Resources.Load<TextAsset>("AccadActions");
                    if(!file)throw new InvalidOperationException("Missing ACCAD actions");
                    var data=JsonUtility.FromJson<StrideData>(file.text);
                    if(data?.samples?.Length!=4*Keys*Channels)
                        throw new InvalidOperationException("Malformed ACCAD actions");
                    original=data.samples;
                    filtered=FilterTakes(original);
                }
                Previous=previous;
                values=previous?original:filtered;
                Low=move==Move.Slide;
                Side=move==Move.Twist;
                mirror=flip && !Side;
                Lead=mirror?-1:1;
                int clip=Side?(direction<0?2:3):Low?1:0;
                first=clip*Keys*Channels;
                age=Mathf.Clamp01(t);
                float key=age*(Keys-1);
                int i=Mathf.Min(Keys-2,Mathf.FloorToInt(key));
                a=first+i*Channels;
                b=a+Channels;
                fraction=key-i;
                Weight=Side?Pulse(0,.19f,.42f,1,t):Low?Pulse(0,.24f,.56f,1,t):Pulse(0,.18f,.69f,1,t);
                if(!previous)
                    Weight=Side?Pulse(0,.25f,.43f,1,t):Low?Pulse(0,.28f,.54f,1,t):Pulse(0,.23f,.65f,1,t);
                var motion=Read(values,0,a,b,fraction);
                float side=direction*(Pulse(0,.16f,.26f,.50f,t)-.56f*Pulse(.39f,.61f,.67f,.96f,t));
                Bank=Side?side*(previous?1:.76f):0;
                Offset=new Vector3(motion.x*(1-Ease(.43f,1,t)),motion.z,0);
            }

            static Vector3 Read(float[] values,int channel,int a,int b,float t)
            {
                int i=a+channel*3,j=b+channel*3;
                return Vector3.Lerp(new Vector3(values[i],values[i+1],values[i+2]),
                    new Vector3(values[j],values[j+1],values[j+2]),t);
            }

            public void Plant(float phase,float sign,Vector3 runningFoot,ref Vector3 foot,
                float pitch,float roll,ref float anklePitch,ref float rock)
            {
                // Predict the track point under the middle of this stance.
                // Subtract the moving hip so a planted foot can push sideways
                // without sliding along with it. No history or frame-rate lag.
                float mark=phase>.5f?phase-1:phase;
                float pin=Pulse(-.14f,.01f,.195f,.33f,mark)*Pulse(0,.16f,.80f,1,age);
                if(pin<=0)return;
                float mid=Mathf.Clamp01(age+(.10f-mark)*Cycle/(GreedLastRunCore.RunSpeedMetersPerSecond*.65f));
                float key=mid*(Keys-1);
                int i=Mathf.Min(Keys-2,Mathf.FloorToInt(key));
                int k=first+Channels*i;
                float travel=Side?Mathf.Lerp(values[k],values[k+Channels],key-i)*(1-Ease(.43f,1,mid)):0;
                float width=.044f+(Side?.091f:.065f)*Pulse(0,.25f,.45f,1,mid);
                float x=sign*Mathf.Clamp(width+sign*(travel-Offset.x),.035f,.29f);
                foot=Vector3.Lerp(foot,new Vector3(x,0,runningFoot.z),pin);
                anklePitch=Mathf.Lerp(anklePitch,pitch,pin);
                rock=Mathf.Lerp(rock,roll,pin);
            }

            public Vector3 At(int channel)
            {
                if(mirror && channel>=4)channel+=channel<10?6:-6;
                var v=Read(values,channel,a,b,fraction);
                if(!mirror || channel==0)return v;
                if(channel<4 || channel==9 || channel==15)return new Vector3(v.x,-v.y,-v.z);
                return new Vector3(-v.x,v.y,v.z);
            }
        }

        void ActionBody(ActionSample action,float steer)
        {
            float level=action.At(0).y;
            var waist=action.At(1);
            var upperBody=action.At(2);
            var gaze=action.At(3);
            if(!action.Previous)
            {
                // Limit the second dip from stopping in the source takes.
                // Keep the full crouch depth and the airborne trajectory.
                if(action.Side)level=Mathf.Lerp(.715f,level,.53f);
                else if(!action.Low)level+=.48f*Mathf.Max(0,.79f-level);
                waist.y*=.72f;
                waist.z*=.72f;
                upperBody.y*=.77f;
                upperBody.z*=.77f;
                gaze=Vector3.Lerp(new Vector3(4,0,0),gaze,.66f);
            }
            var belt=Quaternion.Euler(waist+new Vector3(0,0,-4*action.Bank));
            var chest=Quaternion.Euler(upperBody+new Vector3(0,steer*4+6*action.Bank,-steer*6-13*action.Bank));
            var look=Quaternion.Euler(gaze+new Vector3(0,0,-5*action.Bank));
            var pivot=Vector3.forward*.09f;
            var target=restHips+new Vector3(0,level-restHips.y,action.Low?-.10f:.015f)+pivot-belt*pivot;
            float w=action.Weight;
            hips.localPosition=Vector3.Lerp(hips.localPosition,target,w);
            hips.localRotation=Quaternion.Slerp(hips.localRotation,belt,w);
            spine.localRotation=Quaternion.Slerp(spine.localRotation,Quaternion.Inverse(belt)*chest,w);
            head.localRotation=Quaternion.Slerp(head.localRotation,Quaternion.Inverse(chest)*look,w);
        }

        private sealed partial class Leg
        {
            Vector3 anklePivot;
            internal void Collect(Transform[] rig,int i)
            {
                rig[i]=thigh;rig[i+1]=shin;rig[i+2]=foot;
            }
            internal void SetPivot(Vector3 pivot)
            {
                anklePivot=pivot;
                Sole=root.InverseTransformPoint(foot.position)+Quaternion.Inverse(root.rotation)*foot.rotation*pivot;
            }
            internal Vector3 Pivot => anklePivot;

            void ActionFoot(ActionSample action,float sign,float phase,ref Vector3 path,ref float pitch,
                ref float yaw,ref float roll,ref Vector3 knee)
            {
                int start=sign>0?7:13;
                var ankle=action.At(start);
                var angles=action.At(start+2);
                float rock=Ease(-5,1,angles.x);
                float toe=Mathf.Lerp(-.06f,.176f,rock);
                var pivot=new Vector3(0,-bindFoot.y,toe);
                var sole=ankle+Quaternion.Euler(angles)*pivot-Vector3.forward*toe;
                sole.y=Mathf.Max(0,sole.y);
                // The performer stops in the crouch and steps across a room in
                // the lateral takes. Keep forward leg drive from C03 in both.
                if(action.Side || action.Low)
                {
                    if(action.Side)sole.x=Mathf.Lerp(path.x,sole.x,.68f);
                    float carry=action.Side?.73f:.54f;
                    sole.z+=path.z*carry;
                    sole.y=Mathf.Lerp(sole.y,path.y*(action.Low?.24f:.76f),carry);
                    angles.x=Mathf.Lerp(angles.x,pitch,carry);
                    rock=Mathf.Lerp(rock,roll,carry);
                }
                else
                {
                    // The take ends in a walk. Tuck during flight and separate
                    // the landing feet to meet the continuing running stride.
                    float flight=action.Offset.y/.59f;
                    sole.x*=.75f;
                    sole.y+=flight*(sign==action.Lead?.20f:.11f);
                    if(sign!=action.Lead)sole.z-=.20f*flight;
                    sole.z=Mathf.Lerp(sole.z,path.z,.32f*(1-flight));
                }
                float w=action.Weight;
                var runningFoot=path;
                path=Vector3.Lerp(path,sole,w);
                float stancePitch=pitch,stanceRoll=roll;
                pitch=Mathf.Lerp(pitch,angles.x,w);
                yaw=Mathf.Lerp(yaw,angles.y,w);
                roll=Mathf.Lerp(roll,rock,w);
                if(!action.Previous && (action.Low || action.Side))
                    action.Plant(phase,sign,runningFoot,ref path,stancePitch,stanceRoll,ref pitch,ref roll);
                var pole=action.At(start+1);
                if(action.Low)pole.x*=.52f;
                pole.z=Mathf.Max(.55f,pole.z);
                knee=Vector3.Lerp(knee,pole,w*.8f);
            }
        }

        private sealed partial class Arm
        {
            internal void Collect(Transform[] rig,int i)
            {
                rig[i]=upper;rig[i+1]=elbow;rig[i+2]=wrist;
            }
        }

        // A second press can arrive during any pose. Capture the actual displayed
        // pose, including any unfinished blend, without queueing input or travel.
        readonly Transform[] joints=new Transform[17];
        readonly Quaternion[] snapshot=new Quaternion[17];
        Vector3 priorOffset,heldOffset,heldHips,heldLeft,heldRight;
        float blendTime=1,blendDuration=.15f,lastPhase=1,lastDirection;
        Move lastMove;
        bool wasHit,flipTake;

        void BeginAction(Move move,float t,float direction,bool hit,float dt,float lead,bool previous)
        {
            bool reset=lastRun<0 || dt<0 || dt>.14f || move==Move.None;
            bool restart=move!=lastMove || direction!=lastDirection || hit!=wasHit ||
                t<lastPhase-.0001f || (dt>.0001f && t<.001f);
            // A near-tied takeoff must not switch the leading knee in midair.
            if(reset || restart || lastPhase>=1)flipTake=lead<0;
            if(reset)blendTime=1;
            else if(lastMove!=Move.None && lastPhase<1 && restart)
            {
                if(!joints[0])
                {
                    joints[0]=hips;joints[1]=spine;joints[2]=head;
                    leftArm.Collect(joints,3);rightArm.Collect(joints,6);
                    leftLeg.Collect(joints,9);rightLeg.Collect(joints,12);
                    joints[15]=sashTop;joints[16]=sashEnd;
                }
                for(int i=0;i<joints.Length;i++)if(joints[i])snapshot[i]=joints[i].localRotation;
                heldHips=hips.localPosition;
                heldOffset=priorOffset;
                heldLeft=leftLeg.Pivot;
                heldRight=rightLeg.Pivot;
                // Keep the tap on its original clock. Give a cut back across
                // the centre more travel time than a small correction. This
                // also softens the landing if a tap interrupts an airborne pose.
                float reversal=move==Move.Twist ? Mathf.Max(0,-heldOffset.x*direction) : 0;
                float excursion=Mathf.Max(reversal,heldOffset.y*.8f);
                blendDuration=previous?.15f:.15f+.070f*Ease(.06f,.52f,excursion);
                blendTime=0;
            }
            else blendTime+=dt;
            lastMove=move;lastPhase=t;lastDirection=direction;wasHit=hit;
        }

        void EndAction(Vector3 track,ref Vector3 ground,ref float height)
        {
            if(blendTime<blendDuration)
            {
                float w=Ease(0,blendDuration,blendTime);
                hips.localPosition=Vector3.Lerp(heldHips,hips.localPosition,w);
                for(int i=0;i<joints.Length;i++)
                    if(joints[i])joints[i].localRotation=Quaternion.Slerp(snapshot[i],joints[i].localRotation,w);
                root.localPosition=Vector3.Lerp(track+heldOffset,root.localPosition,w);
                height=root.localPosition.y-track.y;
                ground=root.localPosition-Vector3.up*height;
                leftLeg.SetPivot(Vector3.Lerp(heldLeft,leftLeg.Pivot,w));
                rightLeg.SetPivot(Vector3.Lerp(heldRight,rightLeg.Pivot,w));
            }
            priorOffset=root.localPosition-track;
        }
    }
}
