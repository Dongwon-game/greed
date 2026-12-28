using System;
using System.Collections.Generic;
using GreedLast;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Timing = GreedLast.GreedLastTimingType;

namespace GreedChamber
{
    internal enum Hall { Entrance, Lotus, Sun, Forge }

    // The chart is a pure function of the run seed, the decisions already made and the
    // absolute musical section. Scores, misses, gear quality and retry history never enter it.
    internal sealed class Course
    {
        internal readonly Face[] Faces;
        internal readonly Hall[] Halls;
        internal readonly int[] Pairs;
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

        public static Hall RiskHall(int risk) => risk>=5?Hall.Forge:risk>=2?Hall.Sun:Hall.Lotus;
        public static Hall RouteHall(int path) => (Hall)(1+path);
        public static string Name(Hall hall) => hall==Hall.Lotus?"연꽃 수로":hall==Hall.Sun?"태양 회랑":hall==Hall.Forge?"칼날 용광로":"입구";
        public static int RoutePairs(int fork,int path) => path==2 ? (fork==2?3:2) : 0;
        public static int EscapePairs(int risk) => risk>=5 ? 3 : risk>=3 ? 2 : risk>=2 ? 1 : 0;
        public bool Leads(int gate) => gate+1<Gates.Length && Gates[gate+1].SecondStrike;

        // Authored two-beat answers amid longer rests. Times are in half-second beats.
        // Each marked pair ends before the next phrase. Ordinary calls retain .85s of lead.
        static readonly float[] ShortRaid={2,4,8,12,14};
        static readonly float[] RelicRaid={2,4,7.5f,9.5f,14};
        static readonly float[] Judgment={3,5,9,11,14.5f,19,21};
        static readonly float[] SunVault={1.5f,3.25f,5f,6.75f,8.5f,10.5f};
        static readonly float[] FiveOne={3,5,10,16,21};
        static readonly float[] SixOne={3,5,9,13,17,21};
        static readonly float[] SevenOne={3,5,9,12,15,18,21};
        static readonly float[] FiveTwo={3,5,11,19,21};
        static readonly float[] SixTwo={3,5,9,14,19,21};
        static readonly float[] SixThree={3,5,11,13,19,21};
        static readonly float[] SevenTwo={3,5,9,12,15,19,21};
        static readonly float[] SevenThree={3,5,9,12,14,19,21};
        static readonly float[] EightTwo={2,4,7.5f,11,14,17.5f,21,23};
        static readonly float[] EightThree={2,4,7.5f,11,13,17,21,23};
        static readonly float[] EightFour={2,4,8,10,14,16,21,23};

        // At the density cap rotate the phrasing, not the world or the input window.
        // Every line has eight attacks, one syncopated pair, and a lateral finish.
        // Half beats mark exact musical times. Do not apply random swing a second time.
        static readonly float[][][] Pursuit={
            new[]{
                new[]{2f,4,7,10.5f,12.5f,16,19,23},
                new[]{2f,5,7,11.5f,13.5f,17,20,23},
                new[]{2f,5,8,10,14,17.5f,19.5f,23},
                new[]{2f,5,8.5f,10.5f,14,17,21,23}
            },
            new[]{
                new[]{2f,4,7.5f,9.5f,13,17,19,23},
                new[]{2f,5,7,10.5f,12.5f,17,21,23},
                new[]{2f,4,8,11,13,16.5f,18.5f,23},
                new[]{2f,5,7,11,14.5f,16.5f,21,23}
            },
            new[]{
                new[]{2f,4,7.5f,9.5f,14,16,20,22},
                new[]{2f,4,8,10,13.5f,15.5f,20,22},
                new[]{2f,4,8.5f,10.5f,14,16,20,22},
                new[]{2f,4,7,9,13.5f,15.5f,20,22}
            }
        };

        // More risk brings the next challenge forward, independently of gear.
        // 1: displaced volleys. 2: one new strike from the preceding side instead
        // of an alternation. 3: that repeat or the jump/slide opens the offbeat pair.
        internal static int ChaseStage(int room,int risk) =>
            room<15 ? 0 : 1+Math.Min(2,(room-15+risk)/7);

        static void MarkChase(float[] beats,int stage,System.Random random,out int middle,out int repeat)
        {
            // Reservoir-sample only playable placements. A repeat always gets a
            // fresh telegraph; a second strike always has its own distinct key.
            int choices=0;
            middle=repeat=-1;
            for(int a=2;a<beats.Length-1;a++)
            for(int b=2;b<beats.Length-1;b++)
            {
                if(a==b || a+1==b || beats[a]-beats[a-1]==2 || beats[b]-beats[b-1]==2)continue;
                bool off=beats[a]%1!=0 || beats[b]%1!=0;
                if(off!=(stage==3))continue;
                if(random.Next(++choices)==0){middle=a;repeat=stage>=2?b:-1;}
            }
            if(choices==0)throw new InvalidOperationException("Unplayable pursuit phrase");
        }

        static float[] Raid(int count,int pairs,bool brief)
        {
            if(pairs==0)return null;
            if(brief)return ShortRaid;
            if(pairs==1)return count==5?FiveOne:count==6?SixOne:SevenOne;
            if(count==5)return FiveTwo;
            if(count==6)return pairs==2?SixTwo:SixThree;
            if(count==7)return pairs==2?SevenTwo:SevenThree;
            return pairs==2?EightTwo:pairs==3?EightThree:EightFour;
        }

