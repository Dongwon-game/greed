using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static void Require(bool valid,string message)
        {
            if(!valid)throw new InvalidOperationException(message);
        }

        void Capture(string frame)
        {
            if(check==null)return;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24);
            var old=RenderTexture.active;
            hall.View.targetTexture=target;
            LateUpdate();
            for(int k=0;k<used;k++)
                Require(widgets[k].transform.GetSiblingIndex()==k,"overlay draw order "+frame);
            Canvas.ForceUpdateCanvases();
            hall.View.Render();
            RenderTexture.active=target;
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            pixels.Apply();
            hall.View.targetTexture=null;
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(Path.Combine(check,frame+".png"),pixels.EncodeToPNG());
            Destroy(pixels);
        }
        IEnumerator Verify()
        {
            // Let Unity update its skinned meshes between pose changes and renders.
            IEnumerator frames=VerifyFrames();
            while(true)
            {
                try {if(!frames.MoveNext())break;}
                catch(Exception e){Debug.LogException(e);Application.Quit(7);break;}
                yield return null;
            }
        }
        IEnumerator VerifyFrames()
        {
            yield return null;
            Capture("home");
            foreach(int device in new[]{1,3})
            foreach(float offset in new[]{-.55f,0f,.20f,.38f})
            {
                Begin(false,0,true);
                next=device;
                Gate trap=chart.Gates[device];
                Key dodge=device==1?Key.Left:Key.Right;
                Tick(trap.Center+offset,dodge);
                Require(next==device+1 && !missed && pose==GreedLast.GreedLastAvoidanceType.Twist &&
                    direction==(device==1?-1:1),"directional pose");
                Require(run.Miss==(Mathf.Abs(offset)>.35f?1:0),"preserve timing miss");
                Tick(clock+.16f,Key.None);
                DrawWorld();
                yield return null;
                if(offset==0)Capture(device==1?"dodge-left":"dodge-right");
            }
            Begin(false,2);
            Auto(1.25f,2);
            yield return null;
            Capture("cue");
            Auto(9.7f,2);
            yield return null;
            Capture("fork");
            Auto(46.95f,2);
            yield return null;
            Capture("core");
            Home();
            {
                Require(Application.isBatchMode && check!=null && !Directory.Exists(Path.Combine(check,"Windows")),"isolation");
                ChamberSave.Check(check);
                ChamberSave.CrossCheck(Directory.GetParent(check).FullName,Path.GetFileName(check)=="1280x720");
                Require(GetComponentsInChildren<AudioSource>(true).Length==0,"audio");
                var sample=chart.Gates[0];
                Require(judge.Decide(sample,sample.Answer,.2f)==GreedLast.GreedLastJudgementResult.Good,"good");
                Require(judge.Decide(sample,sample.Answer==Key.Left?Key.Right:Key.Left,0)==GreedLast.GreedLastJudgementResult.Miss,"wrong");
                Require(judge.Decide(sample,sample.Answer,-.55f)==GreedLast.GreedLastJudgementResult.Miss,"early");
                int tested=0;
                for(int seedIndex=0;seedIndex<100;seedIndex++)
                {
                    int path=seedIndex%3;
                    var test=new Expedition(seedIndex);
                    test.StartGift(path);
                    for(int i=0;i<3;i++)test.Choose(i,path);
                    var on=new Course(judge.Sources,seedIndex,test,true,true,seedIndex%9*4);
                    var off=new Course(judge.Sources,seedIndex,test,true,false,on.First);
                    for(int i=0;i<on.Gates.Length;i++)
                    {
                        var g=on.Gates[i];
                        Require(g.Answer==off.Gates[i].Answer && g.Center==off.Gates[i].Center && on.Difficulty[i]==off.Difficulty[i],"matched floor");
                        Require(i==0||g.Start>on.Gates[i-1].Deadline,"gate overlap");
                        tested++;
                    }
                }
                run=Expedition.Infinite(71,new[]{2,2,2},new[]{4,4,4});
                endless=true;page=Page.Play;clock=12*12+47.85f;
                LoadChart(12);
                Tick(clock+.16f,Key.None);
                Tick(clock+.10f,Key.None);
                Require(run.Miss==1 && chart.First==15,"deadline at stream boundary");
                Home();
                Begin(false,2);
                Auto(9.5f,0);
                Tick(11.48f,Key.Left);
                Tick(11.49f,Key.Right);
                Tick(11.51f,Key.None);
                Require(run.Paths[0]==0,"last frame steering");
                Begin(false,2);
                Auto(47.65f,2);
                Require(run.RecoveredCore && Playing && !save.Pending,"pickup is not victory");
                for(int f=0;f<250&&Playing;f++)Tick(clock+.05f,Key.None);
                Require(!Playing&&!passed&&!save.Pending&&run.RecoveredCore,"failed escape");
                Capture("failed-escape");
                Begin(false,2);
                for(int f=0;f<700&&Playing;f++)Tick(clock+.05f,Key.None);
                Require(!Playing&&!passed&&!save.Pending&&!run.RecoveredCore,"failed approach");
                for(int p=0;p<3;p++)
                {
                    Begin(false,p);
                    Auto(60.05f,p);
                    Require(passed && run.Hp>0 && run.Miss==0 && save.Pending && run.Risk==p*3,"normal "+p);
                    if(p==2){Capture("victory");Choose(2);Capture("details");Back();}
                    Choose(0);Choose(p);
                    Require(page==Page.Prep && save.Uses(p)==2,"slot "+p);
                }
                Choose(1);Choose(2);
                Require(save.Uses(slot)==2 && page==Page.Prep,"preview charge");
                Capture("prep");
                Choose(0);
                int oldSeed=seed;
                int oldGift=run.BonusGift,oldRelic=run.Relic;
                Pause(true);Tick(1,Key.Left);Require(clock==0,"pause");Pause(false);
                Auto(180,2);
                Require(Playing && run.Miss==0 && run.Exact>70 && run.Risk==6,"endless "+run.Miss+" "+run.Exact);
                yield return null;
                Capture("endless");
                Finish(false);
                int best=run.Score;
                Require(save.HasResult&&best==save.Best,"record result");
                Capture("result");
                Choose(0);
                Require(Playing && seed!=oldSeed && run.Score==0 && save.Uses(2)==0 && run.BonusGift==oldGift && run.Relic==oldRelic,"retry");
                for(int i=0;i<900 && Playing;i++)Tick(clock+.05f,Key.None);
                Require(!Playing && run.Hp==0 && new ChamberSave(check).Best==best,"death or record");
                Begin(false,0,true);Auto(24.02f,0);
                Require(passed && run.Exact==8,"demo");
                Home();
                File.WriteAllText(Path.Combine(check,"passed.txt"),$"{Screen.width}x{Screen.height} matched {tested} gates, isolated save/reload, three paths, two uses, 180s infinite, pause, death, lesson, muted");
                Application.Quit(0);
            }
        }

        void Auto(float until,int path)
        {
            while(Playing && clock<until)
            {
                float t=clock+.05f;
                Key key=Fork?(Key)(path+1):Key.None;
                if(next<chart.Gates.Length)
                {
                    var g=chart.Gates[next];
                    if(t>=chart.Origin+g.Center)key=g.Answer;
                    Require(hall.Aligned(next,g),"device "+next);
                }
                Tick(t,key);
                if(Playing)DrawWorld();
            }
        }
    }
}
