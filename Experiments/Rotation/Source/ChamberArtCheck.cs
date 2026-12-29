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
                save=new ChamberSave(Path.Combine(check,"follow-ups"),()=>rules);
                Home();
                foreach(int path in new[]{0,1,2})
                {
                    Begin(false,1,false,72);
                    Auto(12.1f,path);
                    int attempts=0;
                    while(clock<19.2f && attempts<2)
                    {
                        var g=chart.Gates[next];
                        if(g.Center>=19.4f)break;
                        bool offer=SpaceForArt(next);
                        // Auto releases between ticks, so start the hold explicitly.
                        Auto(g.Center-.10f,path);
                        Tick(g.Center,g.Answer,g.Answer);
                        DrawWorld();
                        Require(offer==artOpen && run.Miss==0,"dodge before art");
                        if(!offer)continue;
                        Require(!g.SecondStrike || !chart.Leads(next-1),"follow-up on first hit");
                        int before=next;
                        if(attempts==0)
                        {
                            DrawWorld();yield return null;
                            Capture("art-hint-"+path);
                        }
                        if(path==0)
                        {
                            for(int j=0;j<7;j++)Tick(clock+.05f,Key.None,g.Answer);
                        }
                        else Tick(artTarget,path==1?g.Answer:Grab(g.Answer,g.Side));
                        Require(!artOpen && artFlashKind==path && artAt>=g.Center && next==before,
                            $"art path {path}, fire {artAt}, center {g.Center}, next {next}/{before}");
                        attempts++;
                        if(attempts==1)
                        {
                            Tick(clock+.12f,Key.None);DrawWorld();
                            yield return null;
                            Capture("art-action-"+path);
                        }
                    }
                    Require(attempts>0 && run.Miss==0,"no optional input");
                    if(path==0)
                    {
                        Require(run.Barrier,"two holds charge shield");
                        int life=run.Hp,score=run.Score;
                        Tick(chart.Gates[next].Deadline+.01f,Key.None);
                        Require(run.Hp==life && run.Score==score && run.Parried && run.Blocks==1 && !run.Barrier,"shield guard");
                    }
                    if(path==1)Require(run.EchoTotal>0,"repeated tap did not echo");
                    if(path==2)Require(run.Raids==attempts && run.RaidTotal>0,"loot");
                    log.AppendLine($"path {path}, active {attempts}, blocks {run.Blocks}, echo {run.EchoTotal}, loot {run.RaidTotal}");
                    Home();
                }
                // Three tactics on the same seed, identical loadout and same first inputs.
                var pack=Expedition.Infinite(19,new[]{0,1,2},new[]{0,7,20});
                pack.StartGift(1);
                Require(save.Offer(pack) && save.Store(0),"mixed equipment");
                for(int pass=0;pass<2;pass++)
                {
                    Prepare(0);
                    Begin(true,1);
                    Require(Playing && run.Blocks+run.Raids+run.EchoTotal==0 && !run.Barrier,"fresh challenge");
                    int usedArts=0;
                    while(clock<42)
                    {
                        float t=clock+.025f;
                        Key press=Key.None,held=Key.None;
                        if(artOpen)
                        {
                            if(usedArts>0 && pass==0 && !run.Barrier)held=artKey;
                            else if(t>=artTarget)press=usedArts%2==0?artKey:grabKey;
                        }
                        if(next<chart.Gates.Length && chart.Gates[next].Center<=t)press=chart.Gates[next].Answer;
                        bool waiting=artOpen;
                        Tick(t,press,held);
                        if(waiting && !artOpen)usedArts++;
                    }
                    Require(run.Miss==0 && run.Raids>0 && run.Chains>0 && run.EchoTotal>0,"chain inputs");
                    if(pass==0)Require(run.Barrier,"echo to ward");
                    log.AppendLine($"attempt {pass}, chain {run.Chains}, echo {run.EchoTotal}, raids {run.Raids}, award {run.RaidTotal}");
                    Finish(false);
                    Require(!writeFailed && save.Uses(0)==1-pass,"art use count");
                    var copy=new ChamberSave(Path.Combine(check,"follow-ups"),()=>rules);
                    var prior=copy.RestoreResult(out _,out _,out _,out _);
                    Require(prior!=null && prior.Score==run.Score,"art score reload");
                    Require(save.ClearResult(),"clear isolated result");
                    Home();
                }
                var note=new Gate(judge.Sources[1],Face.Floor,2);
                pack.Resolve(Result.Success,1,false,note);
                Require(pack.UseArt(1),"prime echo");
                pack.Resolve(Result.Success,1,false,note);
                Require(pack.UseArt(0) && pack.Barrier && pack.Chains==1,"echo to shield in one hold");
                int[][] sets={new[]{0,1,6},new[]{2,3,7},new[]{4,5,8},new[]{0,7,20}};
                foreach(var ids in sets)
                {
                    var e=Expedition.Infinite(72,Array.ConvertAll(ids,Expedition.GiftPath),ids);
                    for(int i=0;i<8;i++)
                    {
                        e.Resolve(Result.Success,2,false,note);
                        int pick=ids[0]==0 && ids[1]==7 ? 1+i%2:e.Paths[0];
                        if(!e.CanPlay(pick))continue;
                        Require(e.UseArt(pick) && !e.UseArt(pick),"one reward only");
                    }
                    int before=e.Hp;
                    e.Resolve(Result.Miss,2,false,note);
                    Require(e.Hp==before-(e.Level(0)==3?0:1) && !e.EchoArmed,"isolated interception");
                    log.AppendLine($"same 8 dodges+miss {string.Join("/",ids)} blocks {e.Blocks} echo {e.EchoTotal} steal {e.RaidTotal} chains {e.Chains}");
                }
                File.WriteAllText(Path.Combine(check,"arts.txt"),log.ToString());
            }
            finally{save=original;Home();}
        }
    }
}
