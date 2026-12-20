using UnityEngine;
using Move = GreedLast.GreedLastAvoidanceType;

namespace GreedLast
{
    // This partial extends the exported rig only. The original mesh, bind pose and
    // contact shadows remain available in the isolated build for paired replay.
    internal sealed partial class GreedLastCorridorRunner
    {
        internal const float Cycle = 2.8f;
        const float Contact = .30f, Tau = 2f * Mathf.PI;
        float lastRun = -1, lastLane, steering;
        internal Vector3 Support => leftLeg.Sole;
        internal Vector3 RightSupport => rightLeg.Sole;
        internal Vector3 Wrist => leftArm.Hand;
        internal Vector3 Pelvis => hips.localPosition;
        static float Ease(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        static float Pulse(float a,float b,float c,float d,float t) => Ease(a,b,t)*(1-Ease(c,d,t));

        internal void RunPose(Vector3 track,float distance,Move move,float t,float direction,bool hit,bool previous=false)
        {
            // One full cycle per two footfalls. Never restart it at a room boundary.
            float p=Mathf.Repeat(distance/Cycle,1);
            var sample=new StrideSample(distance/Cycle);
            float theta=Tau*p;
            float step=Mathf.Cos(theta+.43f);
            float stance=Mathf.Cos(theta-.83f);
            float load=Mathf.Cos(2*theta-1.44f);
            float dt=(distance-lastRun)/GreedLastRunCore.RunSpeedMetersPerSecond;
            float launch=p-t*.65f*GreedLastRunCore.RunSpeedMetersPerSecond/Cycle;
            float lead=Mathf.Cos(Tau*(launch+.17f))>=0 ? 1 : -1;
            BeginAction(move,t,direction,hit,dt,previous,lead);
            if(lastRun<0 || distance<=0 || dt<0 || dt>.14f)steering=0;
            else if(dt>.00001f)
                steering=Mathf.Lerp(steering,Mathf.Clamp((track.x-lastLane)/(dt*3.45f),-1,1),1-Mathf.Exp(-13*dt));
            lastRun=distance;
            lastLane=track.x;

            ActionSample action=default;
            if(!previous && !hit && (move==Move.Jump || move==Move.Slide || move==Move.Twist))
            {
                action=new ActionSample(move,direction,t,flipTake);
                move=Move.None; // Keep C03 underneath, with no procedural evasion mixed in.
            }
            bool leap=move==Move.Jump && !hit, low=move==Move.Slide && !hit;
            float u=Mathf.InverseLerp(.05f,.84f,t);
            float height=leap ? 4*.61f*u*(1-u) : action.Offset.y;
            float tuck=leap ? Pulse(.015f,.32f,.48f,.87f,t) : 0;
            float land=leap ? Pulse(.74f,.88f,.88f,1,t) : 0;
            float slide=low ? Pulse(0,.24f,.53f,1,t) : 0;
            float stumble=hit ? Pulse(0,.18f,.22f,.86f,t) : 0;
            float side=move==Move.Twist && !hit ? direction : 0;
            float cut=side*Pulse(0,.285f,.35f,1,t);
            float lean=side*(Pulse(0,.16f,.19f,.56f,t)-.48f*Pulse(.39f,.63f,.66f,.99f,t));
            float stride=(1-tuck)*(1-slide)*(1-.45f*stumble);
            float push=steering*.65f+lean;
            float bank=push*9+cut*5;
            float chest=step*stride*16+lead*tuck*12;
            var ground=track+Vector3.right*(cut*.68f+action.Offset.x);
            root.SetLocalPositionAndRotation(ground+Vector3.up*height,Quaternion.identity);
            hips.localPosition=restHips+new Vector3(.022f*stance*stride,
                -.079f-.038f*load*stride-.385f*slide-.067f*land-.083f*stumble-.064f*Mathf.Abs(cut),
                .019f-.13f*slide+.032f*tuck);
            hips.localRotation=Quaternion.Euler(5-6*slide,-step*7*stride-6*tuck*lead+5*push,
                3.4f*stance*stride-.28f*bank);
            spine.localRotation=Quaternion.Euler(13+2.3f*load*stride+48*slide+23*stumble+7*land+5*tuck,
                chest+14*lean,-5*stance*stride-bank);
            head.localRotation=Quaternion.Euler(-14-2*load*stride-27*slide-9*stumble-4*land,
                -chest*.45f-14*lean,1.8f*stance*stride+.67f*bank);
            float weight=(1-tuck)*(1-slide)*(1-stumble);
            if(weight>0)CaptureBody(sample,weight,push,bank,lean,cut,land);
            if(action.Weight>0)ActionBody(action,steering);
            leftArm.Drive(theta,stride,tuck,lead,slide,cut,stumble,push,sample,weight,action);
            rightArm.Drive(theta,stride,tuck,lead,slide,cut,stumble,push,sample,weight,action);
            leftLeg.Footfall(p,tuck,slide,lead>0,cut,steering,sample,weight,action);
            rightLeg.Footfall(Mathf.Repeat(p+.5f,1),tuck,slide,lead<0,cut,steering,sample,weight,action);

            if(action.Low)slide=action.Weight;
            if(action.Side)cut=action.Offset.x/.66f;
            if(action.Offset.y>0)tuck=action.Offset.y/.59f;

            if(sashTop && sashEnd)
            {
                // The tip follows the waist after the fold. Keep cloth clear of the knees.
                float drift=Mathf.Sin(theta-.65f);
                sashTop.localRotation=Quaternion.Euler(-3+6*drift+12*tuck+15*slide,
                    -5*drift+12*push,7*drift-8*cut);
                sashEnd.localRotation=Quaternion.Euler(9+10*Mathf.Sin(theta-1.9f)+5*Mathf.Sin(2*theta-.4f)
                    +10*tuck+14*slide,-10*Mathf.Sin(theta-1.55f)-16*push,11*Mathf.Sin(theta-1.4f));
            }
            EndAction(track,ref ground,ref height);
            if(castShadow)
            {
                castShadow.SetVector(ShadowSlope,new Vector3(.84f,0,.36f));
                castShadow.SetFloat(ShadowOpacity,.82f-height*.18f);
            }
            if(shadow)
            {
                float gap=height+Mathf.Max(0,Mathf.Min(leftLeg.Sole.y,rightLeg.Sole.y));
                shadow.localPosition=ground+new Vector3(.045f*stance,.012f,-.065f);
                shadow.localScale=new Vector3(.66f+gap*.48f,1,.95f+gap*.5f+slide*.36f);
                shadowMaterial.SetColor(ShadowTint,new Color(.24f,.10f,.22f,Mathf.Max(0,.37f-gap*.52f)));
            }
        }

        private sealed partial class Arm
        {
            internal Vector3 Hand => root.InverseTransformPoint(wrist.position);
            Vector3 palmAxis;
            internal void Drive(float theta,float stride,float tuck,float lead,float slide,float cut,float hit,float lean,
                StrideSample sample,float weight,ActionSample action)
            {
                float pump=-side*Mathf.Cos(theta+.32f);
                float fore=-side*Mathf.Cos(theta+.04f);
                float drive=pump*stride-side*lead*tuck;
                float reach=-13+drive*46-24*slide+hit*30+side*cut*17;
                float bend=83+fore*stride*14-side*lead*tuck*14-28*slide;
                float a=reach*Mathf.Deg2Rad, b=(reach+bend)*Mathf.Deg2Rad;
                var frame=root.rotation*Quaternion.Euler(0,lean*12,0);
                float spread=.25f+.3f*Mathf.Abs(cut)+.25f*slide+.35f*hit;
                var upperDir=new Vector3(side*spread,-Mathf.Cos(a),Mathf.Sin(a));
                var foreDir=new Vector3(side*(-.13f-.20f*drive+.18f*slide),-Mathf.Cos(b),Mathf.Sin(b));
                int channel=side>0?4:10;
                if(weight>0)
                {
                    // Align the two captured shoulder rest angles to this narrower
                    // rig. Keep the actor's timing, including the trailing wrist.
                    float follow=weight*(1-.55f*Mathf.Abs(cut));
                    var swing=sample.At(channel);
                    var lower=sample.At(channel+1);
                    float behind=Mathf.InverseLerp(.25f,-.85f,swing.z);
                    var basis=Quaternion.Euler(-12+12*side,0,0);
                    swing=basis*swing;
                    lower=Quaternion.Euler(-22-13*behind+side*3,0,0)*lower;
                    upperDir=Vector3.Slerp(upperDir,swing,follow);
                    foreDir=Vector3.Slerp(foreDir,lower,follow);
                }
                if(action.Weight>0)
                {
                    var swing=action.At(channel);
                    var lower=action.At(channel+1);
                    // Fold the wide reach of the obstacle jump into a running arm swing.
                    float follow=action.Weight*(action.Side?.67f:action.Low?.79f:.86f);
                    swing.x=side*Mathf.Clamp(side*swing.x*.58f,.18f,.44f);
                    if(!action.Side && !action.Low)
                    {
                        // Keep the forward drive of the arm opposite the lifted
                        // knee. The recorded broad jump extends both elbows.
                        float forward=side==action.Lead?-1:1;
                        swing.y=swing.y*.67f-.57f;
                        swing.z+=forward*.28f;
                        lower.x*=.34f;
                        lower.y+=forward*.46f;
                        lower.z=lower.z*.51f+.80f;
                    }
                    else
                    {
                        swing.y-=.23f;
                        lower.z+=.36f;
                    }
                    upperDir=Vector3.Slerp(upperDir,swing.normalized,follow);
                    foreDir=Vector3.Slerp(foreDir,lower.normalized,follow);
                }
                upper.rotation=frame*Quaternion.FromToRotation(restUpper,upperDir);
                elbow.rotation=frame*Quaternion.FromToRotation(restForearm,foreDir);
                wrist.localRotation=Quaternion.Euler(-7+5*fore,0,side*(10+4*drive));
                if(weight>0)
                {
                    if(palmAxis.sqrMagnitude<.01f)
                    {
                        string suffix=side>0?".L":".R";
                        var knuckle=wrist.Find("metacarpal2"+suffix+"/finger3-1"+suffix);
                        palmAxis=wrist.InverseTransformPoint(knuckle.position).normalized;
                    }
                    // The BVH hand endpoint is longer than the runner's palm.
                    // Transfer a little of the recorded flexion around a neutral wrist.
                    var flex=Quaternion.FromToRotation(frame*sample.At(channel+1),frame*sample.At(channel+2));
                    if(action.Weight>0)
                        flex=Quaternion.Slerp(flex,Quaternion.FromToRotation(frame*action.At(channel+1),
                            frame*action.At(channel+2)),action.Weight);
                    var aim=Quaternion.Slerp(Quaternion.identity,flex,.28f)*(frame*foreDir);
                    var align=Quaternion.FromToRotation(wrist.TransformDirection(palmAxis),aim);
                    wrist.rotation=Quaternion.Slerp(Quaternion.identity,align,weight*.84f)*wrist.rotation;
                }
            }
        }

        private sealed partial class Leg
        {
            internal void Footfall(float p,float tuck,float slide,bool front,float cut,float steer,
                StrideSample sample,float weight,ActionSample action)
            {
                float sign=Mathf.Sign(bindFoot.x);
                float c=Mathf.Clamp01(p/Contact), s=Mathf.InverseLerp(Contact,1,p);
                float recovery=Mathf.Sin(Mathf.PI*s);
                float forward=.31f-Cycle*p+Cycle*s*s*(3-2*s);
                // Heel recovery peaks behind the body, then the knee drives forward.
                float arc=Mathf.Sin(Mathf.PI*(s+.145f*recovery));
                float lift=.465f*arc*arc;
                float pitch=-8+8*Ease(0,.24f,c)+48*Ease(.56f,1,c)
                    +19*Ease(0,.22f,s)-75*Ease(.24f,.86f,s);
                float roll=Ease(.24f,.56f,c)*(1-Ease(.34f,.77f,s));
                float across=sign*(.057f+.053f*recovery);
                float shift=cut*(sign*cut>0?.135f:-.165f)+steer*Mathf.Clamp(forward,-.23f,.23f)*.55f;
                var path=new Vector3(across,lift,forward);
                path=Vector3.Lerp(path,new Vector3(sign*.105f,front?.32f:.25f,front?.27f:-.46f),tuck);
                path=Vector3.Lerp(path,new Vector3(sign*.148f,0,front?.50f:-.34f),slide);
                pitch=Mathf.Lerp(Mathf.Lerp(pitch,front?4:56,tuck),front?-14:43,slide);
                roll=Mathf.Lerp(roll,front?0:1,slide);
                float yaw=sign*3;
                Vector3 kneeAxis=new Vector3(sign*(.085f+.34f*slide)+.15f*cut,0,1);
                if(weight>0)Transfer(sample,weight,p,sign,ref path,ref pitch,ref yaw,ref roll,ref kneeAxis);
                if(action.Weight>0)ActionFoot(action,sign,ref path,ref pitch,ref yaw,ref roll,ref kneeAxis);
                path.x+=shift*(1-tuck)*(1-slide);
                var pivot=new Vector3(0,-bindFoot.y,Mathf.Lerp(-.06f,.176f,roll));
                var sandal=Quaternion.Euler(pitch,yaw+cut*9,0);
                Vector3 target=path-sandal*pivot+Vector3.forward*pivot.z;
                Vector3 hip=root.InverseTransformPoint(thigh.position);
                Vector3 axis=(target-hip).normalized;
                float span=Mathf.Clamp((target-hip).magnitude,Mathf.Abs(thighLength-shinLength)+.001f,
                    thighLength+shinLength-.001f);
                Vector3 pole=Vector3.ProjectOnPlane(kneeAxis,axis).normalized;
                float along=(thighLength*thighLength-shinLength*shinLength+span*span)/(2*span);
                Vector3 knee=axis*along+pole*Mathf.Sqrt(Mathf.Max(0,thighLength*thighLength-along*along));
                thigh.rotation=root.rotation*Quaternion.FromToRotation(bindThigh,knee);
                shin.rotation=root.rotation*Quaternion.FromToRotation(bindShin,axis*span-knee);
                foot.rotation=root.rotation*sandal;
                anklePivot=pivot;
                Sole=root.InverseTransformPoint(foot.position)+sandal*pivot;
            }
        }
    }
}
