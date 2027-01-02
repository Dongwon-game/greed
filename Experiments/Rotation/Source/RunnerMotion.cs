using UnityEngine;
using Move = GreedLast.GreedLastAvoidanceType;

namespace GreedLast
{
    // This partial extends the exported rig only. The original mesh, bind pose and
    // contact shadows remain available in the isolated build for paired replay.
    internal sealed partial class GreedLastCorridorRunner
    {
        internal const float Cycle = 2.8f;
        const float Tau = 2f * Mathf.PI;
        static readonly int WearId=Shader.PropertyToID("_RunnerWear");
        internal void SetWear(float hurt)=>material.SetFloat(WearId,hurt);
        static readonly int RobeId=Shader.PropertyToID("_RunnerRobe");
        internal void SetRobe(bool dark)=>material.SetFloat(RobeId,dark?1:0);
        internal Transform CrownMount=>head;
        internal Transform CollarMount=>head.parent.parent.parent; // neck01, before head counterrotation

        // The export leaves UV0 blank on its added cloth panels. Restore the
        // bind coordinates there so the dye, seam and hem follow the skin.
        internal void MarkCloth()
        {
            var uv=new System.Collections.Generic.List<Vector3>();
            mesh.GetUVs(0,uv);
            var points=mesh.vertices;
            var dye=mesh.colors32;
            for(int i=0;i<uv.Count;i++)
            {
                if(uv[i]!=Vector3.zero)continue;
                var p=points[i];
                var c=dye[i];
                if(p.y>1.4f)continue; // hair
                int panel=c.Equals(Violet)?4:c.Equals(VioletShadow)?5:
                    c.Equals(Aubergine)?(p.y>.91f?3:2):1;
                uv[i]=new Vector3(p.x,p.y,-panel);
            }
            mesh.SetUVs(0,uv);
        }

        internal void MountCuff(Transform cuff,bool left,bool greave)
        {
            if(greave)(left?leftLeg:rightLeg).Mount(cuff);
            else (left?leftArm:rightArm).Mount(cuff);
        }

