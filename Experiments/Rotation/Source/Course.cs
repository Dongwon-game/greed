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

        // Four phrases for each pressure budget. Each number is a half beat
        // (250ms). A gap of four is a double strike. Never shrink the input
        // window or introduce a random offset after a phrase has been picked.
        // The first forge door always teaches left/right at 13s then 14s.
        static readonly byte[] Bank={
            8,16,24,   8,18,26,   8,16,28,   8,20,28};
        static readonly byte[] Tide={
            6,13,21,28,   5,12,21,28,   6,13,20,27,   5,13,20,28};
        static readonly byte[] Raid={
            4,8,15,19,28,   4,8,16,23,27,   4,8,17,21,28,   4,8,18,25,29};
        static readonly byte[] Siege={
            6,10,17,21,28,   4,12,16,23,27,   5,9,16,20,28,   6,13,17,24,28};
        static readonly byte[] Calm={
            6,14,22,30,42,   6,18,26,34,42,   6,16,24,32,42,   6,14,24,34,42};
        static readonly byte[] CalmSix={
            6,12,18,26,34,42,   6,14,22,30,36,42,   6,12,20,28,36,42,   6,14,20,26,34,42};
        static readonly byte[] SunVault={
            6,13,20,27,35,42,   6,13,21,28,35,42,   5,13,20,28,35,42,   5,12,20,27,35,42};
        static readonly byte[] FiveOne={
            6,10,17,29,42,   6,19,31,38,42,   6,14,27,31,42,   6,17,21,34,42};
        static readonly byte[] SixOne={
            6,10,17,24,31,42,   6,17,24,31,38,42,   6,13,22,26,35,42,   6,14,18,25,33,42};
        static readonly byte[] SixTwo={
            6,10,17,21,32,42,   6,16,27,31,38,42,   6,16,20,27,31,42,   6,10,19,29,38,42};
        static readonly byte[] SevenOne={
            6,10,16,22,29,35,42,   6,13,19,26,32,38,42,   6,12,18,24,31,35,42,   6,12,19,23,30,36,42};
        static readonly byte[] SevenTwo={
            6,10,16,20,27,33,42,   6,15,21,28,32,38,42,   6,10,19,25,32,36,42,   6,12,16,23,29,38,42};
        static readonly byte[] SevenThree={
            6,10,17,21,28,32,42,   6,16,20,27,31,38,42,   6,10,18,25,29,38,42,   6,10,20,24,31,35,42};
        static readonly byte[] EightTwo={
            4,8,14,18,24,31,37,46,   4,13,19,26,32,36,42,46,   4,10,16,22,26,35,39,46,   4,8,15,21,30,34,40,46};
        static readonly byte[] EightThree={
            4,8,14,18,24,31,35,46,   4,15,19,26,32,36,42,46,   4,10,14,23,27,36,40,46,   4,8,14,20,31,35,42,46};
        static readonly byte[] EightFour={
            4,8,15,19,28,32,42,46,   4,8,18,22,31,35,42,46,   4,8,16,20,27,31,42,46,   4,8,17,21,30,34,42,46};

        static byte[] Rhythm(int count,int pairs,int room,int path,bool brief) => (count,pairs) switch
        {
            (3,0)=>Bank, (4,0)=>Tide, (5,2) when brief=>room==1?Raid:Siege,
            (5,0)=>Calm, (5,1)=>FiveOne,
            (6,0)=>path==1?SunVault:CalmSix, (6,1)=>SixOne, (6,2)=>SixTwo,
            (7,1)=>SevenOne, (7,2)=>SevenTwo, (7,3)=>SevenThree,
            (8,2)=>EightTwo, (8,3)=>EightThree, (8,4)=>EightFour,
            _=>throw new InvalidOperationException($"Unscored room {room}, {count} calls and {pairs} pairs")
        };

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
                // Adjacent rooms draw from opposite halves, including when a
                // chart page is rebuilt at the next fork or stream overlap.
                int motif=((Mix(seed,97)^index)&1)+2*rand.Next(2);
                int wall=rand.Next(2)==0?1:3;
                int vertical=rand.Next(2)*2;
                int chase=infinite && !lesson ? ChaseStage(index,risk) : 0;
                bool opening=!lesson && !infinite && index==0;
                byte[] sheet=lesson || opening || chase>0 ? null : Rhythm(n,pairs,index,path,shortRoom);
                float[] pursuit=null;
                int middle=-1,repeat=-1;
                if(chase>0)
                {
                    pursuit=Pursuit[pairs-2][2*rand.Next(2)+(index&1)];
                    MarkChase(pursuit,chase,rand,out middle,out repeat);
                }
                // On paired routes a jump or duck can replace a call, never
                // its reply. The second half always has a free lateral answer.
                if(sheet!=null && pairs>0)
                {
                    int choices=0;
                    for(int k=0;k<n-1;k++)
                    {
                        if(k==0 && sheet==Raid)continue;
                        int at=n*motif+k;
                        if(k>0 && sheet[at]-sheet[at-1]==4)continue;
                        if(rand.Next(++choices)==0)middle=k;
                    }
                }
                // Anchor the first two presses of the lesson to the same devices before
                // and after the wall transition. Normal sections remain independently playable.
                int repeated=0;
                Key previous=Key.None;
                float prior=-3;
                for(int i=0;i<n;i++)
                {
                    int device;
                    int at=n*motif+i;
                    bool follow=i>0 && (chase>0 ? pursuit[i]-pursuit[i-1]==2 :
                        sheet!=null && sheet[at]-sheet[at-1]==4);
                    float beat;
                    if(lesson)
                    {
                        beat=Trial.Centers[i];
                        device=i;
                    }
                    else if(opening)
                    {
                        beat=2+2.5f*i;
                        device=i==0?wall:i==1?vertical:4-wall;
                    }
                    else if(chase>0)
                    {
                        beat=pursuit[i]*Trial.Beat;
                        int from=previous==Key.Left?3:previous==Key.Right?1:i==0?wall:1+2*rand.Next(2);
                        if(i==middle)from=vertical;
                        else if(i==repeat)from=4-from;
                        device=(from+(int)face)%4;
                    }
                    else
                    {
                        beat=sheet[at]*(Trial.Beat*.5f);
                        int from;
                        if(pairs>0)
                        {
                            // Counter a sweep, then let a new opener break the
                            // alternation. Never ask for two identical fast taps.
                            if(i==middle)from=vertical;
                            else if(follow && previous!=Key.Center)from=previous==Key.Left?3:1;
                            else from=i==0?wall:1+2*rand.Next(2);
                        }
                        else if(path==1)
                        {
                            // A rising floor and a falling lintel form the backbeat.
                            int low=n==4 ? motif/2 : motif==3?2:motif/2;
                            int high=n==4 ? 2 : 2+motif/2;
                            from=i==low?vertical:i==high?2-vertical:
                                i==0?wall:i==n-1?4-wall:1+2*rand.Next(2);
                        }
                        else
                        {
                            // The bank route uses only whole beats and single
                            // calls. Alternate the low and high central attack.
                            int pivot=n==3?motif%2:1+motif%3;
                            from=i==pivot?vertical:i==0?wall:i==n-1?4-wall:rand.Next(4);
                        }
                        device=(from+(int)face)%4;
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
