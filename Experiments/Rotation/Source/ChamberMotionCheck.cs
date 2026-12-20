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
            float lo=10,hi=-10,slip=0;
            Vector3 first=Vector3.zero;
            for(int i=0;i<=120;i++)
            {
                float distance=i*GreedLastCorridorRunner.Cycle/120;
                actor.RunPose(Vector3.forward*distance,distance,Move.None,1,0,false);
                lo=Mathf.Min(lo,actor.Pelvis.y);
                hi=Mathf.Max(hi,actor.Pelvis.y);
                Vector3 sole=actor.Support+Vector3.forward*distance;
                if(i==0)first=sole;
                // The heel pivot stays fixed until weight rolls to the ball of the foot.
                if(i<=8)slip=Mathf.Max(slip,Vector3.Distance(sole,first));
            }
            Require(hi-lo>.055f && hi-lo<.09f && slip<.016f,"stride and support "+slip);
            File.WriteAllText(Path.Combine(check,"stride.txt"),$"cycle {GreedLastCorridorRunner.Cycle} m, pelvis {hi-lo} m, heel drift {slip} m");
            Home();
            if(Screen.width!=1280)yield break;
            foreach(bool previous in new[]{true,false})
            {
                hall.ComparePrevious=previous;
                Begin(false,0,true,72);
                string folder=previous?"before":"after";
                Directory.CreateDirectory(Path.Combine(check,folder));
                for(int i=0;i<270;i++)
                {
                    float now=i/30f;
                    Key press=next<chart.Gates.Length && now>=chart.Gates[next].Center ? chart.Gates[next].Answer : Key.None;
                    Tick(now,press);
                    DrawWorld();
                    yield return null;
                    Capture(Path.Combine(folder,i.ToString("D3")),true);
                }
                Require(run.Miss==0 && next==4,"motion run");
                Home();
            }
        }
    }
}
