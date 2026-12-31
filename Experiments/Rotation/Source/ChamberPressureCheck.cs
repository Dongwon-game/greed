using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static void CheckSpacing(Course c,int i)
        {
            Gate g=c.Gates[i];
            Require(g.Start<=g.Center-g.Pattern.GoodWindowSeconds,"early Good removed");
            if(i==0){Require(!g.SecondStrike,"orphan response");return;}
            Gate prior=c.Gates[i-1];
            Require(g.Start-prior.Deadline>=.059f,"input windows collide");
            if(g.SecondStrike)
            {
                Require(!prior.SecondStrike && g.Center-prior.Center==1 && prior.Answer!=g.Answer &&
                    g.Answer!=Key.Center && (int)(prior.Center/12)==(int)(g.Center/12),"invalid answer");
            }
            else Require(g.Center-prior.Center>=1.375f,"unmarked short gap");
        }

        static void CheckRoomShape(Course c,Expedition e)
        {
            int[] replies=new int[5],offbeats=new int[5];
            foreach(var g in c.Gates)
            {
                int room=(int)(g.Center/Trial.Passage);
                if(g.SecondStrike)replies[room]++;
                if(g.Center%Trial.Beat!=0)offbeats[room]++;
            }
            for(int i=1;i<=3;i++)
            {
                int path=e.Paths[i-1];
                Require((int)c.Halls[i]==path+1,"wrong route scenery");
                Require(replies[i]==(path==2?(i==3?3:2):0) && replies[i]==c.Pairs[i],"wrong relay count");
                if(path==0)Require(offbeats[i]==0,"unexpected syncopation on bank route");
                if(path==1)Require(offbeats[i]>0,"missing syncopation");
            }
            Require(replies[4]==Course.EscapePairs(e.Risk) && c.Halls[4]==Course.RiskHall(e.Risk),"escape mismatch");
        }

        IEnumerable<object> CompareRoads()
        {
            // Same seed, time, starting gift and input quality. Only change the fork.
            string[] names={"lotus","sun","forge"};
            for(int path=0;path<3;path++)
            {
                Begin(false,1,false,72);
                Auto(9.65f,path);
                Require(forks==0 && run.Risk==0 && run.Gold==100 && hall.ShowsPreview(1,path),
                    "preview changed the stake or showed the wrong bridge");
                yield return null;
                Capture("fork-"+names[path]);
                Auto(12.40f,path);
                Require(run.Paths[0]==path && hall.ShowsHall(1,Course.RouteHall(path)),"first hall not visible");
                Require(Mathf.Abs(hall.View.transform.eulerAngles.z)<.01f && hall.View.fieldOfView==56,"camera roll");
                yield return null;
                Capture("enter-"+names[path]);
                Auto(13.55f,path);
                yield return null;
                Capture("road-"+names[path]);
                Auto(25.7f,path);
                Require(hall.ShowsHall(2,Course.RouteHall(path)),"second hall not visible");
                Auto(37.3f,path);
                Require(hall.ShowsHall(3,Course.RouteHall(path)),"vault not visible");
                yield return null;
                Capture("vault-"+names[path]);
                Auto(49.02f,path);
                Require(hall.ShowsHall(4,Course.RiskHall(run.Risk)),"escape not visible");
                yield return null;
                Capture("escape-"+names[path]);
                Auto(53.02f,path);
                yield return null;
                Capture("pursuit-"+names[path]);
                Home();
            }
            Begin(false,1,false,72);
            Auto(9.3f,2);
            Auto(11.42f,0);
            Require(hall.ShowsPreview(1,0) && run.Paths[0]==-1 && run.Gold==100,"preview reversal");
            Auto(12.5f,0);
            Require(run.Paths[0]==0 && run.Secured==100 && hall.ShowsHall(1,Hall.Lotus),"preview wager");
            Home();
        }

        void CheckReplies()
        {
            // Aim a late first input through the real tick loop. Missing or mistiming
            // that one attack must not auto-fail the next, even across a pause.
            foreach(int mode in new[]{0,1,2,3})
            {
                Begin(false,1,false,72);
                Auto(12.08f,2);
                int start=next;
                var a=chart.Gates[start];var b=chart.Gates[start+1];
                Require(!a.SecondStrike && b.SecondStrike,"expected an opening volley");
                Tick(a.Center+.22f,mode==0?Key.None:mode==1?Key.Center:a.Answer);
                Tick(a.Center+.47f,Key.None);
                Require(next==start+1 && run.Miss==(mode<=1?1:0),"double charge");
                Pause(true);Tick(b.Center,b.Answer);Pause(false);
                Require(next==start+1,"paused volley");
                Tick(b.Center+(mode==3?.21f:-.21f),b.Answer);
                Require(next==start+2 && run.Miss==(mode<=1?1:0) && run.Good==(mode<=1?1:2),"lost recovery");
                Require(!DamageNotice && !ImpactVisible,"residual first strike after recovery");
                Home();
            }
            var original=save;
            save=new ChamberSave(Path.Combine(check,"cadence"));
            try { CheckCadence(); }
            finally { save=original; Home(); }
        }

        void CheckCadence()
        {
            var report=new StringBuilder();
            // 7 rolls gold, sight and stake on the forge. All ten pairs
            // require real dodges. 72 adds sight + flame to the same pressure.
            foreach(int roll in new[]{7,72})
            foreach(int cooldown in new[]{1200,1490})
            for(int path=0;path<3;path++)
            {
                // A deliberately rate-limited player, not a human difficulty estimate.
                Begin(false,1,false,roll);
                float last=-2;
                while(Playing && clock<61)
                {
                    float now=clock+.025f;
                    Key tap=Fork?(Key)(path+1):Key.None;
                    if(next<chart.Gates.Length && now>=chart.Gates[next].Center && now-last>=cooldown*.001f)
                    {tap=chart.Gates[next].Answer;last=now;}
                    Tick(now,tap);
                }
                Require(!Playing && run.Settled && !writeFailed,"cadence settlement");
                if(path==0)Require(passed && run.Miss==0,"safe pace");
                if(path==2)
                {
                    if(cooldown==1200)
                    {
                        Require(passed && run.Miss==0 && run.Good+run.BrokenOpeners==10,
                            $"volley accounting {roll} good={run.Good} cleared={run.BrokenOpeners}");
                        Require(roll==7 ? run.Shatters==0 : run.BrokenOpeners>0 && run.Good>0,"volley loadout");
                    }
                    else Require(!passed && run.LostGold>0,"volley impact "+roll);
                }
                report.AppendLine($"seed {roll}, {cooldown}ms cooldown, route {path}, escaped {passed}, HP {run.Hp}, exact {run.Exact}, good {run.Good}, broken pairs {run.BrokenOpeners}, miss {run.Miss}, score {run.Score}, lost {run.LostGold}");
                if(passed){Choose(0);Choose(3);Choose(0);}else Home();
            }
            File.WriteAllText(Path.Combine(check,"volley.txt"),report.ToString());
        }

        // Test the notes that actually reach the runner. A palette swap, a
        // different route label or a different score cannot change these keys.
        void CheckRoutePhrases(StringBuilder report)
        {
            const int seeds=128;
            for(int path=0;path<3;path++)
            {
                var rhythms=new HashSet<ulong>[4];
                var moves=new HashSet<int>[4];
                var keys=new HashSet<int>[4];
                for(int j=0;j<4;j++)
                {
                    rhythms[j]=new HashSet<ulong>();
                    moves[j]=new HashSet<int>();
                    keys[j]=new HashSet<int>();
                }
                for(int roll=0;roll<seeds;roll++)
                {
                    var e=new Expedition(roll);
                    for(int i=0;i<3;i++)e.Choose(i,path);
                    var c=new Course(judge.Sources,roll,e,false,true);
                    for(int j=0;j<4;j++)
                    {
                        float start=(j+1)*Trial.Passage;
                        ulong mask=0;
                        int devices=0,answers=0,off=0,calls=0;
                        foreach(var g in c.Gates)
                        {
                            float t=g.Center-start;
                            if(t<0 || t>=Trial.Passage)continue;
                            Require(t*4==(int)(t*4),"off grid phrase");
                            mask|=1UL<<(int)(t*4);
                            devices=devices*4+(int)g.Side;
                            answers=answers*4+(int)g.Answer;
                            if(Expedition.Offbeat(g))off++;
                            calls++;
                            if(path==2 && j==0 && calls<=2)
                                Require(t==calls && g.Answer!=Key.Center && g.SecondStrike==(calls==2),"forge opening");
                        }
                        Require(off==(path==0?0:path==1 && j==2?3:2),"offbeat budget");
                        rhythms[j].Add(mask);
                        moves[j].Add(devices);
                        keys[j].Add(answers);
                    }
                }
                for(int j=0;j<4;j++)
                {
                    Require(rhythms[j].Count==4 && moves[j].Count>=6 && keys[j].Count>=4,"route lacks variation");
                    report.AppendLine($"route {path} room {j+1}, {seeds} seeds, {rhythms[j].Count} rhythms, {moves[j].Count} motions, {keys[j].Count} inputs");
                }
            }

            int total=0;
            for(int risk=0;risk<=6;risk++)
            {
                var e=new Expedition(83);
                for(int j=0;j<3;j++)e.Choose(j,Mathf.Clamp(risk-2*j,0,2));
                var openings=new HashSet<ulong>();
                var replies=new HashSet<int>();
                int goal=risk<2?11:risk<5?26:41;
                for(int roll=0;roll<seeds;roll++)
                {
                    Key previous=Key.None,before=Key.None;
                    float last=-3;
                    int pairs=0,answers=0;
                    ulong mask=0;
                    for(int first=0;first<18;first+=6)
                    {
                        var c=new Course(judge.Sources,roll,e,true,true,first);
                        for(int j=0;j<c.Gates.Length;j++)
                        {
                            var g=c.Gates[j];
                            CheckSpacing(c,j);
                            float at=c.Origin+g.Center;
                            Require(g.Answer!=previous || g.Answer!=before,"triple across passage");
                            Require(at-last>=(g.SecondStrike?1:1.5f),"rush across passage");
                            if(at<Trial.Passage)
                            {
                                mask|=1UL<<(int)(at*4);
                                answers=answers*4+(int)g.Answer;
                            }
                            if(at<180 && g.SecondStrike)pairs++;
                            last=at;before=previous;previous=g.Answer;
                            total++;
                        }
                    }
                    Require(pairs==goal,"endless risk identity");
                    openings.Add(mask);replies.Add(answers);
                }
                Require(openings.Count==4 && replies.Count>=8,"endless opening diversity");
                report.AppendLine($"risk {risk}, {seeds} seeds, {goal} pairs before 180s, {openings.Count} opening rhythms, {replies.Count} opening inputs");
            }
            report.AppendLine($"endless from start to 216s, {total} events");
        }

        void CheckLongPressure()
        {
            int checkedCount=0;
            var report=new StringBuilder();
            for(int risk=0;risk<=6;risk++)
            {
                var e=new Expedition(13);
                for(int j=0;j<3;j++)e.Choose(j,Mathf.Clamp(risk-2*j,0,2));
                int last=0,closed=0;
                var variations=new HashSet<string>();
                for(int first=0;first<48;first+=6)
                {
                    var c=new Course(judge.Sources,13,e,true,true,first);
                    var counts=new int[6];var pairs=new int[6];
                    var signatures=new string[6];
                    for(int i=0;i<c.Gates.Length;i++)
                    {
                        CheckSpacing(c,i);
                        Gate g=c.Gates[i];
                        int j=(int)(g.Center/12);
                        counts[j]++;
                        if(g.SecondStrike)pairs[j]++;
                        signatures[j]+=((int)g.Answer).ToString();
                        checkedCount++;
                    }
                    for(int j=0;j<6;j++)
                    {
                        Require(counts[j]>=last && pairs[j]>=closed && pairs[j]==c.Pairs[j],"endless pressure drop");
                        last=counts[j];closed=pairs[j];
                        if(first+j>=18)variations.Add(signatures[j]);
                    }
                }
                Require(last==8 && closed==(risk>=5?4:risk>=2?3:2) && variations.Count>=8,"endless variety");
                report.AppendLine($"risk {risk}: {last} calls, {closed} volleys, {variations.Count} distinct late sequences");
                CheckPursuit(risk,e,report);
            }
            report.AppendLine($"checked {checkedCount} calls across seven risk levels");
            CheckRoutePhrases(report);
            CheckPursuitPlay(report);
            File.WriteAllText(Path.Combine(check,"long-pressure.txt"),report.ToString());
        }

        void CheckPursuit(int risk,Expedition plan,StringBuilder report)
        {
            const int samples=24;
            var timings=new HashSet<ulong>();
            int turns=0,rooms=0,offbeatJumps=0,offbeatRepeats=0;
            for(int roll=0;roll<samples;roll++)
            {
                ulong previous=0;
                float last=-1;
                Key prior=Key.None,before=Key.None;
                // Seven full chart pages from 3 to 11.4 minutes. Compare the
                // overlap with the exact 36s offset used to stream the next page.
                for(int first=15;first<57;first+=6)
                {
                    var c=new Course(judge.Sources,roll,plan,true,true,first);
                    var flat=new Course(judge.Sources,roll,plan,true,false,first);
                    var nextPage=new Course(judge.Sources,roll,plan,true,true,first+3);
                    Require(c.Gates.Length==48 && flat.Gates.Length==48 && nextPage.Gates.Length==48,"pursuit density");
                    for(int j=0;j<6;j++)
                    {
                        int room=first+j;
                        int stage=room<22-risk?1:room<29-risk?2:3;
                        int replies=0,offbeats=0,centres=0,repeats=0;
                        bool accent=false;
                        ulong signature=0;
                        for(int k=0;k<8;k++)
                        {
                            int i=8*j+k;
                            var g=c.Gates[i];
                            CheckSpacing(c,i);
                            Require(g.Center==flat.Gates[i].Center && g.Side==flat.Gates[i].Side &&
                                c.Difficulty[i]==flat.Difficulty[i],"floor option changed pursuit");
                            if(i>=24)
                            {
                                var h=nextPage.Gates[i-24];
                                Require(g.Center==h.Center+36 && g.Source==h.Source && g.Side==h.Side &&
                                    g.SecondStrike==h.SecondStrike && c.Difficulty[i]==nextPage.Difficulty[i-24],
                                    "stream changed an upcoming attack");
                            }
                            float at=c.Origin+g.Center;
                            if(last>=0)Require(at-last>=(g.SecondStrike?1:1.5f) && at-last<=2.25f,"pursuit gap");
                            Require(g.Answer!=prior || g.Answer!=before,"pursuit triple");
                            bool middle=g.Answer==Key.Center;
                            bool repeat=k>0 && g.Answer==prior;
                            if(g.SecondStrike)replies++;
                            if(middle)centres++;
                            if(repeat)repeats++;
                            if(Expedition.Offbeat(g))
                            {
                                offbeats++;
                                if(middle)offbeatJumps++;
                                if(repeat)offbeatRepeats++;
                                accent|=middle || repeat;
                            }
                            float beat=g.Center-j*Trial.Passage;
                            Require(beat>=1 && beat<=11.5f && beat*4==(int)(beat*4),"attack outside musical grid");
                            signature|=1UL<<(int)(beat*4);
                            before=prior;prior=g.Answer;last=at;
                        }
                        Require(replies==(risk>=5?4:risk>=2?3:2) && offbeats==2 && centres==1 &&
                            repeats==(stage==1?0:1) && accent==(stage==3),"pursuit stage budget");
                        Require(previous!=signature,"consecutive identical rhythms");
                        previous=signature;
                        timings.Add(signature);
                        if(c.Faces[j]!=Face.Floor)turns++;
                        rooms++;
                    }
                }
            }
            Require(timings.Count==4 && offbeatJumps>0 && offbeatRepeats>0 && (turns>0)==(risk>=2),"pursuit coverage");
            report.AppendLine($"risk {risk}: {samples} seeds, {rooms} late rooms, {timings.Count} rhythms, " +
                $"repeat at {(22-risk)*12}s, combined at {(29-risk)*12}s, syncopated centre/repeat {offbeatJumps}/{offbeatRepeats}");
        }

        void CheckPursuitPlay(StringBuilder report)
        {
            // Play beyond the final change at both extremes. The fixture never
            // takes a save slot or submits its synthetic run to the record book.
            foreach(int path in new[]{0,2})
            {
                Home();
                seed=72;
                run=Expedition.Infinite(seed,new[]{path,path,path},path==0?new[]{0,6,9}:new[]{4,8,11});
                endless=true;page=Page.Play;
                firstEvaded=false;
                volleysSeen=volleysCleared=0;
                LoadChart(0);
                Auto(372,2);
                int totalPairs=path==0?43:105;
                Require(Playing && run.Miss==0 && run.Blocks==0 && run.Good==0 &&
                    chart.First==30 && run.Exact+run.Shatters==(path==0?218:235) &&
                    volleysSeen+run.FireChains==totalPairs && volleysCleared+run.BrokenOpeners==totalPairs,
                    "stream skipped or repeated an attack");
                report.AppendLine($"risk {run.Risk}, 372s streamed: {run.Exact} exact, {volleysCleared} volleys");
                int opening=next;
                while(opening<chart.Gates.Length)
                {
                    if(chart.Leads(opening) && Expedition.Offbeat(chart.Gates[opening]) &&
                        !run.WillBreak(chart.Gates[opening],true))break;
                    Auto(chart.Origin+chart.Gates[opening].Center+.06f,2);
                    opening=next;
                }
                Require(opening+1<chart.Gates.Length,"missing late syncopated volley");
                var a=chart.Gates[opening];
                float response=chart.Origin+chart.Gates[opening+1].Center;
                Auto(chart.Origin+a.Center-.12f,2);
                int landed=run.Exact;
                while(Playing && clock<chart.Origin+a.Deadline+.01f)Tick(clock+.05f,Key.None);
                Require(Playing && run.Miss+run.Blocks==1 && next==opening+1,"miss crossed into second strike");
                Auto(response+.08f,2);
                Require(Playing && run.Exact==landed+1 && run.Miss+run.Blocks==1 &&
                    volleysSeen+run.FireChains==volleysCleared+run.BrokenOpeners+1,
                    "late recovery failed");
                report.AppendLine($"risk {run.Risk}, missed opening, recovered at {response}s");
                Home();
            }
        }

        // Separate the value of gear rolls from execution. This uses real score
        // and settlement methods, not timed inputs or an estimate of human success.
        void CheckYield(int[] replay)
        {
            const int samples=1000;
            var report=new StringBuilder();
            var scores=new int[samples];
            int previousHigh=0;
            for(int path=0;path<3;path++)
            {
                int sameFamily=0;
                for(int id=0;id<samples;id++)
                {
                    var plan=new Expedition(id);
                    for(int j=0;j<3;j++)plan.Choose(j,path);
                    var c=new Course(judge.Sources,id,plan,false,true);
                    var live=new Expedition(id);
                    live.StartGift(1);
                    int chapter=0;
                    for(int i=0;i<c.Gates.Length;i++)
                    {
                        int room=(int)(c.Gates[i].Center/Trial.Passage);
                        if(room!=chapter)
                        {
                            if(room==4)live.RecoverCore();
                            else
                            {
                                live.Choose(room-1,path);
                                if(room==2)live.GiveRelic(path);
                            }
                            chapter=room;
                        }
                        if(!live.TryBreak(c.Gates[i],c.Gates[i].Center,c.Leads(i)))
                            live.Resolve(Result.Success,c.Difficulty[i],true,c.Gates[i]);
                    }
                    live.Settle();
                    Require(live.Settled && live.LostGold==0 && live.Hp>0,"settlement");
                    if(live.Gifts[0]/6==live.Gifts[1]/6 && live.Gifts[1]/6==live.Gifts[2]/6)sameFamily++;
                    scores[id]=live.Score;
                    if(id==72)Require(live.Score==replay[path],"score model vs timed run");
                }
                System.Array.Sort(scores);
                Require(scores[0]>previousHigh,"overlapping sampled perfect scores");
                previousHigh=scores[samples-1];
                report.AppendLine($"path {path}, seeds 0–999, exact play, min {scores[0]}, median {(scores[499]+scores[500])/2f}, p95 {scores[949]}, max {previousHigh}, three of one family {sameFamily}");
            }
            File.WriteAllText(Path.Combine(check,"yield.txt"),report.ToString());
        }
    }
}
