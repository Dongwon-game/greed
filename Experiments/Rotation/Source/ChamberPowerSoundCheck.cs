using System;
using System.Collections.Generic;
using System.IO;
using GreedLast;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio
    {
        // Check the playable renderer and mix without creating a voice, clip
        // or output device. This is not a listening or device-latency test.
        static void CheckPowerSound(string folder,Dictionary<string,float[]> backing)
        {
            void Expect(bool pass,string what)
            {
                if(!pass)throw new InvalidOperationException("Power sound "+what);
            }
            int beat=Mathf.RoundToInt(Phrase.Rate*Trial.Beat);
            int tail=GiftCount+Array.IndexOf(Sounds,PowerFX.Flame);
            var pcm=new float[GiftCount+Sounds.Length][];
            ComposePowers((slot,sound)=>pcm[slot]=sound.Samples);
            double correlation=0;
            for(int i=0;i<pcm.Length;i++)
            {
                int start=i==tail?beat:0;
                var a=pcm[i];
                Expect(a.Length-start==Mathf.RoundToInt(.65f*beat) && a[start]==0 && a[a.Length-1]==0,"edges "+i);
                for(int j=0;j<start;j++)Expect(a[j]==0,"premature flame");
                float attack=0;
                for(int j=start;j<a.Length;j++)
                {
                    Expect(Mathf.Abs(a[j])<.801f,"clipped or invalid");
                    if(j-start<Phrase.Rate/10)attack=Mathf.Max(attack,Mathf.Abs(a[j]));
                }
                Expect(attack>.12f,"late or silent "+i);
                for(int k=i<GiftCount?0:GiftCount;k<i;k++)
                {
                    var b=pcm[k];
                    int offset=k==tail?beat:0;
                    double aa=0,bb=0,ab=0;
                    for(int j=0;j<a.Length-start;j+=5)
                    {
                        float x=a[start+j],y=b[offset+j];
                        aa+=x*x;bb+=y*y;ab+=x*y;
                    }
                    double c=Math.Abs(ab)/Math.Sqrt(aa*bb);
                    Expect(c<.65,"similar accents "+i+"/"+k);
                    correlation=Math.Max(correlation,c);
                }
            }

            var levels=new float[pcm.Length];
            int trios=0;
            for(int a=0;a<GiftCount;a++)
            for(int b=a+1;b<GiftCount;b++)
            for(int c=b+1;c<GiftCount;c++)
            {
                PowerLevels(PowerFX.Echo,(1<<a)|(1<<b)|(1<<c),b,levels);
                for(int i=0;i<GiftCount;i++)
                    Expect((levels[i]>0)==(i==a || i==b || i==c),"gift leak");
                Expect(levels[b]>levels[a] && levels[a]==levels[c],"lead");
                trios++;
            }
            for(int bits=0;bits<1<<Sounds.Length;bits++)
            {
                PowerFX fx=PowerFX.None;
                for(int i=0;i<Sounds.Length;i++)if((bits&(1<<i))!=0)fx|=Sounds[i];
                PowerLevels(fx,1,0,levels);
                float total=0;
                for(int i=0;i<levels.Length;i++)
                {
                    if(i!=tail)total+=levels[i];
                    if(i>=GiftCount)Expect((levels[i]>0)==((fx&Sounds[i-GiftCount])!=0),"role leak");
                }
                Expect(total<=1.001f && levels[tail]<1 && (total>0)==(bits!=0),"gain");
            }

            // Stress the same two gifts with five replacements. Place a new
            // offbeat warning at the flame's delayed attack, in both beds.
            int[] swaps={23,0,17,22,13};
            PowerFX[] additions={PowerFX.Flame,PowerFX.Ward,PowerFX.Gold,PowerFX.Pulse,PowerFX.Heal};
            var offbeat=new Gate(new GreedLastPatternModel("power_test",GreedLastRunChannel.Right,
                GreedLastTimingType.Offbeat,"",.40f,.92f,.11f,.31f,1.36f,GreedLastAvoidanceType.Twist),
                Face.Floor,4.25f);
            var gain=new float[4+Parts.Length];
            var names=new[]{"Low strings","Frame drum","Escape",Parts[0],Parts[1],"","",""};
            var grid=backing[GridName];
            var pickup=backing[PickupName];
            float peak=0,minDelta=1;
            var waves=new float[swaps.Length][];
            for(int k=0;k<swaps.Length;k++)
            {
                int id=swaps[k];
                var gifts=new[]{14,5,id};
                int[] lanes={1,2,3,4,5,LaneStart+Part(14,0),LaneStart+Part(5,1),LaneStart+Part(id,2)};
                for(int j=5;j<lanes.Length;j++)names[j]=Parts[lanes[j]-4];
                var run=Expedition.Infinite(72,Array.ConvertAll(gifts,Expedition.GiftPath),gifts);
                run.Resolve(GreedLastJudgementResult.Success,1,false,offbeat);
                PowerFX expected=PowerFX.Dash|PowerFX.Sun|additions[k];
                Expect(run.UseArt(Expedition.Gesture(14)) && (run.FX&expected)==expected &&
                    run.FiredGifts==((1<<14)|(1<<5)|(1<<id)),"missing combo "+id);
                PowerLevels(run.FX,run.FiredGifts,run.ArtGift,levels);
                var wave=waves[k]=new float[pcm[tail].Length];
                for(int j=0;j<levels.Length;j++)
                    if(levels[j]>0)
                        for(int i=0;i<pcm[j].Length;i++)wave[i]+=pcm[j][i]*levels[j];
                for(int j=0;j<k;j++)
                {
                    float delta=0;
                    for(int i=0;i<wave.Length;i++)delta=Mathf.Max(delta,Mathf.Abs(wave[i]-waves[j][i]));
                    minDelta=Mathf.Min(minDelta,delta);
                }
                foreach(bool infinite in new[]{false,true})
                {
                    const float start=50.25f;
                    float warning=start+Trial.Beat,target=warning+Trial.Beat;
                    for(int i=0;i<wave.Length;i++)
                    {
                        int sample=Mathf.RoundToInt(start*Phrase.Rate)+i;
                        float time=sample/(float)Phrase.Rate;
                        if(i%48==0)ScoreLevels(time,run.Risk,gifts,infinite,false,!infinite,target,warning,gain);
                        float mix=grid[sample%grid.Length]*GridGain+wave[i]*PowerGain(time,warning,target);
                        if(i>=beat && i-beat<pickup.Length)mix+=pickup[i-beat]*PickupGain;
                        for(int j=0;j<names.Length;j++)
                        {
                            var stem=backing[names[j]];
                            mix+=stem[sample%stem.Length]*gain[lanes[j]];
                        }
                        peak=Mathf.Max(peak,Mathf.Abs(mix));
                    }
                }
            }
            Expect(PowerGain(1,1,1.5f)<.35f*RewardGain && PowerGain(1.5f,1,1.5f)<.35f*RewardGain,"warning duck");
            Expect(minDelta>.08f && peak<.80f,"combination mix");
            File.WriteAllText(Path.Combine(folder,"power-sound.txt"),
                $"PASS {GiftCount} accents, {Sounds.Length} actions, {trios} trios, max same-group correlation {correlation:F3}. "+
                $"Flame +{beat} samples at {Phrase.Rate} Hz, 14/5 + 23/0/17/22/13 minimum waveform delta {minDelta:F3}. "+
                $"Generated backing, 3 gifts, action, warning and grid peak {peak:F3}, escape and endless. No playback.");
        }
    }
}
