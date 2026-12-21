using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Move = GreedLast.GreedLastAvoidanceType;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        IEnumerable<object> ImpactReview()
        {
            // Use the actual input path and the first four devices of the
            // lesson. No slots, settlement, profile writes or rewards.
            void Step(float now,Key key=Key.None)
            {
                Tick(now,key);
                DrawWorld();
            }
            void Hit(Gate gate,string reason,int count,int initialHp)
            {
                Require(ImpactVisible && DamageNotice && ImpactFace==gate.Side && DamageReason==reason,
                    "impact feedback "+reason);
                Require(run.Miss==count && run.Hp==initialHp-count,"impact health "+reason);
            }

            Begin(false,0,true,72);
            var gates=chart.Gates;
            int hp=run.Hp;
            Step(gates[0].Start-.05f,Key.Right);
            Require(next==0 && run.Hp==hp && !DamageNotice && !ImpactVisible &&
                pose==Move.Twist && direction>0,"free dodge");
            Step(gates[0].Center,Key.Right);
            Step(clock+.09f);
            Hit(gates[0],"방향 실수",1,hp);
            Require(!missed && pose==Move.Twist && direction>0,"wrong tap keeps requested pose");
            yield return null;
            Capture("impact-wrong");
            float pausedAt=clock;
            Pause(true);
            Tick(clock+.8f,Key.None);
            Pause(false);
            DrawWorld();
            Require(clock==pausedAt,"impact pause");
            Hit(gates[0],"방향 실수",1,hp);
            Step(gates[0].Center+.38f);
            Require(!ImpactVisible && DamageNotice,"burst ends before notice");
            Step(gates[0].Center+.67f);
            Require(!ImpactVisible && !DamageNotice,"impact notice expired");
            float early=gates[1].Center-.45f;
            Require(gates[1].Answer==Key.Left && early>=gates[1].Start &&
                early<gates[1].Center-gates[1].Pattern.GoodWindowSeconds,"early window");
            Step(early,Key.Left);
            Step(clock+.09f);
            Hit(gates[1],"너무 일러요",2,hp);
            Require(!missed && pose==Move.Twist && direction<0,"early tap keeps left dodge");
            yield return null;
            Capture("impact-early");
            Step(gates[2].Deadline+.01f);
            Step(clock+.09f);
            Hit(gates[2],"놓침",3,hp);
            Require(missed && next==3,"unattended stumble");
            yield return null;
            Capture("impact-timeout");
            float late=gates[3].Center+.38f;
            Require(gates[3].Answer==Key.Right && late<=gates[3].Deadline &&
                late>gates[3].Center+gates[3].Pattern.GoodWindowSeconds,"late window");
            Step(late,Key.Right);
            Step(clock+.09f);
            Hit(gates[3],"너무 늦어요",4,hp);
            Require(!missed && pose==Move.Twist && direction>0,"late tap keeps right dodge");
            yield return null;
            Capture("impact-late");
            Home();
            Require(!ImpactVisible && !DamageNotice,"impact home reset");

            Begin(false,0,true,72);
            Require(!ImpactVisible && !DamageNotice && run.Hp==hp,"impact restart");
            Step(chart.Gates[0].Center+.20f,Key.Center);
            Step(clock+.09f);
            Require(run.Good==1 && !ImpactVisible && !DamageNotice,"no Good impact");
            Step(chart.Gates[1].Center,Key.Left);
            Step(clock+.09f);
            Require(run.Exact==1 && run.Miss==0 && run.Hp==hp && !ImpactVisible && !DamageNotice,
                "no exact impact");
            Home();

            string report="Lesson 72: free, wrong, early, timeout, late, Good, exact, pause, expiry, reset";
            if(Screen.width==1280 && Screen.height==720 &&
                System.Array.Exists(System.Environment.GetCommandLineArgs(),x=>x=="-chamberRunFrames"))
            {
                Begin(false,0,true,72);
                Directory.CreateDirectory(Path.Combine(check,"impact"));
                int timeout=-1;
                for(int i=0;i<540;i++)
                {
                    float now=i/60f;
                    Key tap=i==120?Key.Right:i==228?Key.Left:i==480?Key.Right:Key.None;
                    Step(now,tap);
                    if(next==3 && timeout<0)timeout=i;
                    if(i==125)Hit(chart.Gates[0],"방향 실수",1,hp);
                    if(i==233)Hit(chart.Gates[1],"너무 일러요",2,hp);
                    if(timeout>=0 && i==timeout+5)Hit(chart.Gates[2],"놓침",3,hp);
                    yield return null;
                    Capture(Path.Combine("impact",i.ToString("D3")),true);
                }
                Require(timeout>360 && timeout<475 && next==4 && run.Miss==3 && run.Hp==hp-3 &&
                    run.Exact==1 && run.Good==0 && !DamageNotice && !ImpactVisible,"impact replay");
                report+=$"\n540 frames at 60 Hz: wrong 120, early 228, timeout {timeout}, exact 480";
                Home();
            }
            File.WriteAllText(Path.Combine(check,"impact.txt"),report);
        }
    }
}
