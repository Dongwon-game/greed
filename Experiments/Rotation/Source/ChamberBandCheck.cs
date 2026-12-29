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
            // One digit per slot (0 = silent). A bit per phrase would wrap at
            // 32/64 bits and silently alias several of the 72 rendered phrases.
            int Active()
            {
                int key=0;
                for(int slot=0;slot<SlotCount;slot++)
                {
                    int digit=0;
                    for(int id=0;id<GiftCount;id++)
                    {
                        if(g[LaneStart+Part(id,slot)]<=0)continue;
                        Expect(digit==0,"two voices on one slot");
                        digit=id+1;
                    }
                    key=key*(GiftCount+1)+digit;
                }
                return key;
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
            // Compare actual waveforms, not just different clip names or gain values.
            void Different(string a,string b)
            {
                var x=audio[a];
                var y=audio[b];
                double xx=0,yy=0,xy=0;
                // Compare every pair at a fixed stride to bound player check time.
                for(int k=0;k<x.Length;k+=7)
                {
                    xx+=x[k]*x[k];
                    yy+=y[k]*y[k];
                    xy+=x[k]*y[k];
                }
                Expect(Math.Abs(xy)<.95*Math.Sqrt(xx*yy),"same sound "+a+" and "+b);
            }
            Expect(new HashSet<string>(VoiceTitles).Count==GiftCount,"gift names");
            for(int gift=0;gift<GiftCount;gift++)
            {
                for(int other=0;other<gift;other++)Different(GiftCue(gift),GiftCue(other));
                for(int slot=0;slot<SlotCount;slot++)
                {
                    string name=GiftCue(gift)+"-"+slot;
                    int index=2+Part(gift,slot);
                    Expect(Parts[index]==name,"missing gift phrase "+name);
                    for(int j=2;j<index;j++)Different(name,Parts[j]);
                }
            }
            int combinations=GiftCount*GiftCount*GiftCount,unique=0;
            var ensembles=new HashSet<int>();
            for(int code=0;code<combinations;code++)
            {
                var gifts=new[]{code/(GiftCount*GiftCount),(code/GiftCount)%GiftCount,code%GiftCount};
                if(gifts[0]!=gifts[1] && gifts[0]!=gifts[2] && gifts[1]!=gifts[2])unique++;
                var routes=Array.ConvertAll(gifts,Expedition.GiftPath);
                var saved=Expedition.Infinite(72,routes,gifts);
                int risk=0,expected=0,place=(GiftCount+1)*(GiftCount+1);
                for(int i=0;i<3;i++)
                {
                    float cross=i*Trial.Passage+Trial.Commit;
                    ScoreLevels(cross,risk,gifts,false,false,false,-1,-1,g);
                    Expect(Active()==expected,"early layer");
                    expected+=(gifts[i]+1)*place;
                    place/=GiftCount+1;
                    risk+=routes[i];
                    ScoreLevels(cross+.5f,risk,gifts,false,false,false,-1,-1,g);
                    Expect(Active()==expected && g[4]>0 && g[5]==0,"route "+code);
                }
                ScoreLevels(50,risk,gifts,false,false,true,-1,-1,g);
                Expect(Active()==expected && g[3]>0 && g[4]==0,"escape");
                Expect(saved.Risk==risk,"endless risk");
                ScoreLevels(0,saved.Risk,saved.Gifts,true,false,false,-1,-1,g);
                int actual=Active();
                Expect(actual==expected && g[4]==0 && g[5]>0,"endless");
                ensembles.Add(actual);
                float total=0;
                foreach(float x in g)total+=x;
                foreach(float warning in new[]{-.5f,0f})
                {
                    ScoreLevels(12,risk,gifts,true,false,false,warning==0?12+Trial.Beat:12,12+warning,g);
                    float duck=0;
                    foreach(float x in g)duck+=x;
                    Expect(duck<total*.66f,"duck");
                }
                for(int j=0;j<3;j++)
                {
                    int lead=gifts[j];
                    Expect(SoloGain(lead,lead,.3f)==1 && SoloGain(lead,-1,.3f)<.4f &&
                        SoloGain(lead,-1,3*Trial.Beat)==1,"solo release");
                }
                ScoreLevels(14,risk,gifts,false,true,false,-1,-1,g);
                Expect(Active()==0 && g[0]==.39f,"lesson");
            }
            Expect(ensembles.Count==combinations && unique==GiftCount*(GiftCount-1)*(GiftCount-2),"distinct ensembles");
            File.WriteAllText(Path.Combine(folder,"band.txt"),
                $"27 routes, {unique} no-repeat sets, {ensembles.Count} ordered sets including repeats, {GiftCount} gift instruments, {GiftCount*SlotCount} phrases, 3 entrances, escape, endless, lesson, warning and tap ducking");
            if(Screen.width!=1280 || !Array.Exists(Environment.GetCommandLineArgs(),x=>x=="-chamberRunFrames"))return;
            string stems=Directory.CreateDirectory(Path.Combine(folder,"stems")).FullName;
            foreach(var pair in audio)
            {
                var bytes=new byte[sizeof(float)*pair.Value.Length];
                Buffer.BlockCopy(pair.Value,0,bytes,0,bytes.Length);
                File.WriteAllBytes(Path.Combine(stems,pair.Key+".pcm"),bytes);
            }
            // Export the actual endless balances, including partial selections,
            // so a listening comparison needs no separate copy of the score rules.
            using(var log=new StreamWriter(Path.Combine(folder,"arrangements.tsv")))
            {
                log.WriteLine("mix\tPyramidRunLoop\tLow strings\tFrame drum\tEscape\t"+string.Join("\t",Parts)+"\t"+GridName);
                var build=new[]{-1,-1,-1};
                void Write(int slot,int risk,string key)
                {
                    ScoreLevels(0,risk,build,true,false,false,-1,-1,g);
                    log.Write(key);
                    foreach(float value in g)log.Write("\t"+value.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                    log.WriteLine("\t"+GridGain.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                    if(slot==SlotCount)return;
                    for(int id=0;id<GiftCount;id++)
                    {
                        build[slot]=id;
                        Write(slot+1,risk+Expedition.GiftPath(id),key+(slot==0?"":"-")+id);
                    }
                    build[slot]=-1;
                }
                Write(0,0,"g");
            }
        }

        internal static void WriteMix(StreamWriter log,float time,Expedition e,float center,float warning,float lastSolo)
        {
            var g=new float[4+Parts.Length];
            ScoreLevels(time,e.Risk,e.Gifts,false,false,e.RecoveredCore,center,warning,g);
            for(int i=0;i<SlotCount;i++)
                if(e.Gifts[i]>=0)g[LaneStart+Part(e.Gifts[i],i)]*=SoloGain(e.Gifts[i],e.LeadGift,time-lastSolo);
            foreach(var x in g)log.Write(" "+x.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            log.Write(" "+GridGain.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            log.WriteLine();
        }
    }
}
