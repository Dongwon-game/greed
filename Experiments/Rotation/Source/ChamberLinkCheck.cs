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
        IEnumerable LinkReview()
        {
            var log=new StringBuilder();
            Expedition Pack(params int[] ids)=>Expedition.Infinite(72,Array.ConvertAll(ids,Expedition.GiftPath),ids);
            var straight=new Gate(judge.Sources[0],Face.Floor,2);
            var off=new Gate(judge.Sources[1],Face.Floor,4.25f);
            var answer=new Gate(judge.Sources[3],Face.Floor,5.25f,true);
            foreach(var g in new[]{straight,off,answer})
            {
                Require(g.Center-g.Warning==Trial.Beat && g.Warning>=g.Start &&
                    judge.Decide(g,g.Answer,g.Warning+Trial.Beat-g.Center)==Result.Success,"one beat cue");
                foreach(float lead in new[]{.88f,.7f,.50f,.47f})
                    Require(Mathf.Abs(lead-ChamberAudio.CueLead(lead)-Trial.Beat)<.0001f,"DSP lead");
            }
            var guard=Pack(0,1,2);
            for(int j=0;j<4;j++)guard.Resolve(Result.Success,1,false,straight);
            Require(guard.Guard && guard.LinkFired,"lotus ready");
            guard.Resolve(Result.Good,1,false,straight,.2f);
            Require(guard.Combo==4 && !guard.Guard,"preserve combo once");
            guard.Resolve(Result.Good,1,false,straight,.2f);
            Require(guard.Combo==0,"spent guard");
            var falcon=Pack(7,10,11);
            for(int j=0;j<3;j++)falcon.Resolve(Result.Success,1,false,straight);
            falcon.Resolve(Result.Good,1,false,straight,.2f);
            Require(falcon.Charge==2,"falcon Good");
            for(int j=0;j<2;j++)falcon.Resolve(Result.Success,1,false,straight);
            Require(falcon.Repeat,"echo ready");
            falcon.Resolve(Result.Success,1,false,off);
            Require(falcon.LinkBonus==44 && !falcon.Repeat,"echo once");
            var furnace=Pack(12,14,17);
            for(int j=0;j<4;j++)furnace.Resolve(Result.Good,1,false,straight,.2f);
            Require(furnace.Charge==3 && furnace.Bursts==0,"wait for exact");
            furnace.Resolve(Result.Success,1,false,straight);
            Require(furnace.Wager && furnace.Gold==0,"endless wager");
            furnace.Resolve(Result.Miss,1,false,answer);
            Require(!furnace.Wager && furnace.LinkBonus==0 && furnace.Charge==0,"broken run");
            var echo=Pack(18,19,20);
            var mixed=Pack(0,7,20);
            foreach(var g in new[]{straight,off,answer})
            {
                echo.Resolve(Result.Success,1,false,g);
                mixed.Resolve(Result.Success,1,false,g);
            }
            Require(echo.Charge==5 && mixed.LinkFired && mixed.Directions==0,"three voices");
            echo.Resolve(Result.Success,1,false,straight);
            Require(echo.LinkFired,"syncopation");
            log.AppendLine("PASS 500ms lead, guard spent, Good decay, repeat, wager broken, syncopation, three channels");
            int sets=0;
            int[,] types=new int[5,4];
            var template=Pack(0,7,20);
            var shared=new Course(judge.Sources,72,template,true,true);
            for(int a=0;a<22;a++)
            for(int b=a+1;b<23;b++)
            for(int c=b+1;c<24;c++)
            {
                var e=Pack(a,b,c);
                var reverse=Pack(c,b,a);
                types[(int)e.Style,e.FinishPath]++;
                int sum=0;
                for(int j=0;j<shared.Gates.Length;j++)
                {
                    var g=shared.Gates[j];
                    Result grade=j==8?Result.Miss:j%5==1?Result.Good:Result.Success;
                    e.Resolve(grade,shared.Difficulty[j],false,g);
                    reverse.Resolve(grade,shared.Difficulty[j],false,g);
                    Require(e.LinkBonus>=0 && e.LinkBonus<=e.LastAward && e.Gold==0 &&
                        e.Score==reverse.Score && e.Charge==reverse.Charge && e.Bursts==reverse.Bursts,"order and award");
                    sum+=e.LastAward;
                    if(e.LinkFired)Require(Array.IndexOf(e.Gifts,e.LeadGift)>=0,"unowned instrument");
                }
                Require(sum==e.Score && e.Bursts>0 && e.LinkPoints>0,"dead link");
                sets++;
            }
            Require(sets==2024,"triple count");
            for(int i=0;i<5;i++)
            {
                for(int j=0;j<4;j++)Require(types[i,j]>0,"missing interaction");
                log.AppendLine($"{(Expedition.Link)i}   {types[i,0]} / {types[i,1]} / {types[i,2]} / {types[i,3]}");
            }
            // Equal risk, same route, same chart, same input. Compare actual proc times.
            foreach(var e in new[]{Pack(0,2,4),Pack(6,7,8),Pack(12,13,14),Pack(18,19,20),Pack(0,7,20)})
            {
                log.Append($"{e.Style} risk {e.Risk} :");
                for(int j=0;j<shared.Gates.Length;j++)
                {
                    var g=shared.Gates[j];
                    e.Resolve(j%6==1?Result.Good:Result.Success,shared.Difficulty[j],false,g);
                    if(e.LinkFired)log.Append($" {g.Center:F2}s/{e.LeadGift}");
                }
                log.AppendLine($"   score={e.Score}, bursts={e.Bursts}, link={e.LinkPoints}");
            }
            Begin(false,1,false,72);
            Auto(36.1f,2);
            while(clock<47 && !run.LinkFired)Auto(clock+.04f,2);
            Require(run.LinkFired && run.LinkGold>0 && run.Gold>=run.LinkGold && run.LinkPoints>0,"gold on road");
            Auto(clock+.27f,2);
            Require(hall.SongVisible,"build seal timing");
            yield return null;
            Capture("link-burst");
            log.AppendLine($"normal run before escape {clock:F2}s, score {run.Score}, link {run.LinkPoints}, held link gold {run.LinkGold}");
            Home();
            Require(!hall.SongVisible,"seal carried to menu");
            File.WriteAllText(Path.Combine(check,"links.txt"),log.ToString());
        }
    }
}
