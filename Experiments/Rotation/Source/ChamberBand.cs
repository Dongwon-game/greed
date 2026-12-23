using System;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio
    {
        // The gift IDs are the persisted Expedition IDs. Each has one timbre.
        // Slots only select complementary phrases, never a different instrument.
        const int SlotCount=3, GiftCount=6, LaneStart=6;
        static readonly string[] VoiceTitles={"피리","가죽북","하프","청동 종","낮은 현","뿔나팔"};
        static readonly float[] VoiceGain={.153f,.228f,.176f,.172f,.149f,.159f};
        static readonly string[] Parts=MakeParts();
        static int Part(int gift,int slot)=>gift*SlotCount+slot;
        internal static string OfferSound(int gift)=>VoiceTitles[gift];
        internal static string GiftCue(int gift)=>"Gift"+gift;
        static string[] MakeParts()
        {
            var parts=new string[2+GiftCount*SlotCount];
            parts[0]="Gates";
            parts[1]="Night";
            for(int gift=0;gift<GiftCount;gift++)
                for(int slot=0;slot<SlotCount;slot++)
                    parts[2+Part(gift,slot)]=GiftCue(gift)+"-"+slot;
            return parts;
        }
        readonly float[] levels=new float[4+Parts.Length];
        Expedition arrangement;
        bool night,training;
        float warnedAt=-1;

        void Mix(int risk)
        {
            ScoreLevels(clock,risk,arrangement.Gifts,night,training,escaping,target,warnedAt,levels);
            for(int i=0;i<loops.Length;i++)loops[i].volume=levels[i];
        }

        // Risk drives the accompaniment only. Uncommitted slots stay silent.
        static void ScoreLevels(float time,int risk,int[] gifts,bool infinite,bool lesson,
            bool escape,float tap,float warn,float[] gain)
        {
            Array.Clear(gain,0,gain.Length);
            float dip=Mathf.Lerp(.38f,1,Mathf.InverseLerp(.045f,.20f,Mathf.Abs(tap-time)));
            if(warn>=0 && time>=warn)
                dip=Mathf.Min(dip,Mathf.Lerp(.45f,1,Mathf.InverseLerp(.10f,.25f,time-warn)));
            float section=lesson?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(Trial.Commit,Trial.Passage,time));
            float chase=escape?Mathf.InverseLerp(47.55f,48f,time):0;
            float backing=Mathf.Lerp(.3f,1,dip);
            gain[0]=(infinite?.045f:Mathf.Lerp(.39f,.095f,section)+.065f*chase)*backing;
            if(lesson)return;
            float pressure=Mathf.Clamp01(risk/6f);
            gain[1]=risk>0?(.032f+.025f*pressure)*dip:0;
            gain[2]=risk>=2?(.029f+.038f*pressure)*dip:0;
            gain[3]=chase*(.12f+.046f*Mathf.InverseLerp(48,60,time))*dip;
            gain[4]=infinite?0:.235f*section*(1-chase)*backing;
            gain[5]=infinite?.265f*backing:0;
            float weight=0;
            for(int i=0;i<SlotCount;i++)
            {
                int gift=gifts[i];
                if((uint)gift>=GiftCount)continue;
                float start=i*Trial.Passage+Trial.Commit;
                float fade=infinite?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,start+Trial.Beat,time));
                gain[LaneStart+Part(gift,i)]=fade*VoiceGain[gift];
                weight+=fade;
            }
            float blend=dip/(1+.145f*Mathf.Max(0,weight-1));
            for(int j=LaneStart;j<gain.Length;j++)gain[j]*=blend;
        }

        static void ComposeBand(Action<string,Phrase> emit,int[] roots)
        {
            // 12 s = six bars. Keep the harmony on absolute bar numbers:
            // resetting it at a crossing would put the C chord two bars out.
            var gates=new Phrase(96);
            for(int bar=6;bar<24;bar++)
            {
                int root=roots[bar%4],at=bar*4;
                gates.Strike(at,.66f);
                gates.Pluck(at,root-12,.76f);
                if(bar<12) // Water court. Leave the second beat open.
                {
                    gates.Pluck(at+1.5f,root+7,.57f,.3f);
                    gates.Strike(at+2,.38f);
                    gates.Pluck(at+2.75f,root+12,.43f,.5f);
                    if(bar%2==1)gates.Pluck(at+3.5f,root+7,.51f);
                }
                else if(bar<18) // Sun vault. Answer the bass in threes.
                {
                    gates.Pluck(at+.75f,root+12,.46f,.5f);
                    gates.Strike(at+1.5f,.51f);
                    gates.Pluck(at+1.5f,root+7,.65f);
                    gates.Pluck(at+2.5f,root+3,.47f);
                    gates.Strike(at+3,.4f);
                    gates.Pluck(at+3,root+7,.49f);
                }
                else // The ascent. Low march under the build.
                {
                    gates.Pluck(at+.5f,root,.42f);
                    gates.Strike(at+1,.34f);
                    gates.Pluck(at+1.5f,root+7,.48f);
                    gates.Strike(at+2,.57f);
                    gates.Pluck(at+2,root,.63f);
                    gates.Pluck(at+2.5f,root+12,.41f);
                    gates.Strike(at+3.25f,.43f);
                    gates.Pluck(at+3.5f,root+7,.44f);
                }
            }
            emit(Parts[0],gates);

            // An independent nocturne for endless. A future season can replace
            // this bed without changing a saved expedition or its instruments.
            var nightBed=new Phrase(32);
            int[] melody={69,65,67,64,62,65,64,62};
            for(int bar=0;bar<8;bar++)
            {
                int root=roots[bar%4],at=bar*4;
                nightBed.Strike(at,.69f);
                nightBed.Pluck(at,root-12,.78f);
                nightBed.Pluck(at+.5f,melody[bar],.48f,.53f);
                nightBed.Strike(at+1.75f,.32f);
                nightBed.Pluck(at+2,root,.62f);
                nightBed.Strike(at+2.5f,.49f);
                nightBed.Pluck(at+(bar%2==0?3f:2.75f),root+7,.49f);
                if(bar%2==1)nightBed.Pluck(at+3.5f,root+12,.33f);
            }
            emit(Parts[1],nightBed);

            for(int gift=0;gift<GiftCount;gift++)
            {
                // The one-beat confirmation already uses the instrument the
                // player will hear in the next room, including upgraded offers.
                var cue=new Phrase(1);
                cue.GiftNote(gift,0,62,.85f,.48f);
                cue.GiftNote(gift,.5f,69,.78f,.50f);
                emit(GiftCue(gift),cue);

                var lead=new Phrase(16);
                var reply=new Phrase(16);
                var harmony=new Phrase(16);
                for(int bar=0;bar<4;bar++)
                {
                    int root=roots[bar]+12,at=bar*4;
                    int third=bar==2?4:3;
                    int firstNote=bar==0?root+third:bar==3?root:root+7;
                    lead.GiftNote(gift,at,firstNote,.78f,1.35f);
                    lead.GiftNote(gift,at+2,root,.68f,1.1f);
                    if(gift==1 || gift==2 || gift==4)
                        lead.GiftNote(gift,at+.75f,root+7,.58f,.6f);
                    reply.GiftNote(gift,at+1.5f,root+7,.71f,.65f);
                    reply.GiftNote(gift,at+3.25f,root+third,.72f,.7f);
                    if(gift==1 || gift==4)
                        reply.GiftNote(gift,at+2.75f,root,.56f,.4f);
                    harmony.GiftNote(gift,at+.5f,root-5,.68f,.85f);
                    harmony.GiftNote(gift,at+2.5f,root+third,.66f,.65f);
                    if((bar&1)==1)
                        harmony.GiftNote(gift,at+3.75f,root,.52f,.25f);
                }
                int first=2+Part(gift,0);
                emit(Parts[first],lead);
                emit(Parts[first+1],reply);
                emit(Parts[first+2],harmony);
            }
        }

        sealed partial class Phrase
        {
            public void GiftNote(int gift,float at,int midi,float gain,float beats)
            {
                switch(gift)
                {
                    case 0:Breathe(at,midi,beats,gain);break;
                    case 1:Strike(at,gain);break;
                    case 2:Pluck(at,midi+12,gain,.92f);break;
                    case 3:Ring(at,midi+12,gain);break;
                    case 4:Drive(at,midi-24,gain);break;
                    case 5:Horn(at,midi-12,beats,gain);break;
                    default:throw new ArgumentOutOfRangeException(nameof(gift));
                }
            }

            // A low brass call. Round the attack so it stays distinct from metal warnings.
            void Horn(float beat,int note,float length,float gain)
            {
                int start=Index(beat),end=Mathf.Min(Samples.Length,start+Index(length));
                float hz=440*Mathf.Pow(2,(note-69)/12f);
                for(int i=start;i<end;i++)
                {
                    float t=(i-start)/(float)Rate;
                    float breath=Mathf.Clamp01(t*27)*Mathf.Clamp01((end-i-1)/(Rate*.075f));
                    float p=2*Mathf.PI*hz*t+.6f*Mathf.Exp(-31*t);
                    float brass=.48f*Mathf.Sin(p)+.32f*Mathf.Sin(2*p)+.16f*Mathf.Sin(3*p);
                    Samples[i]+=gain*breath*brass*Mathf.Exp(-1.8f*t);
                }
            }

            // Slow attack, a breath of pitch drift and a quiet upper register.
            public void Breathe(float beat,int note,float length,float gain)
            {
                int start=Index(beat),end=Mathf.Min(Samples.Length,start+Index(length));
                float hz=440*Mathf.Pow(2,(note-69)/12f);
                for(int i=start;i<end;i++)
                {
                    float t=(i-start)/(float)Rate;
                    float swell=Mathf.Clamp01(t*14)*Mathf.Clamp01((end-i-1)/(Rate*.20f));
                    float phase=2*Mathf.PI*hz*t+.14f*Mathf.Sin(31*t)+.70f*Mathf.Exp(-28*t);
                    float tone=.61f*Mathf.Sin(phase)+.16f*Mathf.Sin(2*phase)+.08f*Mathf.Sin(3*phase+.36f);
                    Samples[i]+=gain*swell*(.9f+.09f*Mathf.Sin(26*t))*tone;
                }
            }

            // A short driven fifth. The low attack is distinct from the metal warning.
            public void Drive(float beat,int note,float gain)
            {
                int start=Index(beat),end=Mathf.Min(Samples.Length,start+Index(.82f));
                float hz=440*Mathf.Pow(2,(note-69)/12f);
                for(int i=start;i<end;i++)
                {
                    float t=(i-start)/(float)Rate;
                    float edge=Mathf.Clamp01(t*380)*Mathf.Clamp01((end-i-1)/(Rate*.04f));
                    float p=2*Mathf.PI*hz*t+.31f*(1-Mathf.Exp(-49*t));
                    float x=Mathf.Sin(p)+.62f*Mathf.Sin(1.501f*p)+.37f*Mathf.Sin(2*p);
                    Samples[i]+=gain*edge*Mathf.Exp(-7*t)*x/(.67f+Mathf.Abs(x));
                }
            }
        }
    }
}
