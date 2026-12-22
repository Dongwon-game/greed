using System;
using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio
    {
        // Indices 0..3 are the original song, bass, pulse and escape parts.
        // Each crossing has its own set of parts. The saved gift ID selects
        // the part and whether an ornament joins it.
        static readonly string[] Parts={
            "Gates","Night",
            "Lotus reed","Lotus echo","Lotus harmony",
            "Sun harp","Sun answer","Sun cascade",
            "Forge riff","Forge drum","Forge octave","Chimes","Doubles","Turn"
        };
        const int LaneStart=6;
        static readonly int[] ScoreMap={0,3,6,7,1,4,5,8,2};
        static readonly string[] VoiceTitles={"피리","피리 응답","저음 화음","하프","높은 하프","하프 연주","낮은 현","가죽북","높은 현"};
        static readonly string[] Extras={"은종","겹북","꾸밈음"};
        internal static string OfferSound(int slot,int gift) =>
            VoiceTitles[ScoreMap[slot*3+gift/2]]+((gift&1)==1?" + "+Extras[slot]:"");
        readonly float[] levels=new float[4+Parts.Length];
        Expedition arrangement;
        bool night,training;
        float warnedAt=-1;

        void Mix(int risk)
        {
            ScoreLevels(clock,risk,arrangement.Gifts,night,training,escaping,target,warnedAt,levels);
            for(int i=0;i<loops.Length;i++)loops[i].volume=levels[i];
        }

        // Do not infer a build from its scalar risk. Lotus + Sun + Forge and
        // Sun x3 both give 3, but have different voices. Only committed paths count.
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
            for(int i=0;i<3;i++)
            {
                int gift=gifts[i];
                if((uint)gift>=6)continue;
                int part=ScoreMap[i*3+gift/2];
                float start=i*Trial.Passage+Trial.Commit;
                float fade=infinite?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,start+Trial.Beat,time));
                float voice=part<3?.153f:part<6?.176f:.149f;
                gain[LaneStart+part]=fade*voice;
                if((gift&1)==1)gain[LaneStart+9+i]=fade*.103f;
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

            var layers=new Phrase[12];
            for(int i=0;i<layers.Length;i++)layers[i]=new Phrase(16);
            for(int bar=0;bar<4;bar++)
            {
                int root=roots[bar],at=bar*4;
                int third=bar==2?4:3;
                int reed=bar==0?65:bar==1?69:bar==2?67:62;
                layers[0].Breathe(at,reed,2.2f,.71f);
                layers[1].Breathe(at+2.35f,root+12,1.52f,.65f);
                layers[2].Breathe(at+.48f,root+7,1.41f,.55f);
                layers[2].Pluck(at+3,root,.50f);
                layers[3].Pluck(at,root+12,.67f,.94f);
                layers[3].Pluck(at+.75f,root+19,.61f,.82f);
                layers[3].Pluck(at+2.5f,root+12+third,.69f,1);
                layers[4].Pluck(at+1.5f,root+24,.63f,.85f);
                layers[4].Pluck(at+3.25f,root+19,.61f,.82f);
                for(int j=0;j<3;j++)layers[5].Pluck(at+1.75f+.25f*j,root+24-(j==0?0:j==1?5:9),.47f,.8f);
                layers[5].Pluck(at+3.75f,root+12,.39f);
                layers[6].Drive(at,root-12,.70f);
                layers[6].Drive(at+.5f,root-12,.46f);
                layers[6].Drive(at+2,root-5,.65f);
                layers[6].Drive(at+3.5f,root-12,.52f);
                layers[7].Strike(at+.75f,.75f);
                layers[7].Strike(at+1.5f,.56f);
                layers[7].Strike(at+2.75f,.83f);
                layers[7].Strike(at+3,.59f);
                layers[8].Drive(at+1,root+7,.53f);
                layers[8].Drive(at+1.5f,root+third,.48f);
                layers[8].Drive(at+2.5f,root,.62f);
                layers[9].Ring(at+.5f,root+24,.55f);
                layers[9].Ring(at+2.75f,root+19,.53f);
                layers[10].Strike(at+1.25f,.65f);
                layers[10].Strike(at+1.5f,.52f);
                layers[10].Strike(at+3.5f,.72f);
                layers[11].Pluck(at+.25f,root+19,.59f,.86f);
                layers[11].Pluck(at+.5f,root+15,.58f,.87f);
                layers[11].Pluck(at+.75f,root+12,.63f);
            }
            for(int i=0;i<layers.Length;i++)emit(Parts[i+2],layers[i]);
        }

        sealed partial class Phrase
        {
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
