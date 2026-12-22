using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio
    {
        // Called only by the silent isolated player. Check the same gain function
        // and samples that live voices use, without opening an output device.
        static void CheckBand(string folder,Dictionary<string,float[]> audio)
        {
            var g=new float[4+Parts.Length];
            int Active()
            {
                int mask=0;
                for(int i=0;i<g.Length-LaneStart;i++)if(g[LaneStart+i]>0)mask|=1<<i;
                return mask;
            }
            void Expect(bool pass,string what)
            {
                if(!pass)throw new InvalidOperationException("Band "+what);
            }
            for(int i=0;i<Parts.Length;i++)
            {
                int duration=i==0?48:i==1?16:8;
                Expect(audio[Parts[i]].Length==duration*Phrase.Rate,Parts[i]);
            }
            var masks=new HashSet<int>();
            for(int code=0;code<216;code++)
            {
                var gifts=new[]{code/36,(code/6)%6,code%6};
                var routes=Array.ConvertAll(gifts,x=>x/2);
                var saved=Expedition.Infinite(72,routes,gifts);
                int risk=routes[0]+routes[1]+routes[2],mask=0;
                for(int i=0;i<3;i++)
                {
                    float cross=i*Trial.Passage+Trial.Commit;
                    ScoreLevels(cross,risk,gifts,false,false,false,-1,-1,g);
                    Expect(Active()==mask,"early layer");
                    int bit=1<<ScoreMap[3*i+routes[i]];
                    if((gifts[i]&1)==1)mask|=1<<(9+i);
                    mask|=bit;
                    ScoreLevels(cross+.5f,risk,gifts,false,false,false,-1,-1,g);
                    Expect(Active()==mask && g[4]>0 && g[5]==0,"route "+code);
                }
                ScoreLevels(50,risk,gifts,false,false,true,-1,-1,g);
                Expect(Active()==mask && g[3]>0 && g[4]==0,"escape");
                ScoreLevels(0,risk,saved.Gifts,true,false,false,-1,-1,g);
                Expect(Active()==mask && g[4]==0 && g[5]>0,"endless");
                masks.Add(mask);
                float total=0;
                foreach(float x in g)total+=x;
                foreach(float warning in new[]{-.5f,0f})
                {
                    ScoreLevels(12,risk,gifts,true,false,false,warning==0?12.85f:12,12+warning,g);
                    float duck=0;
                    foreach(float x in g)duck+=x;
                    Expect(duck<total*.66f,"duck");
                }
                ScoreLevels(14,risk,gifts,false,true,false,-1,-1,g);
                Expect(Active()==0 && g[0]==.39f,"lesson");
            }
            Expect(masks.Count==216,"distinct ensembles");
            File.WriteAllText(Path.Combine(folder,"band.txt"),
                "27 routes, 216 distinct ordered gift sets, 3 entrances, escape, endless, lesson, warning and tap ducking");
            if(Screen.width!=1280 || !Array.Exists(Environment.GetCommandLineArgs(),x=>x=="-chamberRunFrames"))return;
            string stems=Directory.CreateDirectory(Path.Combine(folder,"stems")).FullName;
            foreach(var pair in audio)
            {
                var bytes=new byte[sizeof(float)*pair.Value.Length];
                Buffer.BlockCopy(pair.Value,0,bytes,0,bytes.Length);
                File.WriteAllBytes(Path.Combine(stems,pair.Key+".pcm"),bytes);
            }
        }

        internal static void WriteMix(StreamWriter log,float time,Expedition e,float center,float warning)
        {
            var g=new float[4+Parts.Length];
            ScoreLevels(time,e.Risk,e.Gifts,false,false,e.RecoveredCore,center,warning,g);
            foreach(var x in g)log.Write(" "+x.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            log.WriteLine();
        }
    }
}
