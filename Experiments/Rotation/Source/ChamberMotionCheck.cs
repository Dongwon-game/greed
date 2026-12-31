using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GreedLast;
using Key = GreedLast.GreedLastRunChannel;
using Move = GreedLast.GreedLastAvoidanceType;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        IEnumerable<object> MotionReview()
        {
            var actor=hall.Athlete;
            float lo=10,hi=-10,slip=0,peakStep=0,peakArm=0;
            Vector3 first=Vector3.zero,foot=Vector3.zero,hand=Vector3.zero;
            Vector3 start=Vector3.zero,startHand=Vector3.zero;
            for(int i=0;i<=240;i++)
            {
                float distance=i*GreedLastCorridorRunner.Cycle/120;
                actor.RunPose(Vector3.forward*distance,distance,Move.None,1,0,false);
                lo=Mathf.Min(lo,actor.Pelvis.y);
                hi=Mathf.Max(hi,actor.Pelvis.y);
                Vector3 sole=(i%120<60?actor.Support:actor.RightSupport)+Vector3.forward*distance;
                if(i%60==0)first=sole;
                if(i%60<=24)slip=Mathf.Max(slip,Vector3.Distance(sole,first));
                if(i==0){start=actor.Support;startHand=actor.Wrist;}
                else
                {
                    peakStep=Mathf.Max(peakStep,Vector3.Distance(foot,actor.Support));
                    peakArm=Mathf.Max(peakArm,Vector3.Distance(hand,actor.Wrist));
                }
                if(i==120)Require(Vector3.Distance(startHand,actor.Wrist)>.003f,"second stride missing");
                foot=actor.Support;
                hand=actor.Wrist;
            }
            string stats=$"ACCAD C03 2 strides, pelvis {hi-lo} m, 4 contacts drift {slip} m, peak sole {peakStep} m and wrist {peakArm} m per 1/180 s";
            Require(hi-lo>.055f && hi-lo<.115f && slip<.012f && peakArm<.058f && peakStep<.09f,stats);
            Require(Vector3.Distance(start,foot)<.001f && Vector3.Distance(startHand,hand)<.001f,"loop wrap");
            File.WriteAllText(Path.Combine(check,"stride.txt"),stats+"\n"+SteadyReview(actor)+"\n"+
                PlantReview(actor)+"\n"+ActionReview(actor)+"\n"+RateReview(actor)+"\n"+ReversalReview(actor));
            foreach(var wait in ContactReview())yield return wait;
            Home();
            if(Screen.width!=1280)yield break;
            foreach(var wait in SideReview())yield return wait;
            foreach(bool previous in new[]{true,false})
            {
                hall.ComparePrevious=previous;
                Begin(false,0,true,72);
                string folder=previous?"before":"after";
                Directory.CreateDirectory(Path.Combine(check,folder));
                for(int i=0;i<540;i++)
                {
                    float now=i/60f;
                    Key press=next<chart.Gates.Length && now>=chart.Gates[next].Center ? chart.Gates[next].Answer : Key.None;
                    Tick(now,press);
                    DrawWorld();
                    yield return null;
                    Capture(Path.Combine(folder,i.ToString("D3")),true);
                }
                Require(run.Miss==0 && next==4,"motion run");
                Home();
            }
            if(!System.Array.Exists(System.Environment.GetCommandLineArgs(),x=>x=="-chamberRunFrames"))
                yield break;
            // Include an actual branch and its two volleys, without reaching a save decision.
            Begin(false,1,false,72);
            Directory.CreateDirectory(Path.Combine(check,"run"));
            for(int i=0;i<1200;i++)
            {
                float now=i/60f;
                Key press=Fork?Key.Right:Key.None;
                if(next<chart.Gates.Length && now>=chart.Gates[next].Center)press=chart.Gates[next].Answer;
                Tick(now,press);
                DrawWorld();
                yield return null;
                Capture(Path.Combine("run",i.ToString("D4")),true);
            }
            Require(run.Paths[0]==2 && run.Miss==0 && volleysCleared+run.BrokenOpeners==2 && !run.Settled,"film route");
            Home();
        }

        static string ReversalReview(GreedLastCorridorRunner actor)
        {
            float Peak(bool previous)
            {
                float peak=0;
                foreach(int side in new[]{-1,1})
                {
                    actor.RunPose(Vector3.zero,0,Move.None,1,0,false,previous);
                    for(int i=0;i<=15;i++)
                        actor.RunPose(Vector3.zero,(i+1)*Trial.Speed/60,Move.Twist,i/(float)ActionFrames,side,false,previous);
                    float x=actor.MotionOffset.x;
                    Require(x*side>.44f,"first cut lost");
                    for(int i=0;i<=ActionFrames;i++)
                    {
                        actor.RunPose(Vector3.zero,(17+i)*Trial.Speed/60,Move.Twist,i/(float)ActionFrames,-side,false,previous);
                        float nextX=actor.MotionOffset.x;
                        peak=Mathf.Max(peak,Mathf.Abs(nextX-x));
                        if(i==0)Require(Mathf.Abs(nextX-x)<.001f,"cut jumped on restart");
                        if(i==15)Require(nextX*side<-.44f,"reversal too late");
                        if(i==ActionFrames)Require(Mathf.Abs(nextX)<.001f,"lingering lateral drift");
                        x=nextX;
                    }
                }
                return peak;
            }
            float before=Peak(true),after=Peak(false);
            string stats=$"Left-right and right-left cuts, peak horizontal travel at 60 Hz {before} -> {after} m";
            Require(after<before*.90f,stats);
            return stats;
        }

        IEnumerable<object> ContactReview()
        {
            // Use the live clock and real gate decisions. Confirm the judgement
            // happens at take-off, not when the geometry reaches the runner.
            Begin(false,0,true,72);
            var actor=hall.Athlete;
            int faces=0;
            var notes=new System.Text.StringBuilder();
            for(int i=0;i<4;i++)
            {
                var g=chart.Gates[i];
                Auto(g.Center-.12f,0);
                Tick(g.Center,g.Answer);
                DrawWorld();
                Require(run.Exact==i+1 && next==i+1 && hall.Aligned(i,g) && moveAt==clock,
                    "beat lost to take-off "+g.Side);
                for(int frame=1;frame<=12;frame++)
                {
                    Tick(g.Center+Gallery.ContactDelay*frame/12,Key.None);
                    DrawWorld();
                }
                Require(hall.AtFullReach(i) && run.Exact==i+1 && next==i+1,"stroke lost its beat "+g.Side);
                var offset=actor.MotionOffset;
                var gap=g.Side==Face.Floor?offset.y+Mathf.Min(actor.Support.y,actor.RightSupport.y)-.52f
                    :g.Side==Face.Ceiling?1.20f-actor.HeadPoint.y
                    :g.Side==Face.Right?-offset.x:offset.x;
                Require(gap>(g.Side==Face.Right || g.Side==Face.Left?.36f:0),"contact clearance "+g.Side+" "+gap);
                faces|=1<<(int)g.Side;
                notes.AppendLine($"{g.Side} beat {g.Center}, stroke {clock}, sole/head clearance or lateral shift {gap} m");
                yield return null;
                Capture("contact-"+g.Side);
            }
            Require(faces==15 && run.Miss==0 && !hall.HasTerrace,"four contacts");
            // Inspect the five visual motifs in isolation over the same pose.
            // Actual combination triggers are exercised separately in LinkReview.
            for(int i=0;i<=(int)Expedition.Link.Prism;i++)
            {
                var style=(Expedition.Link)i;
                hall.Song(style,-.01f);
                Require(!hall.SongVisible,"early solo "+style);
                hall.Song(style,.32f);
                Require(hall.SongVisible,"missing solo "+style);
                yield return null;
                Capture("motif-"+style);
                hall.Song(style,.64f);
                Require(!hall.SongVisible,"lingering solo "+style);
            }
            for(int path=0;path<3;path++)
            {
                Begin(false,1,false,72);
                Auto(58.8f,path);
                Require(hall.HasTerrace && hall.Daybreak==0 && Playing && run.RecoveredCore,"early daybreak");
                Auto(59.84f,path);
                Require(hall.Daybreak>.90f && next==chart.Gates.Length && Playing && !run.Settled &&
                    run.Miss==0 && Mathf.Abs(hall.View.transform.localEulerAngles.z)<.01f,"escaped too early");
                float open=hall.Daybreak;
                Pause(true);Tick(clock+1,Key.None);Pause(false);DrawWorld();
                Require(open==hall.Daybreak,"daybreak moved on pause");
                yield return null;
                Capture("dawn-"+path);
                notes.AppendLine($"path {path} all {next} gates, daybreak {open} at {clock}, pause stable before settlement");
                Home();
                Require(!hall.HasTerrace && hall.Daybreak==0,"daybreak at home");
            }
            File.WriteAllText(Path.Combine(check,"contact.txt"),notes.ToString());
        }

        static string SteadyReview(GreedLastCorridorRunner actor)
        {
            // Compare the same four footfalls and both take phases, with no
            // camera smoothing hiding changes to the head or hips.
            Vector2 Range(bool previous)
            {
                var lo=Vector2.one*10;
                var hi=Vector2.one*-10;
                for(int i=0;i<240;i++)
                {
                    float d=i*GreedLastCorridorRunner.Cycle/120;
                    actor.RunPose(Vector3.forward*d,d,Move.None,1,0,false,previous);
                    var y=new Vector2(actor.HeadPoint.y,actor.Pelvis.y);
                    lo=Vector2.Min(lo,y);
                    hi=Vector2.Max(hi,y);
                }
                return hi-lo;
            }
            var original=Range(true);
            var current=Range(false);
            string stats=$"Head range {original.x} -> {current.x} m, pelvis {original.y} -> {current.y} m";
            Require(current.x<original.x*.85f && current.y<original.y*.8f,stats);
            return stats;
        }

        static string PlantReview(GreedLastCorridorRunner actor)
        {
            // Same nominal support phases of the running take, both feet,
            // including the full change of lateral position and forward travel.
            float Error(bool previous)
            {
                float total=0;
                int samples=0;
                for(int action=1;action<=3;action++)
                for(int phase=0;phase<8;phase++)
                {
                    Vector3 last=Vector3.zero;
                    bool planted=false;
                    for(int i=0;i<=ActionFrames;i++)
                    {
                        float cycle=2+phase*.125f+i*Trial.Speed/(60*GreedLastCorridorRunner.Cycle);
                        float d=cycle*GreedLastCorridorRunner.Cycle;
                        actor.RunPose(Vector3.forward*d,d,Actions[action],i/(float)ActionFrames,
                            ActionSide(action),false,previous);
                        float p=Mathf.Repeat(cycle,1);
                        bool support=i>=6 && i<=32 && Mathf.Repeat(p,.5f)<=.20f;
                        var foot=actor.MotionOffset+(p<.5f?actor.Support:actor.RightSupport);
                        if(support && planted)
                        {
                            total+=Vector3.Distance(foot,last);
                            samples++;
                        }
                        last=foot;
                        planted=support;
                    }
                }
                Require(samples>100,"insufficient contact samples");
                return total/samples;
            }
            float before=Error(true),after=Error(false);
            string stats=$"Crouch and sidesteps, mean sole travel per 60 Hz stance sample {before} -> {after} m";
            Require(after<before*.7f,stats);
            return stats;
        }

        const int ActionFrames=39; // .65 seconds at 60 Hz
        static readonly Move[] Actions={Move.Jump,Move.Slide,Move.Twist,Move.Twist};
        static float ActionSide(int index) => index==2?-1:index==3?1:0;

        static string RateReview(GreedLastCorridorRunner actor)
        {
            // A different render rate must not change the sampled contact or
            // prolong recovery. Line up common instants on a 120 Hz grid.
            var reference=new PoseMark[31];
            float difference=0;
            for(int action=0;action<Actions.Length;action++)
            foreach(int step in new[]{1,2,4})
            {
                for(int i=0;i<=120;i+=step)
                {
                    float distance=i*(Trial.Speed/120);
                    float t=(i-12)/78f;
                    bool active=t>=0 && t<1;
                    actor.RunPose(Vector3.zero,distance,active?Actions[action]:Move.None,
                        active?t:1,active?ActionSide(action):0,false);
                    if(i%4!=0)continue;
                    var mark=new PoseMark(actor);
                    if(step==1)reference[i/4]=mark;
                    else difference=Mathf.Max(difference,mark.Gap(reference[i/4]));
                }
            }
            string stats=$"4 single actions at 30/60/120 Hz, max common pose gap {difference} m";
            Require(difference<.001f,stats);
            return stats;
        }

        // Remove only forward travel. Include root lift/lateral displacement in
        // every comparison so a pose reset can't be hidden by a local-space test.
        readonly struct PoseMark
        {
            public readonly Vector3 Root,Head;
            readonly Vector3 wrist,pelvis,left,right;
            public PoseMark(GreedLastCorridorRunner actor)
            {
                Root=actor.MotionOffset;
                Head=Root+actor.HeadPoint;
                wrist=Root+actor.Wrist;
                pelvis=Root+actor.Pelvis;
                left=Root+actor.Support;
                right=Root+actor.RightSupport;
            }
            public float Gap(PoseMark other) => Mathf.Max(
                Vector3.Distance(Root,other.Root),Vector3.Distance(Head,other.Head),
                Vector3.Distance(wrist,other.wrist),Vector3.Distance(pelvis,other.pelvis),
                Vector3.Distance(left,other.left),Vector3.Distance(right,other.right));
        }

        static string ActionReview(GreedLastCorridorRunner actor)
        {
            float distance=0,seam=0,restart=0,jump=10,duck=10,side=10,peak=0;
            PoseMark Sample(int action,int frame)
            {
                actor.RunPose(Vector3.zero,distance,action<0?Move.None:Actions[action],
                    action<0?1:frame/(float)ActionFrames,ActionSide(action),false);
                return new PoseMark(actor);
            }
            const float step=Trial.Speed/60;
            for(int action=0;action<Actions.Length;action++)
            for(int phase=0;phase<4;phase++)
            {
                // Cover both takeoff legs and both recorded running cycles.
                distance=GreedLastCorridorRunner.Cycle*(2+phase*.25f+phase%2);
                var running=Sample(-1,0);
                var last=running;
                float lift=0,drop=0,shift=0;
                for(int frame=0;frame<=ActionFrames;frame++)
                {
                    var pose=Sample(action,frame);
                    peak=Mathf.Max(peak,pose.Gap(last));
                    last=pose;
                    if(frame==0)seam=Mathf.Max(seam,pose.Gap(running));
                    if(frame==ActionFrames)seam=Mathf.Max(seam,pose.Gap(Sample(-1,0)));
                    lift=Mathf.Max(lift,pose.Root.y);
                    drop=Mathf.Max(drop,running.Head.y-pose.Head.y);
                    shift=Mathf.Max(shift,ActionSide(action)*pose.Root.x);
                    if(action>=2)Require(ActionSide(action)*pose.Root.x>=-.02f,"wrong dodge direction");
                    distance+=step;
                }
                if(action==0)jump=Mathf.Min(jump,lift);
                else if(action==1)duck=Mathf.Min(duck,drop);
                else side=Mathf.Min(side,shift);
            }
            // Restart at the peak, including a second press of the same key.
            for(int from=0;from<Actions.Length;from++)
            for(int to=0;to<Actions.Length;to++)
            {
                Sample(-1,0);
                var previous=default(PoseMark);
                for(int i=0;i<15;i++)
                {
                    distance+=step;
                    previous=Sample(from,i);
                }
                distance+=step;
                restart=Mathf.Max(restart,previous.Gap(Sample(to,0)));
                for(int i=1;i<=ActionFrames;i++)
                {
                    distance+=step;
                    var pose=Sample(to,i);
                    if(i==ActionFrames)seam=Mathf.Max(seam,pose.Gap(Sample(-1,0)));
                }
            }
            string stats=$"ACCAD C20/C24-27 at 60 Hz, 16 launches min lift {jump} m, head drop {duck} m, side {side} m, seam {seam} m, peak frame {peak} m, 16 interruptions peak reset {restart} m";
            Require(jump>.45f && duck>.38f && side>.48f && seam<.002f && restart<.12f && peak<.35f,stats);
            return stats;
        }

        // A second, isolated camera shows both rigs at exactly the same distance.
        // No changes to the player's camera, UI, world or input are needed.
        IEnumerable<object> SideReview()
        {
            var stage=new GameObject("Profile review").transform;
            stage.position=Vector3.up*120;
            var view=new GameObject("Profile").AddComponent<Camera>();
            view.enabled=false;
            view.transform.SetParent(stage,false);
            view.orthographic=true;
            view.orthographicSize=1.34f;
            view.aspect=1536f/720;
            float half=view.orthographicSize*view.aspect*.5f;
            view.farClipPlane=8;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.22f,.14f,.28f);
            var old=RenderTexture.active;
            var target=RenderTexture.GetTemporary(1536,720,24);
            view.targetTexture=target;
            var pixels=new Texture2D(1536,720,TextureFormat.RGB24,false);
            string folder=Directory.CreateDirectory(Path.Combine(check,"profile")).FullName;
            using(var before=GreedLastCorridorRunner.Create(stage,Texture2D.whiteTexture))
            using(var after=GreedLastCorridorRunner.Create(stage,Texture2D.whiteTexture))
            try
            {
                for(int i=0;i<72*Actions.Length;i++)
                {
                    int action=i/72,frame=i%72-15;
                    Vector3 axis=action<2?Vector3.left:Vector3.forward;
                    view.transform.localPosition=Vector3.up*1.15f-axis*4;
                    view.transform.localRotation=Quaternion.LookRotation(axis,Vector3.up);
                    var offset=Vector3.Cross(Vector3.up,axis)*half;
                    float d=(i%72)*Trial.Speed/60;
                    bool active=frame>=0 && frame<ActionFrames;
                    float t=active?frame/(float)ActionFrames:1;
                    Move move=active?Actions[action]:Move.None;
                    float direction=active?ActionSide(action):0;
                    before.RunPose(-offset,d,move,t,direction,false,true);
                    after.RunPose(offset,d,move,t,direction,false);
                    yield return null;
                    view.Render();
                    RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,1536,720),0,0);
                    RenderTexture.active=old;
                    File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),pixels.EncodeToJPG(97));
                }
            }
            finally
            {
                RenderTexture.active=old;
                view.targetTexture=null;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
                Destroy(stage.gameObject);
            }
        }
    }
}