        static void FitBand(Transform cuff,Transform bone,Vector3 axis)
        {
            cuff.SetParent(bone,false);
            cuff.SetLocalPositionAndRotation(axis,Quaternion.FromToRotation(Vector3.up,-axis));
        }
        float lastRun = -1, lastLane, steering;
        internal Vector3 Support => leftLeg.Sole;
        internal Vector3 RightSupport => rightLeg.Sole;
        internal Vector3 Wrist => leftArm.Hand;
        internal Vector3 Pelvis => hips.localPosition;
        // Freeze a real pose once per echo. The two ink copies reuse the same
        // skinned snapshot and never run a second animator or a second rig.
        internal void CaptureEcho(Mesh target)=>root.GetComponent<SkinnedMeshRenderer>().BakeMesh(target);
        static float Ease(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        static float Pulse(float a,float b,float c,float d,float t) => Ease(a,b,t)*(1-Ease(c,d,t));

        internal void RunPose(Vector3 track,float distance,Move move,float t,float direction,bool hit,bool previous=false,
            Vector3 recoil=default,float hurt=0f)
        {
            // One full cycle per two footfalls. Never restart it at a room boundary.
            SetWear(hurt);
            float p=Mathf.Repeat(distance/Cycle,1);
            var sample=new StrideSample(distance/Cycle,previous);
            float theta=Tau*p;
            float stance=Mathf.Cos(theta-.83f);
            float dt=(distance-lastRun)/GreedLastRunCore.RunSpeedMetersPerSecond;
            float launch=p-t*.65f*GreedLastRunCore.RunSpeedMetersPerSecond/Cycle;
            float lead=Mathf.Cos(Tau*(launch+.17f))>=0 ? 1 : -1;
            BeginAction(move,t,direction,hit,dt,lead,previous);
            if(lastRun<0 || distance<=0 || dt<0 || dt>.14f)steering=0;
            else if(dt>.00001f)
                steering=Mathf.Lerp(steering,Mathf.Clamp((track.x-lastLane)/(dt*3.45f),-1,1),1-Mathf.Exp(-13*dt));
            lastRun=distance;
            lastLane=track.x;

            ActionSample action=default;
            if(!hit && (move==Move.Jump || move==Move.Slide || move==Move.Twist))
                action=new ActionSample(move,direction,t,flipTake,previous);
            float height=action.Offset.y;
            var ground=track+Vector3.right*action.Offset.x;
            root.SetLocalPositionAndRotation(ground+Vector3.up*height,Quaternion.identity);
            float push=steering*.65f;
            CaptureBody(sample,push);
            if(action.Weight>0)ActionBody(action,steering);
            // A missed input leaves the stride running. A wrong or mistimed key
            // keeps its requested evade. Only the upper body reacts to impact.
            if(hit)recoil.x+=12*Pulse(0,.16f,.19f,.75f,t);
            spine.localRotation*=Quaternion.Euler(recoil);
            head.localRotation*=Quaternion.Euler(-.42f*recoil);
            // Protect the ribs between evasions. Give the captured motion the
            // full silhouette at the apex, without changing the hips or stride.
            float strain=Mathf.Clamp01(hurt)*(1f-action.Weight);
            if(strain>0)
            {
                // One breath over two strides, frozen when travel pauses.
                float breath=Mathf.Sin(Tau*Mathf.Repeat(distance/(2*Cycle),1));
                spine.localRotation*=Quaternion.Euler(new Vector3(13.5f+1.6f*breath,-3,-9.5f)*strain);
                head.localRotation*=Quaternion.Euler(new Vector3(-7f-breath,3,5f)*strain);
            }
            var chest=spine.rotation;
            leftArm.Drive(theta,push,sample,action,chest,strain);
            rightArm.Drive(theta,push,sample,action,chest,strain);
            leftLeg.Footfall(p,steering,sample,action);
            rightLeg.Footfall(Mathf.Repeat(p+.5f,1),steering,sample,action);

            float slide=action.Low?action.Weight:0;
            if(sashTop && sashEnd)
            {
                // The fabric follows the weight shift once per stride. Retain
                // the previous high-frequency flap only for paired captures.
                float cut=action.Side?action.Offset.x/.66f:0;
                float tuck=height/.59f;
                float drift=Mathf.Sin(theta-.65f)*(previous?1:.42f);
                float sway=previous?1:.48f;
                float flutter=previous?5*Mathf.Sin(2*theta-.4f):0;
                // Let the loose end hang a little lower as the posture closes.
                sashTop.localRotation=Quaternion.Euler(-3+6*drift+12*tuck+15*slide-7*strain,
                    -5*drift+12*push,7*drift-8*cut);
                sashEnd.localRotation=Quaternion.Euler(9+10*sway*Mathf.Sin(theta-1.9f)+flutter
                    +10*tuck+14*slide,-10*sway*Mathf.Sin(theta-1.55f)-16*push,11*sway*Mathf.Sin(theta-1.4f));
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
            internal void Mount(Transform cuff)=>FitBand(cuff,elbow,restForearm);
            internal Vector3 Hand => root.InverseTransformPoint(wrist.position);
            Vector3 palmAxis;
            internal void Drive(float theta,float lean,StrideSample sample,ActionSample action,Quaternion chest,float strain)
            {
                int channel=side>0?4:10;
                var frame=root.rotation*Quaternion.Euler(0,lean*12,0);
                var swing=sample.At(channel);
                var lower=sample.At(channel+1);
                float behind=Mathf.InverseLerp(.25f,-.85f,swing.z);
                var upperDir=Quaternion.Euler(-12+12*side,0,0)*swing;
                var foreDir=Quaternion.Euler(-22-13*behind+side*3,0,0)*lower;
                if(!sample.Previous)
                {
                    // Compact the arm arc around a bent elbow, leaving the
                    // recorded timing and counter-swing intact.
                    upperDir=Vector3.Slerp(upperDir,new Vector3(.26f*side,-.92f,-.26f),.17f);
                    foreDir=Vector3.Slerp(foreDir,new Vector3(-.16f*side,-.18f,.97f),.17f);
                }
                if(action.Weight>0)
                {
                    swing=action.At(channel);
                    lower=action.At(channel+1);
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
                        if(action.Side && !action.Previous)
                        {
                            // Lateral takes were recorded from a standing start.
                            // Tuck the inside elbow back and drive the opposite
                            // forearm forward. Retain the running counter-swing
                            // as both arms rejoin the next stride.
                            float cut=Mathf.Clamp(side*action.Offset.x/.47f,-1,1);
                            var elbowDrive=new Vector3(.28f*side,-.87f,-.18f-.42f*cut);
                            var wristDrive=new Vector3(-.16f*side,.04f-.44f*cut,.94f);
                            swing=Vector3.Slerp(swing.normalized,elbowDrive.normalized,.48f);
                            lower=Vector3.Slerp(lower.normalized,wristDrive.normalized,.58f);
                        }
                    }
                    upperDir=Vector3.Slerp(upperDir,swing.normalized,follow);
                    foreDir=Vector3.Slerp(foreDir,lower.normalized,follow);
                }
                float guard=side>0?strain*(1.45f-.45f*strain):0f;
                if(guard>0)
                {
                    // Fold the near arm around the lower ribs in chest space.
                    // A small amount of swing remains even at one health.
                    var ribs=Quaternion.Inverse(frame)*chest;
                    upperDir=Vector3.Slerp(upperDir,ribs*new Vector3(.34f,-.84f,-.42f),.93f*guard);
                    foreDir=Vector3.Slerp(foreDir,ribs*new Vector3(-.36f,-.18f,.91f),.95f*guard);
                }
                else if(strain>0)
                {
                    // The free arm still balances the opposite leg on each step.
                    upperDir=Vector3.Slerp(upperDir,new Vector3(-.29f,-.95f,-.13f),.26f*strain);
                    foreDir=Vector3.Slerp(foreDir,new Vector3(.12f,-.57f,.81f),.35f*strain);
                }
                upper.rotation=frame*Quaternion.FromToRotation(restUpper,upperDir);
                elbow.rotation=frame*Quaternion.FromToRotation(restForearm,foreDir);
                float fore=-side*Mathf.Cos(theta+.04f);
                float drive=-side*Mathf.Cos(theta+.32f);
                wrist.localRotation=Quaternion.Euler(-7+5*fore,0,side*(10+4*drive));
                if(palmAxis.sqrMagnitude<.01f)
                {
                    string suffix=side>0?".L":".R";
                    var knuckle=wrist.Find("metacarpal2"+suffix+"/finger3-1"+suffix);
                    palmAxis=wrist.InverseTransformPoint(knuckle.position).normalized;
                }
                var flex=Quaternion.FromToRotation(frame*sample.At(channel+1),frame*sample.At(channel+2));
                if(action.Weight>0)
                    flex=Quaternion.Slerp(flex,Quaternion.FromToRotation(frame*action.At(channel+1),
                        frame*action.At(channel+2)),action.Weight);
                var aim=Quaternion.Slerp(Quaternion.identity,flex,.28f)*(frame*foreDir);
                if(guard>0)aim=Vector3.Slerp(aim,chest*new Vector3(-.86f,.12f,.5f),guard);
                var align=Quaternion.FromToRotation(wrist.TransformDirection(palmAxis),aim);
                wrist.rotation=Quaternion.Slerp(Quaternion.identity,align,.84f)*wrist.rotation;
            }
        }

        private sealed partial class Leg
        {
            internal void Mount(Transform cuff)=>FitBand(cuff,shin,bindShin);
            internal void Footfall(float p,float steer,StrideSample sample,ActionSample action)
            {
                float sign=Mathf.Sign(bindFoot.x);
                Transfer(sample,p,sign,out var path,out var pitch,out var yaw,out var roll,out var kneeAxis);
                if(action.Weight>0)ActionFoot(action,sign,p,ref path,ref pitch,ref yaw,ref roll,ref kneeAxis);
                float s=Mathf.InverseLerp(.30f,1,p);
                float forward=.31f-Cycle*p+Cycle*s*s*(3-2*s);
                path.x+=steer*Mathf.Clamp(forward,-.23f,.23f)*.55f;
                var pivot=new Vector3(0,-bindFoot.y,Mathf.Lerp(-.06f,.176f,roll));
                var sandal=Quaternion.Euler(pitch,yaw,0);
                Vector3 target=path-sandal*pivot+Vector3.forward*pivot.z;
                Vector3 hip=root.InverseTransformPoint(thigh.position);
                Vector3 axis=(target-hip).normalized;
                float limit=thighLength+shinLength-.001f;
                float span=Mathf.Max((target-hip).magnitude,Mathf.Abs(thighLength-shinLength)+.001f);
                // Gradually approach full extension rather than snapping the
                // knee straight at toe-off. Leave the support window exact.
                float margin=.010f*Pulse(.20f,.24f,.85f,.97f,p);
                if(!sample.Previous && margin>0 && span>limit-margin)
                    span=limit-margin*Mathf.Exp(-(span-limit+margin)/margin);
                else span=Mathf.Min(span,limit);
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
