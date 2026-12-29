using System;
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
        IEnumerable<object> ConditionReview()
        {
            var runner=hall.Athlete;
            float minDrop=1,minLean=1,drift=0,reset=0;
            for(int i=0;i<80;i++)
            {
                float d=i*GreedLastCorridorRunner.Cycle/40;
                void Pose(float amount)=>runner.RunPose(Vector3.zero,d,Move.None,1,0,false,hurt:amount);
                Pose(0);
                var head=runner.HeadPoint;
                var foot=runner.Support;
                var other=runner.RightSupport;
                var wrist=runner.Wrist;
                Pose(1);
                minDrop=Mathf.Min(minDrop,head.y-runner.HeadPoint.y);
                minLean=Mathf.Min(minLean,runner.HeadPoint.x-head.x);
                drift=Mathf.Max(drift,Vector3.Distance(runner.Support,foot),Vector3.Distance(runner.RightSupport,other));
                Pose(0);
                reset=Mathf.Max(reset,Vector3.Distance(head,runner.HeadPoint),Vector3.Distance(wrist,runner.Wrist));
            }
            string stats=$"80 phases, min drop {minDrop} m, min lean {minLean} m, foot change {drift} m, reset {reset} m";
            File.WriteAllText(Path.Combine(check,"condition.txt"),stats);
            Require(minDrop>.025f && minLean>.04f && drift<.001f && reset<.001f,stats);

            // Three real approaches, matched for time, seed, route, phase and camera.
            foreach(int count in new[]{0,2,5})
            {
                Begin(false,1,false,72);
                Require(Strain==0,"fresh posture");
                for(int frame=0;frame<=450;frame++)
                {
                    float t=frame/30f;
                    var gate=chart.Gates[next];
                    Key k=Fork?Key.Right:Key.None;
                    if(t>=gate.Center)
                        k=next<count?(gate.Answer==Key.Left?Key.Right:Key.Left):gate.Answer;
                    Tick(t,k);
                    DrawWorld();
                }
                Require(run.Hp==6-count && Mathf.Abs(Strain-(count==0?0:.11f+.89f*count/5f))<.001f,
                    "persistent strain "+count);
                yield return null;
                Capture("guard-"+run.Hp);
                var level=Strain;
                Pause(true);Tick(clock+1,Key.None);Pause(false);DrawWorld();
                Require(Mathf.Abs(Strain-level)<.0001f,"injury pause");
                Auto(47.4f,2);
                Auto(48.5f,2);
                Require(run.RecoveredCore && (count==0?Strain==0:Strain<level) &&
                    run.Hp==Math.Min(6,7-count),"recovery");
                Home();
                Require(Strain==0,"injury reset");
            }
            File.AppendAllText(Path.Combine(check,"condition.txt"),"\nHP 6/4/1, pause, recovery, reset");
            if(Screen.width!=1280 || !Array.Exists(Environment.GetCommandLineArgs(),x=>x=="-chamberRunFrames"))
                yield break;

            // Render an actual mixed run up to the last step before settlement.
            // Log music levels and event frames for an offline, silent preview.
            Begin(false,1,false,72);
            Directory.CreateDirectory(Path.Combine(check,"ensemble"));
            float tap=-1,warn=-1,lastSolo=-10;
            int announced=-1;
            using(var log=new StreamWriter(Path.Combine(check,"ensemble.txt")))
            {
                for(int frame=0;frame<1800;frame++)
                {
                    float t=frame/30f;
                    var k=Fork?(Key)(forks+1):Key.None;
                    string cue="-",judgeCue="-",rewardCue="-";
                    int stage=forks,miss=run.Miss;
                    bool core=run.RecoveredCore;
                    if(next<chart.Gates.Length)
                    {
                        var g=chart.Gates[next];
                        if(next!=announced && t>=g.Warning)
                        {
                            announced=next;
                            tap=g.Center;
                            warn=g.Warning;
                            cue=g.Answer==Key.Left?"TrapRight":g.Answer==Key.Right?"TrapLeft":"TrapCenter";
                            if(Expedition.Offbeat(g))cue+="+Between";
                        }
                        if(t>=g.Center)
                        {
                            bool bad=next==1 || next==5 || next==7 || next==9 || next==12 || next==14;
                            k=bad?(g.Answer==Key.Left?Key.Right:Key.Left):g.Answer;
                        }
                    }
                    int before=next;
                    Tick(t,k);
                    DrawWorld();
                    if(next>before)
                    {
                        judgeCue=run.Miss>miss?"TrapHit":"EscapeExact";
                        if(run.LinkFired)
                        {
                            rewardCue=ChamberAudio.GiftCue(run.LeadGift);
                            lastSolo=t;
                        }
                        else if(run.LastGold>20)rewardCue="Resonance";
                    }
                    if(stage!=forks)rewardCue=ChamberAudio.GiftCue(run.Gifts[stage]);
                    if(!core && run.RecoveredCore)rewardCue="Core";
                    log.Write($"{frame} {cue} {judgeCue} {rewardCue} {run.Hp} {run.MaxHp}");
                    ChamberAudio.WriteMix(log,t,run,tap,warn,lastSolo);
                    yield return null;
                    Capture(Path.Combine("ensemble",frame.ToString("D4")),true);
                }
            }
            Require(Playing && run.Good==0 && run.Miss==6 && run.RecoveredCore &&
                run.Paths[0]==0 && run.Paths[1]==1 && run.Paths[2]==2,"mixed run");
            Home();
        }
    }
}
