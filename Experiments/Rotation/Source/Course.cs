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

        // The sign over each lane and the generator must make the same promise.
        // Two short rooms have 8s before the next crossing, the vault has the full 12s.
        public static int NextRoom(int fork, int path) => (fork == 2 ? 5 : 3) + path;
        public static int EscapeRoom(int risk) => risk >= 5 ? 7 : risk >= 2 ? 6 : 5;

        static float FirstRooms(int count, int i, int variant)
        {
            // Keep the opening on the beat. Teach the two sides and the centre once.
            if (count == 3) return 2f + 2.5f * i;
            if (count == 4)
            {
                if (i == 0) return 1.5f;
                if (i == 1) return variant == 0 ? 3.25f : 3.5f;
                if (i == 2) return variant == 1 ? 5.25f : 5f;
                return 7f;
            }
            // Five calls need a different phrase instead of clamping the fourth and fifth
            // beats together. The tightest spacing is 1.5s, the last deadline is < 8s.
            return 1f + 1.5f * i + (i >= variant + 1 ? .25f : 0);
        }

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
                    : index==0 ? 3 : index==4 ? EscapeRoom(risk)
                    : NextRoom(index-1,Math.Max(0,build.Paths[index-1]));
                bool shortRoom=!lesson&&!infinite&&index<3;
                int phrase=shortRoom ? rand.Next(4) : 0;
                // Anchor the first two presses of the lesson to the same devices before
                // and after the wall transition. Normal sections remain independently playable.
                int repeated=0;
                Key previous=Key.None;
                float prior=-3;
                for(int i=0;i<n;i++)
                {
                    int device=lesson ? i : rand.Next(4);
                    float beat;
                    if(lesson) beat=Trial.Centers[i];
                    else if(shortRoom)
                    {
                        beat=FirstRooms(n,i,phrase);
                        if(index==0)
                        {
                            int firstWall=(phrase&1)==0 ? 1 : 3;
                            device=i==0?firstWall:i==1?2*(phrase/2):4-firstWall;
                        }
                    }
                    else
                    {
                        float begin=1.5f;
                        float end=10.5f;
                        if(n==8){begin=1f;end=11.5f;}
                        float target=Mathf.Lerp(begin,end,i/(n-1f));
                        bool syncopate=rand.Next(100)<Math.Min(80,12+pressure*3);
                        float step=syncopate?.25f:.5f;
                        beat=n==8 ? 1f+1.5f*i :
                            Mathf.Clamp(Mathf.Round(target/step)*step,prior+1.5f,end-(n-1-i)*1.5f);
                        // The denser charts still have swing. Delay one note per pair by
                        // an eighth of a second, keeping both judgement windows separate.
                        if(n==7)beat=1.5f+1.5f*i;
                        if(n>=7 && i%2==1 && i<6 && rand.Next(100)<Math.Min(85,pressure+7))
                            beat+=.125f;
                    }
                    float center=local*Trial.Passage+beat;
                    Gate gate=new Gate(sources[device],face,center);
                    if(!lesson)
                    {
                        // End each passage with a lateral dodge, begin the next with a
                        // different key on its second beat to avoid triples at the join.
                        for(int attempt=0;attempt<4;attempt++)
                        {
                            if(!(gate.Answer==previous && (repeated>=2 || i==1 || i==n-1)) &&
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
                    int difficulty=1+(off?1:0)+(gate.Pattern.TimingType==Timing.Clutch?1:0)
                        +(i>0 && (n>=7||beat-prior<=1.5f)?1:0)+(face!=Face.Floor?1:0);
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
