using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Move=GreedLast.GreedLastAvoidanceType;

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        internal float Aperture(int i)
        {
            int j=pressing.IndexOf(i);
            if(j<0 || !jaws[2*j].gameObject.activeSelf || !jaws[2*j+1].gameObject.activeSelf)return 0;
            return jaws[2*j+1].localPosition.x-jaws[2*j].localPosition.x;
        }

        internal bool CheckMachine(int i,Hall h)
        {
            Gate g=chart[i];
            if(HallAt(g)!=h || !Aligned(i,g) || !AtFullReach(i))return false;
            var current=hazards[i].GetComponent<MeshFilter>().sharedMesh;
            if(current!=traps[(int)h,(int)g.Side] || current.bounds.max.y>1.0001f)return false;
            if(h==Hall.Sun)
            {
                var sun=wheels[wheelIndex[i]];
                float tip=Vector3.Dot(sun.localPosition-hazards[i].localPosition,hazards[i].up)+sun.localScale.y;
                return sun.gameObject.activeSelf && Mathf.Abs(tip-Reach(g.Side))<.001f;
            }
            return Mathf.Abs(current.bounds.max.y-1)<.0001f;
        }
    }

    internal sealed partial class Chamber
    {
        IEnumerable<object> HallReview()
        {
            var report=new System.Text.StringBuilder();
            for(int path=0;path<3;path++)
            {
                Hall h=Course.RouteHall(path);
                int seen=0,count=0;
                float narrow=9;
                for(int id=0;id<32 && seen!=15;id++)
                {
                    var build=new Expedition(id);
                    for(int j=0;j<3;j++)build.Choose(j,path);
                    var course=new Course(judge.Sources,id,build,false,true);
                    hall.Reset(course);
                    for(int i=0;i<course.Gates.Length;i++)
                    {
                        Gate g=course.Gates[i];
                        if(course.Halls[(int)(g.Center/Trial.Passage)]!=h)continue;
                        bool press=h==Hall.Forge && !g.SecondStrike;
                        if(press)
                        {
                            hall.Draw(g.Center-1.7f,false,Move.None,1,0,false,0);
                            Require(hall.Aperture(i)>7,"press should start open");
                        }
                        hall.Draw(g.Center+Gallery.ContactDelay,false,Move.None,1,0,false,0);
                        Require(hall.CheckMachine(i,h),"aperture or contact "+h+" "+g.Side);
                        if(press)
                        {
                            float width=hall.Aperture(i);
                            Require(width>=3.73f && width<4.54f,"press enters dodge lane");
                            narrow=Mathf.Min(narrow,width);
                        }
                        count++;
                        seen|=1<<(int)g.Side;
                    }
                }
                Require(seen==15,"missing device "+h+" mask "+seen);
                report.AppendLine($"{h} {count} contacts across four faces"+(h==Hall.Forge?$", narrowest gate {narrow:F2}m":""));
                Begin(false,1,false,72);
                Auto(12.01f,path);
                int first=next;
                if(h==Hall.Sun)
                    while(first<chart.Gates.Length-1 && !Expedition.Offbeat(chart.Gates[first]))first++;
                Auto(chart.Gates[first].Center-.32f,path);
                yield return null;
                Capture("machine-"+h);
                Home();
            }
            File.WriteAllText(Path.Combine(check,"machines.txt"),report.ToString());
        }
    }
}
