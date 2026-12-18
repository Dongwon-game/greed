using System;
using System.Collections.Generic;
using GreedLast;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Timing = GreedLast.GreedLastTimingType;

namespace GreedChamber
{
    // The chart is a pure function of the run seed, the decisions already made and the
    // absolute musical section. Scores, misses, gear quality and retry history never enter it.
    internal sealed class Course
    {
        internal readonly Face[] Faces;
        internal readonly Gate[] Gates;
        internal readonly int[] Difficulty;
        internal readonly int First;
        internal readonly bool Infinite;
        internal readonly int[] Pressure;
        internal float Origin => First * Trial.Passage;

        public Course(GreedLastPatternModel[] sources, int seed, Expedition build, bool infinite,
            bool subtle, int first=0, bool lesson=false)
        {
            First=first;
            Infinite=infinite;
            int count = lesson ? 2 : infinite ? 6 : 5;
            Faces=new Face[count];
            Pressure=new int[count];
            var gates=new List<Gate>(48);
            var weights=new List<int>(48);
            for(int local=0;local<count;local++)
            {
                int index=first+local;
                int risk=0;
                for(int k=0;k<(infinite?3:Math.Min(index,3));k++)
                    risk+=Math.Max(0,build.Paths[k]);
                int pressure=lesson?0:infinite ? Math.Min(90,index*2+risk*2) : index+risk*2;
                Pressure[local]=pressure;
                var rand=new System.Random(Mix(seed,index));
                // One optional seam after the core. In endless, a calm change at most
                // once per 48s. No turns on a fork, no ceiling, no roll or control remap.
                Face face=Face.Floor;
                if(lesson) face=(subtle&&index==1)?Face.Left:Face.Floor;
                else if(risk>=2 && index>=4)
                {
                    int segment=infinite ? index/4 : 1;
                    if((segment&1)!=0)
                        face=(Mix(seed,segment)&1)==0 ? Face.Left:Face.Right;
                }
                Faces[local]=subtle?face:Face.Floor;
                int n=lesson ? 4 : infinite ? Math.Min(8,5+pressure/10)
                    : index<3 ? (index==0?3:4) : 5+(risk>=2?1:0)+(risk>=5?1:0);
                // Anchor the first two presses of the lesson to the same devices before
                // and after the wall transition. Normal sections remain independently playable.
                int repeated=0;
                Key previous=Key.None;
                float prior=-3;
                int dense=0;
                for(int i=0;i<n;i++)
                {
                    int device=lesson ? i : rand.Next(4);
                    float beat;
                    if(lesson) beat=Trial.Centers[i];
                    else
                    {
                        float begin=(!infinite && index<3) ? 1.75f : 1.5f;
                        float end=(!infinite && index<3) ? 7.25f : 10.5f;
                        if(n==8){begin=1f;end=11.5f;}
                        float target=Mathf.Lerp(begin,end,i/(n-1f));
                        bool syncopate=rand.Next(100)<Math.Min(80,12+pressure*3);
                        float step=syncopate?.25f:.5f;
                        beat=n==8 ? 1f+1.5f*i :
                            Mathf.Clamp(Mathf.Round(target/step)*step,prior+1.5f,end-(n-1-i)*1.5f);
                        // The densest chart still has swing. Delay one note per pair by
                        // an eighth of a second, keeping both judgement windows separate.
                        if(n==8 && i%2==1 && i<7 && rand.Next(100)<Math.Min(85,pressure-10))
                            beat+=.125f;
                    }
                    float center=local*Trial.Passage+beat;
                    Gate gate=new Gate(sources[device],face,center);
                    if(!lesson)
                    {
                        // Avoid a third identical answer, or a matching pair straddling
                        // a streaming boundary. The last note is always a lateral dodge.
                        for(int attempt=0;attempt<4;attempt++)
                        {
                            if(!(gate.Answer==previous && (repeated>=2 || i==n-1)) &&
                               !(i==n-1 && gate.Answer==Key.Center)) break;
                            device=(device+1)%4;
                            gate=new Gate(sources[device],face,center);
                        }
                        // Preserve the practice windows. Rhythm comes from the real note time.
                        var p=sources[device];
                        Timing timing=beat*2!=Mathf.Round(beat*2)?Timing.Offbeat:
                            gate.Pattern.TimingType==Timing.Clutch?Timing.Clutch:Timing.Perfect;
                        gate=new Gate(new GreedLastPatternModel(p.PatternId,p.AuthoredChannel,timing,p.Prompt,
                            p.TelegraphSeconds,p.CoreSeconds,p.SuccessWindowSeconds,p.GoodWindowSeconds,
                            p.HitSeconds,p.AvoidanceType),face,center);
                    }
                    bool off=beat*2!=Mathf.Round(beat*2);
                    dense=beat-prior<=1.5f ? dense+1 : 0;
                    int difficulty=1+(off?1:0)+(gate.Pattern.TimingType==Timing.Clutch?1:0)
                        +(dense>0?1:0)+(face!=Face.Floor?1:0);
                    weights.Add(Math.Min(5,difficulty));
                    gates.Add(subtle?gate:new Gate(gate.Pattern,Face.Floor,center));
                    repeated=gate.Answer==previous?repeated+1:1;
                    previous=gate.Answer;
                    prior=beat;
                }
            }
            Gates=gates.ToArray();
            Difficulty=weights.ToArray();
        }

        static int Mix(int seed,int section)
        {
            unchecked
            {
                uint x=(uint)seed+0x9e3779b9u*(uint)(section+1);
                x=(x^(x>>16))*0x7feb352du;
                x=(x^(x>>15))*0x846ca68bu;
                return (int)((x^(x>>16))&0x7fffffffu);
            }
        }
    }
}
