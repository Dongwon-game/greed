namespace GreedChamber
{
    using System;
    using System.IO;
    using System.Text;
    using System.Collections.Generic;

    public static partial class BalanceAudit
    {
        // Count complete traces, never hashes or IDs. Risk, chart seed and
        // incoming grade stream are shared by every build within one group.
        sealed class Groups
        {
            readonly Dictionary<string,List<string>> mechanics=new Dictionary<string,List<string>>();
            readonly Dictionary<string,List<string>> withRoles=new Dictionary<string,List<string>>();
            public int States=>mechanics.Count;
            public int Effects=>withRoles.Count;
            public int Rows { get; private set; }
            static void Group(Dictionary<string,List<string>> groups,string key,string loadout)
            {
                if(!groups.TryGetValue(key,out var list))groups[key]=list=new List<string>();
                list.Add(loadout);
            }

            public void Add(string loadout,StringBuilder states,StringBuilder effects)
            {
                string key=states.ToString();
                Group(mechanics,key,loadout);
                Group(withRoles,key+"|"+effects,loadout);
                Rows++;
            }

            public void Collect(Dictionary<string,int> collisions,int risk,bool roles=false)
            {
                foreach(var list in (roles?withRoles:mechanics).Values)
                for(int i=0;i<list.Count;i++)for(int j=i+1;j<list.Count;j++)
                {
                    string pair=risk+","+list[i]+","+list[j];
                    collisions.TryGetValue(pair,out int n);
                    collisions[pair]=n+1;
                }
            }
        }

        static (bool broken,bool shield,bool echo,int vision,int stake) Step(Expedition e,Hit h,bool pair)
        {
            bool broken=e.TryBreak(h.gate,h.time,pair);
            if(!broken)e.Resolve(h.result,h.tier,false,h.gate,h.delta);
            return (broken,e.Barrier,e.EchoArmed,e.Vision,e.Stake);
        }

        static void Compare(int[] ids, Hit[] hits,int seed,Groups before,Groups after)
        {
            int[] paths=Paths(ids);
            var old=Prior.Expedition.Infinite(seed,paths,ids);
            var current=Expedition.Infinite(seed,paths,ids);
            var a=new StringBuilder();var b=new StringBuilder();
            var ar=new StringBuilder();var br=new StringBuilder();
            for(int i=0;i<hits.Length && hits[i].time<120;i++)
            {
                var h=hits[i];
                bool pair=i+1<hits.Length && hits[i+1].gate.SecondStrike;
                if(old.Hp>0)
                {
                    int serial=old.SkillSerial;
                    bool broken=old.TryBreak(h.gate,h.time,pair);
                    if(!broken)old.Resolve(h.result,h.tier,false,h.gate,h.delta);
                    Append(a,broken,old.Barrier,old.EchoArmed,old.Vision,old.Stake);
                    ar.Append(serial==old.SkillSerial?0:(int)old.FX).Append(';');
                }
                if(current.Hp>0)
                {
                    int serial=current.SkillSerial;
                    var state=Step(current,h,pair);
                    Append(b,state.broken,state.shield,state.echo,state.vision,state.stake);
                    br.Append(serial==current.SkillSerial?0:(int)current.FX).Append(';');
                }
            }
            string name=string.Join("/",ids);
            before.Add(name,a,ar);after.Add(name,b,br);
        }

        static void Append(StringBuilder s,bool broken,bool shield,bool echo,int vision,int stake)
        {
            s.Append(broken?'X':'-').Append(shield?'B':'-').Append(echo?'E':'-')
                .Append(vision).Append('/').Append(stake).Append(';');
        }

        // Replay only the baseline's all-seed exact matches, one risk at a time.
        // Count a gate once even if multiple mechanics differ on it.
        static void Depth(string path,StreamWriter log,int seeds,int firstSeed,SortedSet<string> keys,
            Dictionary<string,int> before,Dictionary<string,int> after)
        {
            using var csv=new StreamWriter(Path.Combine(path,"overlap-depth.csv"));
            csv.WriteLine("risk,first,second,seeds,seedsDifferent,seedsBy36s,minDifferent,meanDifferent,maxDifferent,meanGates");
            int risk=-1,count=0,all=0,earlyAll=0,least=int.MaxValue,sum=0;
            var charts=new Hit[seeds][];
            foreach(string key in keys)
            {
                if(!before.TryGetValue(key,out int n) || n!=seeds)continue;
                string[] parts=key.Split(',');
                int r=int.Parse(parts[0]);
                if(r!=risk)
                {
                    risk=r;
                    for(int j=0;j<seeds;j++)charts[j]=Pattern(risk,firstSeed+j,0,true);
                }
                int[] a=Array.ConvertAll(parts[1].Split('/'),int.Parse);
                int[] b=Array.ConvertAll(parts[2].Split('/'),int.Parse);
                int changed=0,early=0,min=int.MaxValue,total=0,max=0,gates=0;
                for(int j=0;j<seeds;j++)
                {
                    var hits=charts[j];
                    var left=Expedition.Infinite(firstSeed+j,Paths(a),a);
                    var right=Expedition.Infinite(firstSeed+j,Paths(b),b);
                    int diff=0;
                    for(int i=0;i<hits.Length && hits[i].time<120;i++)
                    {
                        var h=hits[i];
                        bool pair=i+1<hits.Length && hits[i+1].gate.SecondStrike;
                        gates++;
                        if(Step(left,h,pair)==Step(right,h,pair))continue;
                        if(diff==0 && h.time<36)early++;
                        diff++;
                    }
                    if(diff>0)changed++;
                    min=Math.Min(min,diff);max=Math.Max(max,diff);total+=diff;
                }
                after.TryGetValue(key,out int equal);
                if(changed!=seeds-equal)throw new Exception($"Inconsistent exact replay {key}");
                csv.WriteLine(FormattableString.Invariant($"{key},{seeds},{changed},{early},{min},{total/(double)seeds:F2},{max},{gates/(double)seeds:F2}"));
                count++;sum+=total;least=Math.Min(least,min);
                if(changed==seeds)all++;
                if(early==seeds)earlyAll++;
            }
            if(count>0)log.WriteLine($"Mode 0 baseline matches {count}, differ on every seed before 36s {earlyAll}, before 120s {all}, differing gates per pair per seed min {least}, mean {sum/(double)(count*seeds):F2}");
        }

        public static void Overlap(string path,int seeds,int firstSeed=4)
        {
            using var log=new StreamWriter(Path.Combine(path,"overlap.txt"));
            using var pairs=new StreamWriter(Path.Combine(path,"overlap-pairs.csv"));
            using var details=new StreamWriter(Path.Combine(path,"overlap-samples.csv"));
            pairs.WriteLine("mode,risk,first,second,equalBefore,equalAfter,seeds,equalBeforeWithFX,equalAfterWithFX");
            details.WriteLine("mode,seed,before,after,beforeWithFX,afterWithFX");
            log.WriteLine($"e3669cb vs current, 120s, 2024 sorted trios, seeds {firstSeed}..{firstSeed+seeds-1}. Same risk, paired synthetic dodges.");
            log.WriteLine("Break/shield/echo/vision/stake traces per gate. FX counted separately. Scores, names, sound excluded.");
            log.WriteLine("Modes: 0 exact, 1 occasional misses, 2 frequent misses. IDs start at zero. Not a test of human perception.");
            foreach(int mode in new[]{0,1,2})
            {
                var before=new Dictionary<string,int>();
                var after=new Dictionary<string,int>();
                var beforeFx=new Dictionary<string,int>();
                var afterFx=new Dictionary<string,int>();
                int prev=0,now=0,prevFx=0,nowFx=0;
                for(int seed=firstSeed;seed<firstSeed+seeds;seed++)
                {
                    int a=0,b=0,ax=0,bx=0,total=0;
                    for(int risk=0;risk<=6;risk++)
                    {
                        var old=new Groups();var current=new Groups();
                        var hits=Pattern(risk,seed,mode,true);
                        for(int i=0;i<22;i++)for(int j=i+1;j<23;j++)for(int k=j+1;k<24;k++)
                        {
                            int[] ids={i,j,k};
                            if(Risk(ids)==risk)Compare(ids,hits,seed,old,current);
                        }
                        old.Collect(before,risk);current.Collect(after,risk);
                        old.Collect(beforeFx,risk,true);current.Collect(afterFx,risk,true);
                        a+=old.States;b+=current.States;ax+=old.Effects;bx+=current.Effects;total+=old.Rows;
                    }
                    if(total!=2024 || (mode==0 && seed==4 && (a!=1859 || ax!=1985)))
                        throw new Exception($"Unexpected reference coverage {total} {a} {ax}");
                    details.WriteLine($"{mode},{seed},{a},{b},{ax},{bx}");
                    prev+=a;now+=b;prevFx+=ax;nowFx+=bx;
                }
                int oldAlways=0,newAlways=0,oldAlwaysFx=0,newAlwaysFx=0,retained=0;
                var keys=new SortedSet<string>(before.Keys,StringComparer.Ordinal);
                keys.UnionWith(after.Keys);
                foreach(string key in keys)
                {
                    before.TryGetValue(key,out int x);
                    after.TryGetValue(key,out int y);
                    beforeFx.TryGetValue(key,out int fx);
                    afterFx.TryGetValue(key,out int fy);
                    if(x==seeds)oldAlways++;
                    if(y==seeds)newAlways++;
                    if(x==seeds && y==seeds)retained++;
                    if(fx==seeds)oldAlwaysFx++;
                    if(fy==seeds)newAlwaysFx++;
                    pairs.WriteLine($"{mode},{key},{x},{y},{seeds},{fx},{fy}");
                }
                log.WriteLine($"Mode {mode} mean over {seeds} seeds, states {prev/(double)seeds:F2} -> {now/(double)seeds:F2}, with FX {prevFx/(double)seeds:F2} -> {nowFx/(double)seeds:F2}, pairs equal in all seeds {oldAlways} -> {newAlways}, retained {retained}, added {newAlways-retained}, with FX {oldAlwaysFx} -> {newAlwaysFx}");
                if(mode==0)Depth(path,log,seeds,firstSeed,keys,before,after);
            }
        }
    }
}
