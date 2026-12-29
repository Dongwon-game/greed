namespace GreedChamber
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using GreedLast;
    using Result=GreedLast.GreedLastJudgementResult;

    // Test fixture only. Keep the game's own ApplyGift, settlement, score and chart.
    internal sealed partial class Expedition
    {
        internal int Fired;
        internal void Force(int slot,int id) => offers[slot,GiftPath(id)]=id;
    }

    public static class BalanceAudit
    {
        static readonly GreedLastPatternModel[] Deck=new GreedLastPatternModel[]{/*DECK*/};
        static readonly GreedLastPatternModel[] Sources={Deck[0],Deck[2],Deck[1],Deck[3]};
        static readonly System.Reflection.PropertyInfo Channel=typeof(GreedLastPatternModel)
            .GetProperty("AuthoredChannel",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        public static GreedLastRunChannel Authored(GreedLastPatternModel p)=>(GreedLastRunChannel)Channel.GetValue(p);

        struct Hit
        {
            public Gate gate;
            public int tier;
            public float time,delta;
            public Result result;
        }

        // Stress inputs, not human success estimates. Share random draws by
        // room and ordinal across builds. Both signs of Good must be possible.
        static Hit[] Pattern(int risk,int seed,int mode,bool infinite,int route=0)
        {
            var build=new Expedition(seed);
            for(int j=0;j<3;j++)
            {
                build.Choose(j,infinite?Math.Clamp(risk-2*j,0,2):route%3);
                route/=3;
            }
            var hits=new List<Hit>();
            for(int first=0;first<(infinite?49:1);first+=3)
            {
                var chart=new Course(Sources,seed,build,infinite,true,first);
                int room=-1;
                Random rng=null;
                for(int i=0;i<chart.Gates.Length;i++)
                {
                    var g=chart.Gates[i];
                    float t=chart.Origin+g.Center;
                    if(infinite && (g.Center>=48 || first>0 && g.Center<12 || t>=600))continue;
                    int block=(int)(t/12);
                    if(room!=block){room=block;rng=new Random(seed*131+block+5043);}
                    int tier=chart.Difficulty[i];
                    double u=rng.NextDouble(), v=rng.NextDouble();
                    double miss=mode==1?.012+.004*(tier-1):.055+.016*(tier-1);
                    double good=mode==1?.10+.022*(tier-1):.21+.035*(tier-1);
                    Result result=mode==0?Result.Success:u<miss?Result.Miss:u<miss+good?Result.Good:Result.Success;
                    float delta=result==Result.Good?(v<.5?-.18f:g.Pattern.GoodWindowSeconds-.05f):
                        result==Result.Success?(mode!=0 && v<.32?.08f:0):.5f;
                    if(hits.Count>0 && hits[hits.Count-1].time>=t)throw new Exception("Stream ordering");
                    hits.Add(new Hit{gate=g,tier=tier,time=t,delta=delta,result=result});
                }
            }
            return hits.ToArray();
        }

        static int[] Paths(int[] ids)=>Array.ConvertAll(ids,Expedition.GiftPath);
        static int Risk(int[] ids)=>Expedition.GiftPath(ids[0])+Expedition.GiftPath(ids[1])+Expedition.GiftPath(ids[2]);
        static Expedition Normal(Hit[] hits,int seed,int route,int[] force=null,bool skills=false)
        {
            var e=new Expedition(seed);
            e.StartGift(1);
            int prev=0;
            for(int index=0;index<hits.Length;index++)
            {
                var h=hits[index];
                int room=(int)(h.time/12);
                if(room!=prev)
                {
                    if(room==4)e.RecoverCore();
                    else
                    {
                        if(force!=null)e.Force(room-1,force[room-1]);
                        e.Choose(room-1,route%3);
                        if(room==2)e.GiveRelic(route%3);
                        route/=3;
                    }
                    prev=room;
                }
                PlayGate(e,hits,index,true,skills);
                if(e.Hp==0)break;
            }
            e.Settle();
            return e;
        }

        static void Routes(string path,int seeds)
        {
            var control=new int[3];
            using var real=new StreamWriter(Path.Combine(path,"offers.csv"));
            real.WriteLine("mode,seed,route,a,b,c,score,hp,fired");
            using var forced=new StreamWriter(Path.Combine(path,"normal.csv"));
            forced.WriteLine("a,b,c,risk,mean");
            for(int route=0;route<27;route++)
            {
                var maps=new List<Hit[]>();
                for(int seed=0;seed<1024;seed++)
                for(int mode=0;mode<3;mode++)
                {
                    var hits=Pattern(0,seed,mode,false,route);
                    if(seed<Math.Min(seeds,64) && mode==0)maps.Add(hits);
                    var e=Normal(hits,seed,route);
                    if(mode==0 && seed==72 && route%13==0)control[route/13]=e.Score;
                    real.WriteLine($"{mode},{seed},{route},{e.Gifts[0]},{e.Gifts[1]},{e.Gifts[2]},{e.Score},{e.Hp},{e.Fired}");
                }
                for(int a=0;a<24;a++)for(int b=0;b<24;b++)for(int c=0;c<24;c++)
                {
                    if(a==b || b==c || a==c)continue;
                    if(Expedition.GiftPath(a)+3*Expedition.GiftPath(b)+9*Expedition.GiftPath(c)!=route)continue;
                    int[] ids={a,b,c};
                    long total=0;
                    for(int seed=0;seed<maps.Count;seed++)total+=Normal(maps[seed],seed,route,ids).Score;
                    forced.WriteLine($"{a},{b},{c},{Risk(ids)},{total/(double)maps.Count:F3}");
                }
            }
            if(!(control[0]>0 && control[0]<control[1] && control[1]<control[2]))
                throw new Exception("Seed 72 route reward order");
            File.WriteAllText(Path.Combine(path,"seed72.txt"),
                $"same seed 72, starter 1, perfect play: safe {control[0]} / middle {control[1]} / greedy {control[2]}");
        }

        struct Stats
        {
            public long s120,s180,total,alive120,alive180,alive600;
            public double time;
            public int high,low;
            public void Add(Hit[] hits,int seed,int[] ids,int[] paths,int starter,int extra,int relic,int period)
            {
                var e=Expedition.Infinite(seed,paths,ids);
                e.StartGift(starter);
                e.GiveBonusGift(extra);
                e.GiveRelic(relic);
                if(period>=0)e.EnterPeriod(period);
                int early=0,mid=0;
                float life=600;
                foreach(var h in hits)
                {
                    e.Resolve(h.result,h.tier,false,h.gate,h.delta);
                    if(h.time<120)early=e.Score;
                    if(h.time<180)mid=e.Score;
                    if(e.Hp==0){life=h.time;break;}
                }
                s120+=early;s180+=mid;total+=e.Score;time+=life;
                if(life>=120)alive120++;
                if(life>=180)alive180++;
                if(life>=600)alive600++;
                high=Math.Max(high,e.Score);
                low=low==0?e.Score:Math.Min(low,e.Score);
            }
            public string Row(double n)=>$"{s120/n:F2},{s180/n:F2},{total/n:F2},{time/n:F2},{alive120/n:F4},{alive180/n:F4},{alive600/n:F4},{low},{high}";
        }

        static void Endless(string path,int seeds,int period)
        {
            using var data=new StreamWriter(Path.Combine(path,"endless.csv"));
            data.WriteLine("mode,a,b,c,risk,starter,extra,relic,s120,s180,s600,seconds,live120,live180,live600,low,high");
            using var charts=new StreamWriter(Path.Combine(path,"pressure.csv"));
            charts.WriteLine("risk,seed,room,count,pairs,offbeat,center,difficulty");
            for(int risk=0;risk<=6;risk++)
            for(int mode=0;mode<3;mode++)
            {
                var maps=new List<Hit[]>();
                for(int seed=0;seed<seeds;seed++)
                {
                    var hits=Pattern(risk,seed,mode,true);
                    maps.Add(hits);
                    if(mode!=0)continue;
                    for(int j=0;j<50;j++)
                    {
                        int count=0,pairs=0,off=0,center=0,weight=0;
                        foreach(var h in hits)if((int)(h.time/12)==j)
                        {
                            count++;weight+=h.tier;
                            if(h.gate.SecondStrike)pairs++;
                            if(Expedition.Offbeat(h.gate))off++;
                            if(h.gate.Answer==GreedLastRunChannel.Center)center++;
                        }
                        charts.WriteLine($"{risk},{seed},{j},{count},{pairs},{off},{center},{weight}");
                    }
                }
                for(int a=0;a<24;a++)for(int b=a;b<24;b++)for(int c=b;c<24;c++)
                {
                    if((a==b||b==c)&&c>=6)continue; // Only historical six can repeat.
                    int[] ids={a,b,c};
                    if(Risk(ids)!=risk)continue;
                    int[] paths=Paths(ids);
                    void Record(int start,int extra,int relic,int count)
                    {
                        var scores=new Stats();
                        for(int seed=0;seed<count;seed++)scores.Add(maps[seed],seed,ids,paths,start,extra,relic,period);
                        data.WriteLine($"{mode},{a},{b},{c},{risk},{start},{extra},{relic},{scores.Row(count)}");
                    }
                    Record(1,1,1,seeds);
                    // Selected attack, mixed and health sets with all distinct starter/extra effects.
                    if((a==0&&b==2&&c==4)||(a==5&&b==14&&c==23)||(a==0&&b==1&&c==6)||
                        (a==5&&b==14&&c==17)||(a==5&&b==12&&c==17)||(a==1&&b==18&&c==21)||
                        (a==1&&b==1&&c==1)||(a==5&&b==5&&c==5)||(a==1&&b==9&&c==21)||
                        (a==1&&b==5&&c==17)||(a==1&&b==11&&c==15)||(a==5&&b==11&&c==14))
                    for(int i=0;i<3;i++)for(int j=i;j<3;j++)for(int k=0;k<3;k++)
                        if(i!=1||j!=1||k!=1)Record(i,j,k,seeds);
                }
            }
        }

        // Optimized equipment can change the ranking substantially. Keep this small
        // sensitivity study separate from the 2,024-set fixed-equipment comparison.
        public static void Finalists(string path,int seeds)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            var finalists=new[]{
                new[]{5,14,17},new[]{5,12,17},new[]{1,18,21}, // 0accf6 profile leaders
                new[]{4,14,23},new[]{12,17,20},new[]{0,1,15}, // current profile leaders
                new[]{4,5,23},new[]{12,15,20},new[]{1,15,21}, // close alternatives
                new[]{0,2,4},new[]{6,7,11},new[]{2,13,16}
            };
            using var data=new StreamWriter(Path.Combine(path,"finalists.csv"));
            data.WriteLine("period,mode,a,b,c,risk,starter,extra,relic,s120,s180,s600,seconds,live120,live180,live600,low,high");
            for(int mode=0;mode<3;mode++)
            for(int risk=0;risk<=6;risk++)
            {
                var maps=new List<Hit[]>();
                foreach(var ids in finalists)
                {
                    if(Risk(ids)!=risk)continue;
                    if(maps.Count==0)
                        for(int seed=0;seed<seeds;seed++)maps.Add(Pattern(risk,seed,mode,true));
                    var paths=Paths(ids);
                    for(int period=-1;period<2;period++)
                    for(int i=0;i<3;i++)
                    for(int j=i;j<3;j++)
                    for(int k=0;k<3;k++)
                    {
                        var scores=new Stats();
                        for(int seed=0;seed<seeds;seed++)scores.Add(maps[seed],seed,ids,paths,i,j,k,period);
                        data.WriteLine($"{period},{mode},{ids[0]},{ids[1]},{ids[2]},{risk},{i},{j},{k},{scores.Row(seeds)}");
                    }
                }
            }
            File.WriteAllText(Path.Combine(path,"seeds.txt"),seeds.ToString());
        }

        static void Availability(string path)
        {
            // Real offers along each of the three single-lane strategies. No forced loadouts.
            var counts=new Dictionary<string,int>();
            using var log=new StreamWriter(Path.Combine(path,"draws.csv"));
            log.WriteLine("a,b,c,count");
            for(int route=0;route<3;route++)
            for(int seed=0;seed<100000;seed++)
            {
                var e=new Expedition(seed);
                for(int j=0;j<3;j++)e.Choose(j,route);
                string key=string.Join(",",e.Gifts);
                counts.TryGetValue(key,out int prior);
                counts[key]=prior+1;
            }
            foreach(var kv in counts)log.WriteLine($"{kv.Key},{kv.Value}");
        }

        // Legal gestures only. Rotate the three actions, bank a large stake.
        // The shot policy always fires when loaded; it never reads future misses.
        static void PlayGate(Expedition e,Hit[] hits,int i,bool normal,bool skills)
        {
            var h=hits[i];
            if(skills && (e.FinishFire(h.gate) || e.Marked && e.BreakDevice(h.gate,!e.CounterReady,h.time,
                i+1<hits.Length && hits[i+1].gate.SecondStrike)))return;
            e.Resolve(h.result,h.tier,normal,h.gate,h.delta);
            if(!skills || h.result==Result.Miss || i+1>=hits.Length)return;
            var next=hits[i+1];
            float end=h.time+.635f;
            if(next.gate.SecondStrike || next.time-h.time-(next.gate.Center-next.gate.Start)<=.755f ||
                end>=(normal?60:120))return;
            if(normal && (h.time<47.55f && end>=47.55f ||
                h.time<36 && (next.time>12*(int)(h.time/12)+Trial.Commit || end%12>=Trial.ForkOpen)))return;
            int pick=e.Stake>=60?0:e.Casts%3;
            for(int j=0;j<3;j++)
            {
                int hand=(pick+j)%3;
                if(!e.CanPlay(hand))continue;
                if(!e.UseArt(hand))throw new Exception("missed action");
                return;
            }
        }

        // Pair the same seeds, mandatory input stream and loadout with and
        // without skills. Run all six orders on normal and all sets on endless.
        public static void Actions(string folder,int seeds)
        {
            using var normal=new StreamWriter(Path.Combine(folder,"hands.csv"));
            normal.WriteLine("mode,route,a,b,c,passive,active,alive0,alive1,casts,breaks");
            for(int mode=0;mode<3;mode++)
            for(int route=0;route<27;route++)
            {
                var rooms=new Hit[seeds][];
                for(int s=0;s<seeds;s++)rooms[s]=Pattern(0,s,mode,false,route);
                for(int a=0;a<24;a++)for(int b=0;b<24;b++)for(int c=0;c<24;c++)
                {
                    if(a==b || b==c || a==c || Expedition.GiftPath(a)+3*Expedition.GiftPath(b)+9*Expedition.GiftPath(c)!=route)continue;
                    int[] gifts={a,b,c};
                    int low=0,high=0,alive0=0,alive1=0,casts=0,broken=0;
                    for(int s=0;s<seeds;s++)
                    {
                        var x=Normal(rooms[s],s,route,gifts);
                        var y=Normal(rooms[s],s,route,gifts,true);
                        if(x.Hp>0)alive0++;
                        if(y.Hp>0)alive1++;
                        low+=x.Score;high+=y.Score;casts+=y.Casts;broken+=y.Shatters;
                        if(!y.Settled || y.Blocks>3 || y.HitsRecovered>2)throw new Exception("unsettled or unbounded");
                    }
                    normal.WriteLine($"{mode},{route},{a},{b},{c},{low},{high},{alive0},{alive1},{casts},{broken}");
                }
            }
            using var data=new StreamWriter(Path.Combine(folder,"actions.csv"));
            data.WriteLine("mode,risk,a,b,c,passive,active,blocks,echo,steals,chains,casts,breaks,healed,alive0,alive1");
            for(int mode=0;mode<3;mode++)
            for(int risk=0;risk<=6;risk++)
            {
                var charts=new Hit[seeds][];
                for(int seed=0;seed<seeds;seed++)charts[seed]=Pattern(risk,seed,mode,true);
                for(int a=0;a<22;a++)for(int b=a+1;b<23;b++)for(int c=b+1;c<24;c++)
                {
                    int[] gifts={a,b,c};
                    if(Risk(gifts)!=risk)continue;
                    int passive=0,active=0,blocks=0,echo=0,steals=0,chains=0;
                    int casts=0,broken=0,healed=0,alive0=0,alive1=0;
                    for(int seed=0;seed<seeds;seed++)
                    for(int play=0;play<2;play++)
                    {
                        var e=Expedition.Infinite(seed,Paths(gifts),gifts);
                        e.StartGift(1);e.GiveBonusGift(1);e.GiveRelic(1);
                        var hits=charts[seed];
                        for(int i=0;hits[i].time<120 && e.Hp>0;i++)
                            PlayGate(e,hits,i,false,play==1);
                        if(play==0){passive+=e.Score;if(e.Hp>0)alive0++;}
                        else
                        {
                            if(e.Hp>0)alive1++;
                            casts+=e.Casts;broken+=e.Shatters;healed+=e.HitsRecovered;
                            active+=e.Score;blocks+=e.Blocks;echo+=e.EchoTotal;
                            steals+=e.Raids;chains+=e.Chains;
                        }
                    }
                    data.WriteLine($"{mode},{risk},{a},{b},{c},{passive},{active},{blocks},{echo},{steals},{chains},{casts},{broken},{healed},{alive0},{alive1}");
                }
            }
            File.WriteAllText(Path.Combine(folder,"seeds.txt"),seeds.ToString());
        }

        public static void Run(string path,int seeds,int period)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            Availability(path);
            Routes(path,seeds);
            Endless(path,seeds,period);
            File.WriteAllText(Path.Combine(path,"period.txt"),period.ToString());
        }
    }
}
