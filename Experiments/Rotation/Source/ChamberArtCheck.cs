using System;
using System.Collections;
using System.IO;
using System.Text;
using Key=GreedLast.GreedLastRunChannel;
using Result=GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        IEnumerable ArtReview()
        {
            var log=new StringBuilder();
            var original=save;
            try
            {
                var rules=new SeasonRules(0);
                string dir=Path.Combine(check,"follow-ups");
                save=new ChamberSave(dir,()=>rules);
                Home();
                // An actual first-room draw for every single ID. No forced equip.
                for(int id=0;id<24;id++)
                {
                    int path=Expedition.GiftPath(id),roll=0;
                    while(roll<2000 && new Expedition(roll).OfferedGift(0,path)!=id)roll++;
                    Require(roll<2000,"draw skill "+id);
                    Begin(false,1,false,roll);
                    Auto(12.1f,path);
                    Require(run.Gifts[0]==id,"wrong road offer");
                    int hand=Expedition.Gesture(id);
                    while(next<chart.Gates.Length && chart.Gates[next].Center<19.5f)
                    {
                        Gate g=chart.Gates[next];
                        bool offer=SpaceForArt(next);
                        Auto(g.Center-.10f,path);
                        Tick(g.Center,g.Answer,g.Answer);
                        Require(offer==artOpen && run.Miss==0,"offer before follow-up "+id);
                        if(!offer)continue;
                        int before=next;
                        if(id==0||id==2||id==14)
                        {
                            DrawWorld();yield return null;Capture("art-hint-"+hand);
                        }
                        if(hand==0)
                            for(int j=0;j<7;j++)Tick(clock+.05f,Key.None,g.Answer);
                        else Tick(artTarget,hand==1?g.Answer:grabKey);
                        Require(run.Casts==1 && run.FiredGifts==1<<id && run.FX!=PowerFX.None &&
                            !artOpen && !run.UseArt(hand) && next==before,"first skill "+id);
                        log.AppendLine($"{id} road {path} seed {roll} hand {hand} {run.FX} {run.ActionName}");
                        break;
                    }
                    Require(run.Casts==1 && run.Miss==0,"missing normal skill "+id);
                    Home();
                }
                // A paid active shot, then the same charged build using a regular dodge.
                for(int pass=0;pass<2;pass++)
                {
                    StartShowcase();
                    var g=chart.Gates[0];
                    Tick(g.Center,g.Answer);
                    Tick(artTarget,grabKey);DrawWorld();
                    Require(run.Marked && (run.FX&PowerFX.Flame)!=0,"dash and sun load");
                    Tick(clock+.17f,Key.None);DrawWorld();
                    Require(hall.DashTravel>.1f && hall.PowerVisible,"visible lunge");
                    if(pass==0){yield return null;Capture("dash");}
                    int index=next;
                    Gate target=chart.Gates[index];
                    Require(!target.SecondStrike,"shot opportunity");
                    Auto(target.Warning-.20f,0);
                    if(pass==0)
                    {
                        DrawWorld();yield return null;Capture("shot-hint");
                        int earned=run.Score;
                        Tick(target.Warning,Grab(target.Answer,target.Side));DrawWorld();
                        Require(hall.Shattered(index) && next==index+1 && run.Shatters==1 &&
                            !run.Marked && run.FirePending && run.Exact==1 && run.Miss==0 &&
                            run.Score-earned==476,"one manual shot");
                        Tick(clock+.16f,Key.None);DrawWorld();
                        yield return null;Capture("shot");
                        Tick(target.Center,Key.None);DrawWorld();
                        Require(hall.Shattered(index) && hall.Shattered(index+1) && !run.FirePending &&
                            run.FireChains==1 && run.Shatters==2 && next==index+2 &&
                            run.Score-earned==476 && run.Exact==1,"single delayed follow-up");
                        Tick(clock+.15f,Key.None);DrawWorld();
                        yield return null;Capture("double-fire");
                    }
                    else
                    {
                        Tick(target.Center,target.Answer);
                        Require(run.Marked && run.Shatters==0 && run.Exact==2,"ordinary dodge while loaded");
                    }
                    Home();
                }
                void Sample(int a,int b,int c)
                {
                    workshopGifts[0]=a;workshopGifts[1]=b;workshopGifts[2]=c;StartShowcase();
                }
                Sample(0,1,13);
                var first=chart.Gates[0];
                Tick(first.Center,first.Answer,first.Answer);
                Tick(clock+.33f,Key.None,first.Answer);DrawWorld();
                Require(run.Barrier,"ward pairing");
                yield return null;Capture("ward");
                int hp=run.Hp,score=run.Score;
                Tick(chart.Gates[next].Deadline+.01f,Key.None);
                Require(run.Parried && run.Blocks==1 && run.Hp==hp && run.CounterReady,"retaliation");
                if(chart.Gates[next].SecondStrike)
                {
                    Gate tail=chart.Gates[next];
                    Tick(tail.Center,tail.Answer);score=run.Score;
                }
                int counter=next;
                Tick(chart.Gates[counter].Warning,Key.None);
                Tick(clock+.16f,Key.None);DrawWorld();
                Require(hall.Shattered(counter) && run.Score==score && run.Shatters==1 &&
                    run.BrokenByHand==0 && !run.Barrier,"unpaid counter");
                yield return null;Capture("counter");
                Home();

                // Single pass of the shared rules in both directions over every unordered build.
                var beat=new Gate(judge.Sources[1],Face.Floor,2);
                var off=new Gate(judge.Sources[0],Face.Floor,6.25f);
                int rows=0,seen=0;
                Expedition Pack(params int[] ids)=>Expedition.Infinite(19,Array.ConvertAll(ids,Expedition.GiftPath),ids);
                for(int a=0;a<22;a++)for(int b=a+1;b<23;b++)for(int c=b+1;c<24;c++)
                {
                    var e=Pack(a,b,c);var mirror=Pack(c,b,a);
                    int ids=(1<<a)|(1<<b)|(1<<c),active=0;
                    for(int j=0;j<18;j++)
                    {
                        Gate note=j%2==0?beat:off;
                        var grade=j%5==4?Result.Miss:j%3==1?Result.Good:Result.Success;
                        int hand=Expedition.Gesture(e.Gifts[j%3]);
                        foreach(var sample in new[]{e,mirror})
                        {
                            if(sample.Marked && (j%4==0 || sample.CounterReady))
                            {
                                Require(sample.BreakDevice(note,!sample.CounterReady,j) &&
                                    !sample.BreakDevice(note,true,j),"single device");
                                continue;
                            }
                            sample.Resolve(grade,2,false,note);
                            if(grade==Result.Miss)continue;
                            Require(sample.UseArt(hand) && !sample.UseArt(hand) &&
                                (sample.FiredGifts&~ids)==0 && sample.FX!=PowerFX.None,"skill mask");
                            active|=sample.FiredGifts;
                        }
                        Require(e.Score==mirror.Score && e.Hp==mirror.Hp && e.FX==mirror.FX &&
                            e.FiredGifts==mirror.FiredGifts && e.Hp<=e.MaxHp && e.Blocks<=3 &&
                            e.HitsRecovered<=2 && e.Stake<=144 && e.Shatters<=2*e.Casts+e.Blocks,"bounded actions");
                    }
                    Require(active==ids,"inactive member "+a+"/"+b+"/"+c);
                    seen|=active;rows++;
                }
                Require(seen==0xffffff && rows==2024,"full deck");
                log.AppendLine($"PASS {rows} trios, reverse order, bounded actions, all 24 active");
                var gamble=Pack(17,11,4);
                gamble.Resolve(Result.Success,3,false,beat);gamble.UseArt(2);
                int bank=gamble.Stake;
                gamble.Resolve(Result.Success,3,false,off);gamble.UseArt(0);
                Require(bank>0 && gamble.Stake==0 && gamble.RaidAward>=2*bank,"bank earned stake");
                gamble.Resolve(Result.Success,3,false,beat);gamble.UseArt(2);
                gamble.Resolve(Result.Miss,3,false,beat);
                Require(gamble.Stake==0 && gamble.Miss==1,"failed bet");
                var pack=Pack(14,5,13);
                pack.StartGift(1);
                Require(save.Offer(pack) && save.Store(0),"equipment");
                for(int pass=0;pass<2;pass++)
                {
                    Prepare(0);Begin(true,1);
                    Require(Playing && run.Casts==0 && run.HitsRecovered==0 && !run.Barrier,"fresh challenge");
                    Tick(chart.Gates[next].Deadline+.01f,Key.None);
                    while(clock<32 && run.Casts==0)
                    {
                        var g=chart.Gates[next];
                        Tick(g.Center,g.Answer);
                        if(artOpen)Tick(artTarget,grabKey);
                    }
                    Require(run.Miss==1 && run.HitsRecovered==1 && run.Hp==run.MaxHp,"recovery dash");
                    Finish(false);
                    Require(!writeFailed && save.Uses(0)==1-pass,"art use count");
                    var prior=new ChamberSave(dir,()=>rules).RestoreResult(out _,out _,out _,out _);
                    Require(prior!=null && prior.Score==run.Score && prior.Hp==run.Hp &&
                        prior.HitsRecovered==1 && prior.Miss==1,"healing reload");
                    Require(save.ClearResult(),"clear isolated result");
                    Home();
                }
                log.AppendLine("PASS shot, skip, ward, counter, stake, two restored healing runs");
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
