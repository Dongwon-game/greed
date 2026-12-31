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
            var pcm=new float[LossSlot+1][];
            ComposePowers((slot,sound)=>pcm[slot]=sound.Samples);
            double correlation=0;
            for(int i=0;i<ReplySlot;i++)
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
            var answer=pcm[ReplySlot];
            Expect(answer.Length==beat && answer[beat-1]==0,"earned phrase timing");
            for(int j=0;j<beat/4;j++)Expect(answer[j]==0,"response over judgement");
            Phrase.CheckAttack(answer,.25f);
            Phrase.CheckAttack(answer,.75f);

            int banked=0,lost=0;
            int Cue(int bank,int loss)=>StakeSound(bank,loss,ref banked,ref lost);
            Expect(Cue(0,0)<0 && Cue(60,0)==BankSlot && Cue(60,0)<0 && Cue(60,24)==LossSlot &&
                Cue(60,24)<0 && Cue(120,24)==BankSlot,"repeat stake sound");
            float stakeDelta=0;
            for(int i=0;i<pcm[BankSlot].Length;i++)
            {
                float x=pcm[BankSlot][i],y=pcm[LossSlot][i];
                Expect(Mathf.Max(Mathf.Abs(x),Mathf.Abs(y))<.801f,"stake peak");
                stakeDelta=Mathf.Max(stakeDelta,Mathf.Abs(x-y));
            }
            Expect(stakeDelta>.4f,"indistinct cash out and loss");
            var levels=new float[ReplySlot+1];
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
                    if(i>=GiftCount && i<ReplySlot)Expect((levels[i]>0)==((fx&Sounds[i-GiftCount])!=0),"role leak");
                }
                Expect(total<=1.001f && levels[tail]<1 && levels[ReplySlot]==0 && (total>0)==(bits!=0),"gain");
            }

            // Stress the same two gifts with five replacements. Place a new
            // offbeat warning at the flame's delayed attack, in both beds.
            int[] swaps={23,0,17,22,13};
            PowerFX[] additions={PowerFX.Flame,PowerFX.Ward,PowerFX.Gold,PowerFX.Pulse,PowerFX.Heal};
            // Real judgement events. Never invoke a skill or feed a second key.
            Gate Side(GreedLastRunChannel lane,float at,bool follow=false)=>new Gate(
                new GreedLastPatternModel("power_test",lane,GreedLastTimingType.Offbeat,
                    "",.40f,.92f,.11f,.31f,1.36f,GreedLastAvoidanceType.Twist),Face.Floor,at,follow);
            var floor=new Gate(new GreedLastPatternModel("power_floor",GreedLastRunChannel.Left,
                GreedLastTimingType.Perfect,"",.45f,1.05f,.10f,.30f,1.48f,GreedLastAvoidanceType.Jump),Face.Floor,1.5f);
            var first=Side(GreedLastRunChannel.Left,4);
            var offbeat=Side(GreedLastRunChannel.Right,5.25f,true);
            float[] Wave(Expedition run)
            {
                PowerLevels(run.FX,run.FiredGifts,run.ArtGift,levels,EarnedReply(run));
                var wave=new float[pcm[tail].Length];
                for(int j=0;j<levels.Length;j++)
                    if(levels[j]>0)
                        for(int i=0;i<pcm[j].Length;i++)wave[i]+=pcm[j][i]*levels[j];
                return wave;
            }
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
                run.Resolve(GreedLastJudgementResult.Miss,1,false,floor);
                run.Resolve(GreedLastJudgementResult.Success,1,false,first);
                int serial=run.SkillSerial;
                run.Resolve(GreedLastJudgementResult.Success,1,false,offbeat);
                PowerFX expected=PowerFX.Dash|PowerFX.Sun|additions[k];
                Expect(run.SkillSerial>serial && !EarnedReply(run) && (run.FX&expected)==expected &&
                    run.FiredGifts==((1<<14)|(1<<5)|(1<<id)),"missing combo "+id);
                var wave=waves[k]=Wave(run);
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
            int[] trio={22,19,23};
            var rhythm=Expedition.Infinite(72,Array.ConvertAll(trio,Expedition.GiftPath),trio);
            rhythm.Resolve(GreedLastJudgementResult.Success,1,false,first);
            Expect(!EarnedReply(rhythm),"unearned response");
            int before=rhythm.SkillSerial;
            rhythm.Resolve(GreedLastJudgementResult.Success,1,false,offbeat);
            Expect(rhythm.SkillSerial>before && EarnedReply(rhythm),"missing offbeat response");
            var reply=Wave(rhythm);
            Expect(levels[ReplySlot]>.4f,"response missing from bus");
            int[] sampleIds={22,19,21};
            var showcase=Expedition.Infinite(4,Array.ConvertAll(sampleIds,Expedition.GiftPath),sampleIds);
            showcase.Resolve(GreedLastJudgementResult.Success,1,false,first);
            Expect(!EarnedReply(showcase),"workshop reply before offbeat");
            showcase.Resolve(GreedLastJudgementResult.Success,1,false,offbeat);
            Wave(showcase);
            Expect(EarnedReply(showcase) && levels[ReplySlot]>.4f && levels[tail]==0,"workshop echo");
            // More crowded than the real chart: two delayed flames, three
            // overlapping reward events and the offbeat warning together.
            var stack=new PowerStack();
            float maxBus=0,maxCueBleed=0,triplePeak=0;
            float Sample(float[] wave,int i)=>(uint)i<wave.Length?wave[i]:0;
            for(int i=0;i<reply.Length+beat;i++)
            {
                float at=50.25f+i/(float)Phrase.Rate;
                const float warn=50.75f,tap=51.25f;
                if(i==0 || i==beat/2 || i==beat)stack.Enter(at,PowerFX.Flame,true);
                float bus=(Sample(reply,i)+Sample(waves[0],i-beat/2)+Sample(reply,i-beat))*
                    stack.Gain(at)*PowerGain(at,warn,tap);
                maxBus=Mathf.Max(maxBus,Mathf.Abs(bus));
                if((at>=warn && at<=warn+.14f) || Mathf.Abs(at-tap)<.04f ||
                    Mathf.Abs(at-Trial.Beat*Mathf.Round(at/Trial.Beat))<.035f)
                    maxCueBleed=Mathf.Max(maxCueBleed,Mathf.Abs(bus));
                float mix=bus+grid[(beat/2+i)%grid.Length]*GridGain+Sample(pickup,i-beat)*PickupGain;
                triplePeak=Mathf.Max(triplePeak,Mathf.Abs(mix));
            }
            Expect(maxBus>.01f && maxBus<=.80f*RewardGain+.001f && maxCueBleed<.045f &&
                triplePeak<.60f && stack.Gain(53)==1,"stack or clock masking");
            Expect(PowerGain(1.25f,1.25f,1.75f)<.35f*RewardGain && PowerGain(1.75f,1.25f,1.75f)<.35f*RewardGain,"warning duck");
            Expect(minDelta>.08f && peak<.80f,"combination mix");
            File.WriteAllText(Path.Combine(folder,"power-sound.txt"),
                $"PASS {GiftCount} accents, {Sounds.Length} actions, {trios} trios, max same-group correlation {correlation:F3}. "+
                $"Flame +{beat} samples at {Phrase.Rate} Hz, 14/5 + 23/0/17/22/13 minimum waveform delta {minDelta:F3}. "+
                $"Generated backing, 3 gifts, action, warning and grid peak {peak:F3}, escape and endless. "+
                $"22/19/23 and 22/19/21 offbeat response +{beat/4}/{3*beat/4} samples. Three procs peak {maxBus:F3}, "+
                $"max reward at protected cues {maxCueBleed:F3}, with grid and pickup {triplePeak:F3}. "+
                $"Bank/loss delta {stakeDelta:F3}, no duplicate settlement sound. No playback.");
        }
    }
}
