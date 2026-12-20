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
            File.WriteAllText(Path.Combine(check,"stride.txt"),stats);
            Require(hi-lo>.055f && hi-lo<.115f && slip<.012f && peakArm<.058f && peakStep<.09f,stats);
            Require(Vector3.Distance(start,foot)<.001f && Vector3.Distance(startHand,hand)<.001f,"loop wrap");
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
            Require(run.Paths[0]==2 && run.Miss==0 && volleysCleared==2 && !run.Settled,"film route");
            Home();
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
            view.transform.localPosition=new Vector3(4,.9f,0);
            view.transform.localRotation=Quaternion.LookRotation(Vector3.left,Vector3.up);
            view.orthographic=true;
            view.orthographicSize=1.125f;
            view.aspect=1536f/720;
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
                for(int i=0;i<80;i++)
                {
                    float d=i*Trial.Speed/60;
                    before.RunPose(Vector3.back*1.2f,d,Move.None,1,0,false,true);
                    after.RunPose(Vector3.forward*1.2f,d,Move.None,1,0,false);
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
