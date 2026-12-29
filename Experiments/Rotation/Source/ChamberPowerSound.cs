using System;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio
    {
        // One short sound for what happened, plus the actual instruments that
        // caused it. No synthesis, clip construction or note scheduling in Tick.
        const float RewardGain=.24f;
        static readonly PowerFX[] Sounds={
            PowerFX.Dash,PowerFX.Sun,PowerFX.Ward,PowerFX.Counter,PowerFX.Echo,
            PowerFX.Gold,PowerFX.Sight,PowerFX.Pulse,PowerFX.Heal,PowerFX.Flame
        };
        // Spread nearby instruments across D, F, G, A and C instead of
        // stacking their fundamentals, especially bells, strings and reeds.
        static readonly int[] AccentNotes={
            62,62,62,69,62,62, 67,65,62,65,65,69,
            60,65,62,57,67,60, 62,67,72,62,72,60
        };
        readonly AudioSource powerVoice;
        readonly AudioClip[] powerSounds=new AudioClip[GiftCount+Sounds.Length];
        readonly float[] powerMix=new float[GiftCount+Sounds.Length];

        public void Power(Expedition run)
        {
            if(!Live || run.FX==PowerFX.None)return;
            PowerLevels(run.FX,run.FiredGifts,run.ArtGift,powerMix);
            for(int i=0;i<powerMix.Length;i++)
                if(powerMix[i]>0)powerVoice.PlayOneShot(powerSounds[i],powerMix[i]);
        }

        // Leave the centre of the beat and both warning knocks dominant,
        // including during the delayed flame. Other instruments are unchanged.
        static float PowerGain(float time,float warning,float target)
        {
            float level=target<0?1:Mathf.InverseLerp(.055f,.18f,Mathf.Abs(time-target));
            if(warning>=0 && time>=warning-.075f)
                level=Mathf.Min(level,warning>time?(warning-time)/.075f:
                    Mathf.InverseLerp(.14f,.24f,time-warning));
            return RewardGain*Mathf.Lerp(.30f,1,level);
        }

        // The whole gesture shares one loudness budget. The flame tail cannot
        // overlap its own initial hit, so it has a separate, softer budget.
        static void PowerLevels(PowerFX fx,int fired,int lead,float[] mix)
        {
            Array.Clear(mix,0,mix.Length);
            if(fx==PowerFX.None)return;
            float colors=0;
            for(int i=0;i<GiftCount;i++)
            {
                if((fired&(1<<i))==0)continue;
                mix[i]=i==lead?1.5f:1;
                colors+=mix[i];
            }
            int hits=0;
            for(int i=0;i<Sounds.Length;i++)
            {
                if((fx&Sounds[i])==0)continue;
                if(Sounds[i]==PowerFX.Flame)mix[GiftCount+i]=.72f;
                else hits++;
            }
            if(colors>0)
                for(int i=0;i<GiftCount;i++)
                    mix[i]*=(hits==0?.85f:.45f)/colors;
            if(hits>0)
                for(int i=0;i<Sounds.Length;i++)
                    if((fx&Sounds[i])!=0 && Sounds[i]!=PowerFX.Flame)
                        mix[GiftCount+i]=(colors==0?.85f:.55f)/hits;
        }

        static void ComposePowers(Action<int,Phrase> emit)
        {
            void Send(int index,Phrase sound)
            {
                float peak=0;
                foreach(float value in sound.Samples)peak=Mathf.Max(peak,Mathf.Abs(value));
                if(peak<=0)throw new InvalidOperationException("Empty gift sound "+index);
                // Match the peaks of the quietest reed and the hardest drum
                // before weighting a combination, with 20% headroom.
                for(int i=0;i<sound.Samples.Length;i++)sound.Samples[i]*=.80f/peak;
                emit(index,sound);
            }
            for(int gift=0;gift<GiftCount;gift++)
            {
                var accent=new Phrase(.65f);
                accent.GiftNote(gift,0,AccentNotes[gift],1,.65f);
                Send(gift,accent);
            }
            for(int i=0;i<Sounds.Length;i++)
            {
                var fx=Sounds[i];
                var hit=new Phrase(fx==PowerFX.Flame?1.65f:.65f);
                switch(fx)
                {
                    case PowerFX.Dash:
                        hit.Rush(0,690,96,.86f);
                        hit.Strike(0,.35f,93);
                        break;
                    case PowerFX.Sun:
                        hit.Strike(0,.90f,62);
                        hit.Rush(0,138,925,.42f);
                        hit.Ring(.04f,62,.48f);
                        break;
                    case PowerFX.Ward:
                        hit.Ring(0,57,.87f);
                        hit.Breathe(0,69,.65f,.58f);
                        break;
                    case PowerFX.Counter:
                        hit.Drive(0,38,.8f);
                        hit.Strike(0,.58f,187);
                        break;
                    case PowerFX.Echo:
                        hit.Pluck(0,74,.87f,.90f);
                        hit.Pluck(.28f,74,.62f,.66f);
                        break;
                    case PowerFX.Gold:
                        hit.Ring(0,81,.67f);
                        hit.Ring(.125f,86,.63f);
                        hit.Ring(.25f,93,.55f);
                        break;
                    case PowerFX.Sight:
                        hit.Rush(0,260,1320,.65f);
                        hit.Breathe(0,81,.58f,.38f);
                        break;
                    case PowerFX.Pulse:
                        hit.Strike(0,.83f,220);
                        hit.Strike(.25f,.59f,147);
                        break;
                    case PowerFX.Heal:
                        hit.Breathe(0,62,.65f,.73f);
                        hit.Breathe(.18f,69,.47f,.68f);
                        break;
                    case PowerFX.Flame:
                        // A baked beat of silence keeps the strike sample-locked
                        // even when a frame stalls. StopAccents cancels it on pause.
                        hit.Rush(1,390,68,.7f);
                        hit.Strike(1,.88f,80);
                        hit.Drive(1,50,.39f);
                        break;
                }
                Send(GiftCount+i,hit);
            }
        }

        sealed partial class Phrase
        {
            // Swept air with a seeded, low-pass grain. Centred, so directional
            // warnings always remain the only sound arriving from either side.
            public void Rush(float beat,float from,float to,float gain)
            {
                int start=Index(beat),length=Samples.Length-start;
                var grain=new System.Random((int)from);
                float air=0;
                for(int i=0;i<length;i++)
                {
                    float t=i/(float)Rate,x=i/(float)length;
                    float phase=2*Mathf.PI*t*(from+.5f*(to-from)*x);
                    air+=.36f*((float)grain.NextDouble()*2-1-air);
                    float envelope=Mathf.Clamp01(210*t)*Mathf.Exp(-8*t)*Mathf.Clamp01((length-1-i)/(Rate*.04f));
                    Samples[start+i]+=gain*envelope*(.55f*Mathf.Sin(phase)+.92f*air);
                }
            }
        }
    }
}
