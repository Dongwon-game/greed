using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static void Require(bool valid,string message)
        {
            if(!valid)throw new InvalidOperationException(message);
        }

        void Capture(string frame,bool movie=false)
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
            File.WriteAllBytes(Path.Combine(check,frame+(movie?".jpg":".png")),
                movie?pixels.EncodeToJPG(94):pixels.EncodeToPNG());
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
            foreach(var wait in MotionReview())yield return wait;
            foreach(var wait in ImpactReview())yield return wait;
            foreach(var wait in ConditionReview())yield return wait;
            Capture("home");
            Choose(0);
            Capture("starter");
            Back();
            foreach(var wait in CompareRoads())yield return wait;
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
            Begin(false,2,false,72);
            Auto(1.25f,2);
            yield return null;
            Capture("cue");
            Auto(7.37f,2);
            yield return null;
            Capture("pulse");
            Auto(9.7f,2);
            yield return null;
            Capture("fork");
            Auto(13.9f,2);
            yield return null;
            Capture("pressure");
            Auto(21.7f,2);
            yield return null;
            Capture("relic");
            Auto(33.7f,2);
            yield return null;
            Capture("last-fork");
            Auto(46.95f,2);
            yield return null;
            Capture("core");
            Auto(49.05f,2);
            yield return null;
            Capture("escape");
            Auto(53.15f,2);
            yield return null;
            Capture("chase");
            Auto(58.95f,2);
            yield return null;
            Capture("exit");
            Home();
            {
                Require(Application.isBatchMode && check!=null && !Directory.Exists(Path.Combine(check,"Windows")),"isolation");
                ChamberSave.Check(check);
                ChamberSave.CrossCheck(Directory.GetParent(check).FullName,Path.GetFileName(check)=="1280x720");
                Require(GetComponentsInChildren<AudioSource>(true).Length==0&&
                    GetComponentsInChildren<AudioListener>(true).Length==0,"audio");
                int normalGates=CheckRoutes();
                CheckReplies();
                CheckLongPressure();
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
                Require(run.Miss==1 && chart.First==15 && DamageNotice,"deadline at stream boundary");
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
                int atRisk=run.Gold, earned=run.Score;
                for(int f=0;f<250&&Playing;f++){Tick(clock+.05f,Key.None);DrawWorld();}
                Require(!Playing&&!passed&&!save.Pending&&run.RecoveredCore&&run.Settled&&run.LostGold==atRisk&&
                    run.Score==earned && run.EscapeAward==0 && save.NormalBest==earned,"failed escape");
                yield return null;
                Require(LastBlow && ImpactVisible,"final hit feedback");
                float atDeath=clock;
                AdvanceFinalImpact(.08f);
                Capture("failed-escape");
                AdvanceFinalImpact(.30f);
                Require(!ImpactVisible && LastBlow && clock==atDeath && run.Score==earned,"final hit expiration");
                Begin(false,2);
                while(Playing && clock<Pickup)Tick(clock+.05f,Key.None);
                Require(!Playing&&!passed&&!save.Pending&&!run.RecoveredCore&&run.Hp==0,"failed approach");
                Begin(false,1,false,72);
                Auto(13.9f,0);
                yield return null;
                Capture("calm");
                Require(run.Paths[0]==0 && run.Secured==100,"bank the opening");
                Auto(27,2);
                Auto(59.90f,1);
                int carried=run.Gold;
                Require(run.Paths[1]==2&&run.Paths[2]==1&&run.Risk==3&&run.Relic==2&&carried>340,"mixed");
                Auto(60.05f,1);
                Require(passed && run.EscapeAward==carried*2 && save.Pending,"mixed clear");
                Capture("mixed");
                Choose(0);Choose(3);Choose(0);
                Require(page==Page.Home && !save.Pending,"discard mixed");
                CheckSteering();
                CheckBanking();
                int instruments=ChamberAudio.CheckInstruments(check);
                // Each alternative seed changes only the targeted first offer.
                int[] variants={14,18,72};
                using(var offers=new StreamWriter(Path.Combine(check,"first-gifts.tsv")))
                {
                    var baseline=new Expedition(0);
                    for(int id=0;id<6;id++)
                    {
                        int path=id/2;
                        int roll=id%2==0?0:variants[path];
                        Begin(false,1,false,roll);
                        Auto(9.7f,path);
                        Require(Fork && LaneChoice==path && run.Gifts[0]==-1,"preview "+id);
                        for(int j=0;j<3;j++)for(int k=0;k<3;k++)
                            Require(run.OfferedGift(j,k)==(j==0 && k==path?id:baseline.OfferedGift(j,k)),"offers "+id);
                        yield return null;
                        Capture("first-gift-"+id);
                        Auto(12.1f,path);
                        Require(run.Gifts[0]==id && run.Risk==path && run.Gifts[1]==-1,"first gift "+id);
                        offers.WriteLine($"{id}\t{roll}\t{Expedition.GiftName(id)}\t{ChamberAudio.OfferSound(id)}");
                        Home();
                    }
                }
                for(int p=0;p<3;p++)
                {
                    Begin(false,p);
                    Auto(60.05f,p);
                    Require(passed && run.Hp>0 && run.Miss==0 && save.Pending && run.Risk==p*3,"normal "+p);
                    if(p==2)
                    {
                        Capture("victory");Choose(2);Capture("details");Back();
                        Require(new ChamberSave(check).NormalBest==save.NormalBest && save.NormalBest>=run.Score,
                            "independent normal best");
                    }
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
                DrawWorld();
                Require(!Playing && run.Hp==0 && LastBlow && ImpactVisible &&
                    new ChamberSave(check).Best==best,"death or record");
                AdvanceFinalImpact(.4f);
                Require(!ImpactVisible,"endless result cleanup");
                Begin(false,0,true);Auto(24.02f,0);
                Require(passed && run.Exact==8,"demo");
                Home();
                File.WriteAllText(Path.Combine(check,"passed.txt"),$"{Screen.width}x{Screen.height} {normalGates} normal gates, 27 paths x 100 seeds, 27 steering replays, 4 banking runs, 3 landscapes, 4 reply tests, 6 cadence runs, 7 endless tiers, mixed, loss, escape, matched {tested} infinite gates, isolated save/reload, three slots, two uses, 180s infinite, pause, death, lesson, {instruments} offline instruments, muted");
                Application.Quit(0);
            }
        }

        void CheckSteering()
        {
            // Reuse one seed to measure only the player's decisions. Cross every combination,
            // including left/right reversals, at different frame rates and with one tap per fork.
            int safe=0,greedy=0,typical=0;
            for(int code=0;code<27;code++)
            {
                int[] order={code%3,code/3%3,code/9};
                Begin(false,1,false,72);
                int directed=0;
                int scored=0;
                while(Playing && clock<61)
                {
                    float now=clock+1f/(code%3==0?30:code%3==1?60:90);
                    Key tap=Key.None;
                    if(Fork && directed==forks && now>Crossing-2.4f)
                    {
                        int route=order[directed++];
                        var point=new Vector2(Width/2+(route-1)*ForkSpacing+120,H-70);
                        tap=ForkTouch(point);
                        Require(tap==(Key)(route+1),"plaque edge");
                    }
                    else if(next<chart.Gates.Length && now>=chart.Gates[next].Center)
                        tap=chart.Gates[next].Answer;
                    Tick(now,tap);
                }
                for(int j=0;j<3;j++)Require(run.Paths[j]==order[j],"single tap route");
                int expected=3+Course.EscapeRoom(run.Risk);
                for(int j=0;j<3;j++)expected+=Course.NextRoom(j,order[j]);
                foreach(var amount in run.ChapterPoints)scored+=amount;
                Require(run.Exact==expected && passed && run.Miss==0 && save.Pending && scored==run.Score &&
                    run.Relic==order[1] && run.Settled,"accounted heist");
                if(code==0)safe=run.Score;
                if(code==13)typical=run.Score;
                if(code==26)greedy=run.Score;
                Choose(0);Choose(3);Choose(0);
                Require(page==Page.Home && !save.Pending,"next route");
            }
            Require(safe<typical && typical<greedy,"same seed ceiling");
            CheckYield(new[]{safe,typical,greedy});
            File.WriteAllText(Path.Combine(check,"comparison.txt"),
                $"same seed 72, starter 1, perfect play: safe {safe} / middle {typical} / greedy {greedy}");
        }

        void CheckBanking()
        {
            // Only the second turn changes. Fail every call from 24s or 48s onward.
            // When both die, a bank must still pay out. Later it can also buy survival.
            var report=new System.Text.StringBuilder();
            foreach(int stop in new[]{24,48})
            {
                int priorScore=0;
                foreach(int middle in new[]{2,0})
                {
                    Begin(false,1,false,72);
                    Auto(15f,2);
                    Auto(24f,middle);
                    if(stop==48)Auto(48f,2);
                    while(Playing && clock<61)
                    {
                        Tick(clock+.05f,Fork?Key.Right:Key.None);
                        DrawWorld();
                    }
                    Require(run.Paths[1]==middle && run.Settled && save.Pending==passed,"bank outcome");
                    if(middle==2)
                    {
                        Require(!passed && run.Secured==0 && run.LostGold>0,"greed exposure");
                        priorScore=run.Score;
                    }
                    else
                    {
                        Require(run.Secured>0 && passed==(stop==48),"bank survival");
                        if(stop==24)Require(run.Score==priorScore+run.Secured,"secured upon failure");
                        if(stop==48)Require(run.Hp>0 && run.EscapeAward>0,"reserve after escape");
                    }
                    report.AppendLine($"miss from {stop}s, middle {middle}, cleared {passed}, hp {run.Hp}, "+
                        $"score {run.Score}, secured {run.Secured}, lost {run.LostGold}, doubled {run.EscapeAward}");
                    if(passed){Choose(0);Choose(3);Choose(0);}
                    else Home();
                }
            }
            File.WriteAllText(Path.Combine(check,"bank.txt"),report.ToString());
        }

        int CheckRoutes()
        {
            // Same chart seed, different gift roll, different skill and different seam mode.
            // Every prediction must still be true. Compare runs at each risk level.
            int total=0;
            for(int id=0;id<100;id++)
            for(int route=0;route<27;route++)
            {
                var first=new Expedition(id);
                var second=new Expedition(3063-id);
                first.StartGift(id%3);
                second.StartGift((id+1)%3);
                second.Resolve(Result.Miss,2,true);
                for(int j=0, digits=route;j<3;j++,digits/=3)
                {
                    int path=digits%3;
                    first.Choose(j,path);
                    second.Choose(j,path);
                    if(j==1){first.GiveRelic(path);second.GiveRelic(path);}
                }
                var on=new Course(judge.Sources,id,first,false,true);
                var off=new Course(judge.Sources,id,second,false,false);
                Require(on.Gates.Length==off.Gates.Length,"gift difficulty");
                int[] rooms=new int[5];
                for(int i=0;i<on.Gates.Length;i++)
                {
                    var g=on.Gates[i];
                    int room=(int)(g.Center/Trial.Passage);
                    rooms[room]++;
                    Require(g.Answer==off.Gates[i].Answer && g.Center==off.Gates[i].Center &&
                        on.Difficulty[i]==off.Difficulty[i],"unexpected scaling");
                    CheckSpacing(on,i);
                    if(room<3)Require(g.Deadline<room*Trial.Passage+Trial.ForkOpen,"fork overlap");
                    if(room==3)Require(g.Deadline<Pickup,"core overlap");
                    if(room>0 && room<=3)Require(g.Start>(room-1)*Trial.Passage+Trial.Commit,"before choice");
                    if(room==4)Require(g.Start>Pickup && g.Deadline<Trial.Duration,"escape boundary");
                    first.Resolve(Result.Success,on.Difficulty[i],true);
                    total++;
                }
                Require(rooms[0]==3 && rooms[4]==Course.EscapeRoom(first.Risk),"entry or escape");
                for(int j=0;j<3;j++)
                    Require(rooms[j+1]==Course.NextRoom(j,first.Paths[j]) &&
                        rooms[j+1]==(j==2?5:3)+first.Paths[j],"route count");
                CheckRoomShape(on,first);
            }
            var led=new Expedition(19);
            led.StartGift(2);
            led.Resolve(Result.Success,1,true);
            led.Resolve(Result.Success,1,true);
            led.Choose(0,2);
            led.Choose(1,1);
            led.GiveRelic(1);
            led.Resolve(Result.Good,1,true);
            Require(led.Combo==2 && led.Resonances==0 && led.Gold==400,"knot");
            led.Resolve(Result.Success,1,true);
            Require(led.Combo==3 && led.Resonances==1 && led.LastGold==20+led.PulseValue && led.PulseValue>=60,
                "knot into gold");
            led.Choose(2,0);
            int bank=led.Secured;
            led.Choose(2,2);
            Require(led.Gold==0 && led.Secured==bank && bank==420+led.PulseValue,"single deposit");
            led.RecoverCore();
            led.Resolve(Result.Good,1,true);
            led.Settle();
            int scored=led.Score;
            led.Settle();
            Require(led.EscapeAward==40 && led.Score==scored && led.Gold==0,"single doubling");
            return total;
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