        static float FirstRooms(int count, int i, int variant)
        {
            // Keep the opening on the beat. Teach the two sides and the centre once.
            if (count == 3) return 2f + 2.5f * i;
            if (count == 4)
            {
                if (i == 0) return 1.5f;
                if (i == 1) return variant%2 == 0 ? 3.25f : 3.5f;
                if (i == 2) return variant%2 == 1 ? 5.25f : 5f;
                return 7f;
            }
            throw new ArgumentException("Greedy rooms require a paired phrase");
        }

        public Course(GreedLastPatternModel[] sources, int seed, Expedition build, bool infinite,
            bool subtle, int first=0, bool lesson=false)
        {
            First=first;
            Infinite=infinite;
            int count = lesson ? 2 : infinite ? 6 : 5;
            Faces=new Face[count];
            Halls=new Hall[count];
            Pairs=new int[count];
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
                int path=!lesson&&!infinite && index>=1 && index<=3 ? build.Paths[index-1] : -1;
                Halls[local]=lesson?Hall.Entrance:infinite || index==4 && build.Paths[2]>=0
                    ? RiskHall(risk):RouteHall(path);
                int pairs=lesson ? 0 : infinite ? Math.Min(n/2,(int)RiskHall(risk)-1+(index>=5?1:0)+(index>=14?1:0))
                    : index==4 ? EscapePairs(risk) : RoutePairs(index-1,path);
                Pairs[local]=pairs;
                float[] raid=Raid(n,pairs,shortRoom);
                // The second fork teaches two consecutive pairs. The pursuit recalls
                // them at the door before a lone offbeat and a final reversal.
                if(!infinite && index==2 && path==2)raid=RelicRaid;
                if(!infinite && index==4 && risk>=5)raid=Judgment;
                int phrase=rand.Next(4);
                int wall=rand.Next(2)==0?1:3;
                int vertical=rand.Next(2)*2;
                int chase=infinite && !lesson ? ChaseStage(index,risk) : 0;
                int middle=-1,repeat=-1;
                if(chase>0)
                {
                    // Alternate two pools by absolute room so even at a streaming
                    // boundary adjacent rooms never repeat the same rhythm.
                    raid=Pursuit[pairs-2][2*rand.Next(2)+(index&1)];
                    MarkChase(raid,chase,rand,out middle,out repeat);
                }
                float drift=0;
                // Anchor the first two presses of the lesson to the same devices before
                // and after the wall transition. Normal sections remain independently playable.
                int repeated=0;
                Key previous=Key.None;
                float prior=-3;
                for(int i=0;i<n;i++)
                {
                    int device=lesson ? i : rand.Next(4);
                    float beat;
                    bool follow=raid!=null && i>0 && raid[i]-raid[i-1]==2;
                    bool lead=raid!=null && i+1<n && raid[i+1]-raid[i]==2;
                    if(lesson) beat=Trial.Centers[i];
                    else if(chase>0)
                    {
                        beat=raid[i]*Trial.Beat;
                        int from=previous==Key.Left?3:previous==Key.Right?1:i==0?wall:1+2*rand.Next(2);
                        if(i==middle)from=vertical;
                        else if(i==repeat)from=4-from;
                        device=(from+(int)face)%4;
                    }
                    else if(raid!=null)
                    {
                        // Swing whole pairs together, with a fixed first and last attack.
                        if(!follow)
                        {
                            int last=lead?i+1:i;
                            drift=i>0 && last<n-1 && raid[last+1]-raid[last]>=3.5f &&
                                rand.Next(100)<Math.Min(85,30+pressure) ? .25f : 0;
                        }
                        beat=raid[i]*Trial.Beat+drift;
                        if(lead)
                        {
                            // The opening volley is always a real left/right reversal.
                            // Later volleys can open from above or below, then cut across.
                            int from=i==0?wall:rand.Next(2)==0?1:3;
                            if(previous==(from==1?Key.Left:Key.Right))from=4-from;
                            if(i>0 && previous!=Key.Center && rand.Next(3)==0)from=2*rand.Next(2);
                            if(i==2 && (raid==RelicRaid || raid==Judgment))from=vertical;
                            device=(from+(int)face)%4;
                        }
                        else if(follow)
                        {
                            int from=previous==Key.Left?3:previous==Key.Right?1:1+2*rand.Next(2);
                            device=(from+(int)face)%4;
                        }
                        else if(i==2)device=(vertical+(int)face)%4;
                    }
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
                        float target=Mathf.Lerp(begin,end,i/(n-1f));
                        bool syncopate=rand.Next(100)<Math.Min(80,12+pressure*3) &&
                            (infinite || Halls[local]!=Hall.Lotus);
                        float step=syncopate?.25f:.5f;
                        beat=Mathf.Clamp(Mathf.Round(target/step)*step,prior+1.5f,end-(n-1-i)*1.5f);
                    }
                    if(!lesson && !infinite && index>=1 && index<=3 && path==1)
                    {
                        // A syncopated low/high response bracketed by moving walls.
                        if(!shortRoom)beat=SunVault[i];
                        device=i==1?vertical:i==2?2-vertical:i==0?wall:i==n-1?4-wall:device;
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
                            p.HitSeconds,p.AvoidanceType),face,center,follow);
                    }
                    bool off=beat*2!=Mathf.Round(beat*2);
                    int difficulty=1+(off?1:0)+(gate.Pattern.TimingType==Timing.Clutch?1:0)
                        +(i>0 && beat-prior<=1.5f?1:0)+(follow?1:0)+(face!=Face.Floor?1:0);
                    weights.Add(Math.Min(5,difficulty));
                    gates.Add(subtle?gate:new Gate(gate.Pattern,Face.Floor,center,follow));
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
