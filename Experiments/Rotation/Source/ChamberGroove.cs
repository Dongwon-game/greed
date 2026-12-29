using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio
    {
        const string GridName="Beat grid", PickupName="Between";
        const float GridGain=.176f, PickupGain=.254f;
        const float KnockGap=1f/6f;

        static void ComposeGroove(Action<string,Phrase> emit)
        {
            // The reference is a single four-beat drum loop. The brighter wood
            // contact helps small speakers reproduce its attack. No swing.
            var beats=new Phrase(4);
            for(int i=0;i<4;i++)
            {
                beats.Strike(i,i==0?.85f:.71f,132);
                beats.GiftNote(20,i,55,.16f,.2f);
            }
            emit(GridName,beats);

            // A double woodblock lives only on the *warning*, between the low
            // drum beats. Its tail is gone before the intervening downbeat.
            var wood=new Phrase(.4f);
            wood.GiftNote(20,0,79,.88f,.2f);
            wood.GiftNote(20,KnockGap,79,.78f,.2f);
            emit(PickupName,wood);
        }

        static void CheckGroove(string folder,Dictionary<string,float[]> audio)
        {
            // Use live PCM and gains for the generated backing, three simultaneous
            // gift phrases, the grid and the offbeat warning. File-backed stereo
            // effects and device latency are checked separately on a real player.
            const int rate=Phrase.Rate;
            int beat=Mathf.RoundToInt(rate*Trial.Beat);
            int gap=Mathf.RoundToInt(beat*KnockGap);
            var ticks=audio[GridName];
            var wood=audio[PickupName];
            void Check(bool pass,string why)
            {
                if(!pass)throw new InvalidOperationException("Groove "+why);
            }
            Check(ticks.Length==4*beat && wood.Length<beat/2,"grid length");
            for(int i=0;i<4;i++)
            {
                Phrase.CheckAttack(ticks,i);
                for(int j=beat/2;j<beat;j++)
                    Check(Mathf.Abs(ticks[i*beat+j])<.001f,"drum spills onto offbeat");
            }
            Phrase.CheckAttack(wood,0);
            Phrase.CheckAttack(wood,KnockGap);
            var gifts=new[]{14,17,23};
            var names=new[]{"Low strings","Frame drum","Escape",Parts[0],Parts[1],
                Parts[2+Part(14,0)],Parts[2+Part(17,1)],Parts[2+Part(23,2)]};
            int[] lane={1,2,3,4,5,LaneStart+Part(14,0),LaneStart+Part(17,1),LaneStart+Part(23,2)};
            var gain=new float[4+Parts.Length];
            float peak=0,minKnock=1,minPulse=1;
            foreach(bool infinite in new[]{false,true})
            for(int step=0;step<8;step++)
            {
                // Build each subdivision from the absolute chart time.
                int at=rate*50+step*beat/2;
                bool between=(step&1)!=0;
                var strikes=new float[2];
                float pulsePeak=0;
                for(int i=0;i<beat;i++)
                {
                    int sample=at+i;
                    if(i%48==0)ScoreLevels((float)sample/rate,6,gifts,infinite,false,!infinite,
                        (float)(at+beat)/rate,(float)at/rate,gain);
                    float pulseSample=ticks[sample%ticks.Length]*GridGain;
                    float mix=pulseSample;
                    for(int k=0;k<lane.Length;k++)
                    {
                        var pcm=audio[names[k]];
                        mix+=pcm[sample%pcm.Length]*gain[lane[k]];
                    }
                    float marked=mix+(between && i<wood.Length?wood[i]*PickupGain:0);
                    peak=Mathf.Max(peak,Mathf.Abs(marked));
                    if(i<2*gap)
                    {
                        int strike=i/gap;
                        strikes[strike]=Mathf.Max(strikes[strike],Mathf.Abs(marked-mix));
                    }
                    else Check(marked==mix || i<beat/2,"pickup over beat");
                    if(sample%beat<rate/25)pulsePeak=Mathf.Max(pulsePeak,Mathf.Abs(pulseSample));
                }
                minPulse=Mathf.Min(minPulse,pulsePeak);
                if(between)minKnock=Mathf.Min(minKnock,Mathf.Min(strikes[0],strikes[1]));
                else Check(strikes[0]+strikes[1]==0,"on-beat marker");
            }
            Check(minPulse>.065f && minKnock>.10f && peak<.80f,"marker or mix peak");
            File.WriteAllText(Path.Combine(folder,"groove.txt"),
                $"PASS {rate} Hz, grid {beat} samples, half {beat/2}, knocks 0/{gap}, "+
                $"min pulse {minPulse:F3}, min pickup {minKnock:F3}, peak {peak:F3}. "+
                "Generated layers only, 3 gifts, escape and endless. No playback.");
        }
    }
}
