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

#if ACTIONS_AUDIT
    namespace Passive
    {
        internal sealed partial class Expedition
        {
            internal void Force(int slot,int id) => offers[slot,GiftPath(id)]=id;
        }
    }
#endif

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
        static Expedition Normal(Hit[] hits,int seed,int route,int[] force=null)
        {
            var e=new Expedition(seed);
            e.StartGift(1);
            var trace=new Trace();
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
                trace.Play(e,hits,index,true);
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
                var trace=new Trace();
                for(int i=0;i<hits.Length;i++)
                {
                    var h=hits[i];
                    trace.Play(e,hits,i,false);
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

        // Same rules as the player. At most one normal judgement per device.
        // An automatic destruction is not a judgement and cannot pay again.
        struct Trace
        {
            public int devices,broken,maxChain,mask;
            int chain;
            public void Play(Expedition e,Hit[] hits,int i,bool normal)
            {
                var h=hits[i];
                devices++;
                int serial=e.SkillSerial;
                int score=e.Score,gold=e.Gold,combo=e.Combo,casts=e.Casts;
                int grades=e.Exact+e.Good+e.Miss;
                if(e.TryBreak(h.gate,h.time,i+1<hits.Length && hits[i+1].gate.SecondStrike))
                {
                    broken++;
                    maxChain=Math.Max(maxChain,++chain);
                    if(chain>2 || e.Score!=score || e.Gold!=gold || e.Casts!=casts || e.Combo!=combo ||
                        e.Exact+e.Good+e.Miss!=grades)
                        throw new Exception($"Destruction created a follow-up or reward: {string.Join("/",e.Gifts)} at {h.time}");
                }
                else
                {
                    chain=0;
                    e.Resolve(h.result,h.tier,normal,h.gate,h.delta);
                }
                if(e.SkillSerial!=serial)mask|=e.FiredGifts;
            }
        }

#if ACTIONS_AUDIT
        // Compare the current build against a second assembly namespace from
        // 5e9407. Neither receives any inputs beyond the shared dodge stream.
        // Run each until its own death, retaining the common timeline.
        struct Pair
        {
            public long passive,active,banked,lost,echo;
            public int alive0,alive1,devices,casts,breaks,blocks,healed,chains,fire,maxChain,mask;
            public void Run(Hit[] hits,int seed,int[] ids,int[] paths,bool normal,int period)
            {
                var old=normal?new Passive.Expedition(seed):Passive.Expedition.Infinite(seed,paths,ids);
                var e=normal?new Expedition(seed):Expedition.Infinite(seed,paths,ids);
                old.StartGift(1);e.StartGift(1);
                if(!normal)
                {
                    old.GiveBonusGift(1);old.GiveRelic(1);
                    e.GiveBonusGift(1);e.GiveRelic(1);
                    if(period>=0){old.EnterPeriod(period);e.EnterPeriod(period);}
                }
                int prev=0;
                var trace=new Trace();
                for(int i=0;i<hits.Length && hits[i].time<120 && (old.Hp>0 || e.Hp>0);i++)
                {
                    var h=hits[i];
                    int room=(int)(h.time/Trial.Passage);
                    if(normal && room!=prev)
                    {
                        if(room==4){old.RecoverCore();e.RecoverCore();}
                        else
                        {
                            int slot=room-1,path=paths[slot];
                            old.Force(slot,ids[slot]);e.Force(slot,ids[slot]);
                            old.Choose(slot,path);e.Choose(slot,path);
                            if(room==2){old.GiveRelic(path);e.GiveRelic(path);}
                        }
                        prev=room;
                    }
                    if(old.Hp>0)old.Resolve(h.result,h.tier,normal,h.gate,h.delta);
                    if(e.Hp>0)trace.Play(e,hits,i,normal);
                }
                if(normal){old.Settle();e.Settle();}
                if((normal && (!e.Settled || !old.Settled)) || e.Blocks>3 || e.HitsRecovered>2 ||
                    e.Hp>e.MaxHp || trace.broken!=e.Shatters ||
                    trace.devices!=e.Exact+e.Good+e.Miss+e.Blocks+trace.broken)
                    throw new Exception($"Unbalanced device ledger: {string.Join("/",ids)} at seed {seed}");
                passive+=old.Score;active+=e.Score;
                if(old.Hp>0)alive0++;
                if(e.Hp>0)alive1++;
                devices+=trace.devices;breaks+=trace.broken;blocks+=e.Blocks;casts+=e.Casts;
                healed+=e.HitsRecovered;fire+=e.FireChains;chains+=e.Chains;echo+=e.EchoTotal;
                banked+=e.BankedStake;lost+=e.LostStake;
                maxChain=Math.Max(maxChain,trace.maxChain);
                mask|=trace.mask;
            }
            public const string Columns="passive,active,alive0,alive1,casts,breaks,devices,blocks,healed,chains,fire,echo,banked,lost,maxChain,triggered";
            public string Row()=>$"{passive},{active},{alive0},{alive1},{casts},{breaks},{devices},{blocks},{healed},{chains},{fire},{echo},{banked},{lost},{maxChain},{mask}";
        }

        // Highlight both tails and expose route/season differences, including
        // score penalties in perfect play. Deltas weight each trio equally.
        sealed class Summary
        {
            long alive0,alive1,devices,broken;
            int rows,negative,silent,mask,maxChain;
            double sum,low=double.MaxValue,high=double.MinValue,maxShare;
            string weakest,strongest,mostBroken;
            readonly long[] total=new long[7];
            readonly int[] count=new int[7];
            public void Record(Pair p,int a,int b,int c,int risk)
            {
                if(p.passive<=0 || p.devices==0 || (p.mask&~((1<<a)|(1<<b)|(1<<c)))!=0)
                    throw new Exception($"Invalid row {a}/{b}/{c}");
                double delta=100.0*(p.active-p.passive)/p.passive;
                double share=100.0*p.breaks/p.devices;
                if(delta<low){low=delta;weakest=$"{a}/{b}/{c}";}
                if(delta>high){high=delta;strongest=$"{a}/{b}/{c}";}
                if(share>maxShare){maxShare=share;mostBroken=$"{a}/{b}/{c}";}
                if(delta<0)negative++;
                if(p.casts==0)silent++;
                sum+=delta;rows++;mask|=p.mask;
                alive0+=p.alive0;alive1+=p.alive1;
                devices+=p.devices;broken+=p.breaks;
                maxChain=Math.Max(maxChain,p.maxChain);
                total[risk]+=p.active;count[risk]++;
            }
            public void Write(StreamWriter report,int mode,int seeds,bool normal,int period)
            {
                if(rows!=(normal?12144:2024))throw new Exception("Incomplete matrix");
                string name=normal?"normal":period<0?"endless":$"period {period}";
                string grades=mode==0?"exact":mode==1?"occasional":"frequent";
                report.WriteLine($"{name} {grades} ({rows} x {seeds}) mean {sum/rows:F2}% | min {low:F2}% [{weakest}] max {high:F2}% [{strongest}] | lower {negative} | alive {alive0} -> {alive1} / {rows*seeds}");
                report.WriteLine($"  auto-break {100.0*broken/devices:F2}% peak {maxShare:F2}% [{mostBroken}] max consecutive {maxChain} | zero-cast sets {silent} | fired IDs {mask:X6}");
                report.Write("  mean score across risk 0..6");
                for(int i=0;i<=6;i++)report.Write($" {total[i]/(double)(count[i]*seeds):F0}");
                report.WriteLine();
            }
        }

        static void Matrix(string folder,StreamWriter report,int seeds,bool normal,int period)
        {
            string csv=normal?"hands":period<0?"actions":$"actions-p{period}";
            using var data=new StreamWriter(Path.Combine(folder,csv+".csv"));
            data.WriteLine("mode,"+(normal?"route":"risk")+",a,b,c,"+Pair.Columns);
            for(int mode=0;mode<3;mode++)
            {
                var summary=new Summary();
                for(int group=0;group<(normal?27:7);group++)
                {
                    var charts=new Hit[seeds][];
                    for(int seed=0;seed<seeds;seed++)charts[seed]=Pattern(group,seed,mode,!normal,group);
                    for(int a=0;a<24;a++)for(int b=normal?0:a+1;b<24;b++)for(int c=normal?0:b+1;c<24;c++)
                    {
                        if(a==b || b==c || a==c)continue;
                        int x=Expedition.GiftPath(a),y=Expedition.GiftPath(b),z=Expedition.GiftPath(c);
                        if((normal?x+3*y+9*z:x+y+z)!=group)continue;
                        int[] ids={a,b,c},paths={x,y,z};
                        var p=new Pair();
                        for(int seed=0;seed<seeds;seed++)p.Run(charts[seed],seed,ids,paths,normal,period);
                        data.WriteLine($"{mode},{group},{a},{b},{c},{p.Row()}");
                        summary.Record(p,a,b,c,x+y+z);
                    }
                }
                summary.Write(report,mode,seeds,normal,period);
            }
        }

        // Compare outcomes independently of score and item names. Within each
        // risk bucket the chart and all required dodges are identical. Keep a
        // second count including visual role flags; neither proves human feel.
        static void SameRoad(StreamWriter report)
        {
            int sets=0,longestIdle=0,mechanics=0,effects=0;
            for(int risk=0;risk<=6;risk++)
            {
                var hits=Pattern(risk,4,0,true);
                var idle=(Hit[])hits.Clone();
                const int open=12;
                for(int i=open;i<idle.Length;i++){idle[i].result=Result.Miss;idle[i].delta=.5f;}
                var outcomes=new Dictionary<string,int>();
                var visuals=new Dictionary<string,int>();
                int rows=0;
                for(int a=0;a<22;a++)for(int b=a+1;b<23;b++)for(int c=b+1;c<24;c++)
                {
                    int[] ids={a,b,c};
                    if(Risk(ids)!=risk)continue;
                    int[] paths=Paths(ids);
                    rows++;
                    var e=Expedition.Infinite(4,paths,ids);
                    var trace=new Trace();
                    var changes=new System.Text.StringBuilder();
                    var roles=new System.Text.StringBuilder();
                    for(int i=0;hits[i].time<120;i++)
                    {
                        int before=e.SkillSerial,broken=e.Shatters;
                        trace.Play(e,hits,i,false);
                        changes.Append(e.Shatters!=broken?'X':'-').Append(e.Barrier?'B':'-')
                            .Append(e.EchoArmed?'E':'-').Append(e.Vision).Append('/').Append(e.Stake).Append(';');
                        roles.Append(e.SkillSerial!=before?(int)e.FX:0).Append(';');
                    }
                    outcomes[changes.ToString()]=1;
                    visuals[changes.Append('|').Append(roles.ToString()).ToString()]=1;

                    // Start with maximum health bonuses and seasonal shield.
                    // After the opening, intentionally miss every single call.
                    var stop=Expedition.Infinite(4,paths,ids);
                    stop.StartGift(0);stop.GiveBonusGift(0);stop.GiveRelic(0);stop.EnterPeriod(0);
                    var stopped=new Trace();
                    for(int i=0;i<idle.Length && stop.Hp>0;i++)stopped.Play(stop,idle,i,false);
                    if(stop.Hp!=0 || stop.Exact>open || stop.Good!=0)
                        throw new Exception($"Idle chain {a}/{b}/{c}");
                    longestIdle=Math.Max(longestIdle,stopped.devices-open);
                }
                sets+=rows;mechanics+=outcomes.Count;effects+=visuals.Count;
                report.WriteLine($"  risk {risk} sets {rows} distinct states {outcomes.Count} with role FX {visuals.Count}");
            }
            if(sets!=2024)throw new Exception("Same-road coverage");
            report.WriteLine($"Seed 4 exact 120s: {mechanics} risk-local break/ward/echo/vision/stake traces, {effects} including role FX across {sets} sets. No scores, IDs or audio.");
            report.WriteLine($"Period 0, max-health equipment: all {sets} sets died after input stopped at gate 12. At most {longestIdle} further gates including lethal hit.");
        }

        public static void Actions(string folder,int seeds,int period)
        {
            System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            using var report=new StreamWriter(Path.Combine(folder,"actions-summary.txt"));
            report.WriteLine("Paired synthetic dodges vs 9e39ebd passive. Normal 60s ordered slots, endless 120s sorted sets. CSV values are sums over seeds.");
            report.WriteLine("Same chart and grade draws. Season periods test shield/pulse, not bans. IDs are zero-based. No simulated follow-up inputs.");
            if(period<0)
            {
                Matrix(folder,report,seeds,true,-1);
                Matrix(folder,report,seeds,false,-1);
                for(int phase=0;phase<2;phase++)Matrix(folder,report,Math.Min(seeds,8),false,phase);
                SameRoad(report);
            }
            else Matrix(folder,report,seeds,false,period);
            File.WriteAllText(Path.Combine(folder,"seeds.txt"),seeds.ToString());
        }
#endif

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
