using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using Key=GreedLast.GreedLastRunChannel;
using Result=GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        void TouchReview()
        {
            var left=new Vector2(Screen.width/6f,Screen.height*.5f);
            var right=new Vector2(Screen.width*5f/6f,Screen.height*.5f);
            var fingers=new[]{
                new Touch{position=left,phase=TouchPhase.Stationary},
                new Touch{position=right,phase=TouchPhase.Began}
            };
            Touch Sample(int i)=>fingers[i];
            bool Press(int count)=>ReadPress(count,Sample,true,left,out pointerPixel);
            Require(Press(2) && Trial.Touch(CursorPoint.x/Width)==Key.Right,"fresh second thumb");
            fingers[1].phase=TouchPhase.Moved;
            Require(!Press(2),"no held tap or emulated mouse");
            fingers[0].phase=fingers[1].phase=TouchPhase.Began;
            Require(Press(2) && Trial.Touch(CursorPoint.x/Width)==Key.Left,"one simultaneous tap");
            fingers[0].phase=fingers[1].phase=TouchPhase.Ended;
            Require(!Press(2) && Press(0) && pointerPixel==left,"release and mouse fallback");
            pointerPixel=Vector2.zero;
        }

        IEnumerable ArtReview()
        {
            var log=new StringBuilder();
            var original=save;
            try
            {
                var rules=new SeasonRules(0);
                string dir=Path.Combine(check,"one-tap");
                save=new ChamberSave(dir,()=>rules);
                Home();
                TouchReview();
                ContrastReview(log);
                log.AppendLine("PASS fresh thumb, no hold, single simultaneous tap, release, mouse fallback");
                Expedition Pack(params int[] ids)=>Expedition.Infinite(19,Array.ConvertAll(ids,Expedition.GiftPath),ids);
                var beat=new Gate(judge.Sources[0],Face.Floor,2);
                var off=new Gate(judge.Sources[1],Face.Floor,6.25f);
                var pair=new Gate(judge.Sources[3],Face.Floor,7.25f,true);
                for(int id=0;id<24;id++)
                {
                    int path=Expedition.GiftPath(id),roll=0;
                    while(roll<2000 && new Expedition(roll).OfferedGift(0,path)!=id)roll++;
                    Require(roll<2000,"draw "+id);
                    var e=new Expedition(roll);
                    e.Choose(0,path);
                    int active=0;
                    foreach(var g in new[]{beat,off,pair,beat,off,pair})
                    {
                        e.Resolve(Result.Success,2,true,g);
                        active|=e.FiredGifts;
                    }
                    Require(active==(1<<id),"inactive "+id);
                    log.AppendLine($"{id} {Expedition.GiftName(id)} casts {e.Casts}");
                }
                var pivot=Pack(2,3,18);
                var tempo=Pack(2,19,18);
                foreach(var e in new[]{pivot,tempo})
                {
                    e.Resolve(Result.Success,2,false,beat);
                    e.Resolve(Result.Success,2,false,off);
                }
                Require(pivot.Barrier && !tempo.Barrier && pivot.Vision==0 && tempo.Vision>=2,
                    "same inputs, turn shield vs tempo preview");
                log.AppendLine($"2/3/18 shield {pivot.Barrier} vs 2/19/18 vision {tempo.Vision}");
                foreach(var first in new[]{Result.Success,Result.Good,Result.Miss})
                foreach(var last in new[]{Result.Success,Result.Good})
                {
                    var test=Pack(14,1,3);
                    test.Resolve(first,1,false,off);
                    test.Resolve(last,1,false,pair);
                    int earned=first==Result.Miss?0:last==Result.Good?24:first==Result.Good?40:64;
                    Require(test.GiftBonus==earned && ((test.FiredGifts&(1<<14))!=0)==(earned>0) &&
                        ((test.FX&PowerFX.Dash)!=0)==(earned>0),
                        "breakthrough payout "+first+"/"+last);
                    log.AppendLine($"pair {first}/{last} +{test.GiftBonus}");
                }
                var cut=Pack(14,1,3);
                for(int i=0;i<6;i++)cut.Resolve(Result.Success,1,false,beat);
                Require(cut.CounterReady && cut.TryBreak(off,off.Center,true),"counter before breakthrough");
                cut.Resolve(Result.Success,1,false,pair);
                Require(cut.GiftBonus==0 && (cut.FiredGifts&(1<<14))==0 && (cut.FX&PowerFX.Dash)==0,
                    "broken opener gave breakthrough");
                var riposte=Pack(1,23,0);
                for(int i=0;i<6;i++)riposte.Resolve(Result.Success,1,false,beat);
                Require(riposte.CounterReady && riposte.TryBreak(off,off.Center,true) &&
                    !riposte.WillBreak(pair,false),"counter clears only opener");
                riposte.Resolve(Result.Success,1,false,pair);
                Require(riposte.GiftBonus==10,"no perfect pair bonus for a counter");
                riposte.Resolve(Result.Success,1,false,off);
                riposte.Resolve(Result.Success,1,false,pair);
                Require(riposte.GiftBonus==70,"real perfect pair after counter");
                var gamble=Pack(17,11,4);
                gamble.Resolve(Result.Success,3,false,beat);
                Require(gamble.Stake==24,"first stake");
                gamble.Resolve(Result.Miss,3,false,off);
                Require(gamble.LostStake==24 && gamble.Stake==0,"lost stake");
                for(int s=0;s<2;s++)
                {
                    int seedId=0;
                    while(new Expedition(seedId).OfferedGift(0,2)!=17)seedId++;
                    var heist=new Expedition(seedId);
                    heist.Choose(0,2);
                    heist.Resolve(Result.Success,2,true,beat);
                    int amount=heist.Gold+heist.Stake;
                    heist.Choose(1,s);
                    if(s==0)Require(heist.Secured==amount && heist.BankedStake==24 && heist.Stake==0,"fork cash");
                    else
                    {
                        Require(heist.Stake==24 && heist.BankedStake==0,"roll over");
                        heist.Choose(2,2);heist.RecoverCore();
                        int expected=(heist.Gold+heist.Stake)*2;
                        heist.Settle();
                        Require(heist.EscapeAward==expected && heist.BankedStake==24,"escape cash");
                    }
                }

                StartShowcase();
                for(int i=0;i<5;i++)
                {
                    var g=chart.Gates[i];
                    Key tap=Trial.Touch(((int)g.Answer-.5f)/3);
                    Tick(g.Center,tap);DrawWorld();
                    Require(run.Exact==i+1 && run.Casts<=i+1,"one tap per gate");
                    if(i==3)Require(run.Marked && hall.MarkedGate==-1,"charge waits for pair");
                    if(i==4)Require(hall.MarkedGate==5,"mark actual pair opener");
                    if(i==2)
                    {
                        Tick(clock+.16f,Key.None);DrawWorld();
                        Require(hall.DashTravel>.1f && hall.PowerVisible,"lunge");
                        yield return null;Capture("dash");
                    }
                }
                int score=run.Score;
                var head=chart.Gates[5];
                Tick(head.Warning,Key.None);DrawWorld();
                Require(hall.Shattered(5) && run.FirePending && !run.TryBreak(head,head.Center,true),"once");
                Require(hall.MarkedGate==6,"fire marks only the second device");
                Pause(true);Tick(head.Center,Key.None);Pause(false);
                Require(run.FirePending && next==6,"no background action");
                Tick(head.Center,Key.None);DrawWorld();
                Require(hall.Shattered(6) && run.Shatters==2 && run.Score==score && run.Exact==5,"no free score");
                Require(hall.MarkedGate==-1,"no stale target after fire");
                Tick(clock+.12f,Key.None);DrawWorld();
                yield return null;Capture("double-fire");
                Home();
                workshopGifts[0]=0;workshopGifts[1]=1;workshopGifts[2]=13;
                StartShowcase();
                Auto(5.4f,0);
                int life=run.Hp;
                Require(run.Barrier,"protection");
                Tick(chart.Gates[next].Deadline+.01f,Key.None);
                Require(run.Hp==life && run.Parried && run.CounterReady,"shield");
                Tick(chart.Gates[next].Warning,Key.None);DrawWorld();
                Require(run.Shatters==1 && run.Blocks==1,"counter");
                yield return null;Capture("counter");
                Home();

                var pack=Pack(14,5,13);
                pack.StartGift(1);
                Require(save.Offer(pack) && save.Store(0),"equipment");
                for(int pass=0;pass<2;pass++)
                {
                    Prepare(0);Begin(true,1);
                    Require(Playing && run.Casts==0 && run.HitsRecovered==0,"fresh");
                    Tick(chart.Gates[next].Deadline+.01f,Key.None);
                    Auto(15,0);
                    Require(run.Miss==1 && run.HitsRecovered==1 && run.Hp==run.MaxHp,"recovery dash");
                    Finish(false);
                    Require(!writeFailed && save.Uses(0)==1-pass,"use count");
                    var prior=new ChamberSave(dir,()=>rules).RestoreResult(out _,out _,out _,out _);
                    Require(prior!=null && prior.Score==run.Score && prior.Hp==run.Hp &&
                        prior.HitsRecovered==1 && prior.Miss==1,"healing reload");
                    Require(save.ClearResult(),"clear isolated result");Home();
                }
                log.AppendLine("PASS 24 automatic powers, touch-only dash, flame, pause, counter, stake, two restored healing runs");
                File.WriteAllText(Path.Combine(check,"arts.txt"),log.ToString());
            }
            finally
            {
                workshopGifts[0]=14;workshopGifts[1]=5;workshopGifts[2]=23;
                save=original;Home();
            }
        }
    }
}
