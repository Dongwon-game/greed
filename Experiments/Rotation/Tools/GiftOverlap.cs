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
                    bool broken=current.TryBreak(h.gate,h.time,pair);
                    if(!broken)current.Resolve(h.result,h.tier,false,h.gate,h.delta);
                    Append(b,broken,current.Barrier,current.EchoArmed,current.Vision,current.Stake);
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

        public static void Overlap(string path,int seeds)
        {
            using var log=new StreamWriter(Path.Combine(path,"overlap.txt"));
            using var pairs=new StreamWriter(Path.Combine(path,"overlap-pairs.csv"));
            using var details=new StreamWriter(Path.Combine(path,"overlap-samples.csv"));
            pairs.WriteLine("mode,risk,first,second,equalBefore,equalAfter,seeds,equalBeforeWithFX,equalAfterWithFX");
            details.WriteLine("mode,seed,before,after,beforeWithFX,afterWithFX");
            log.WriteLine($"eeae716 vs current, 120s, 2024 sorted trios, seeds 4..{seeds+3}. Same risk, paired synthetic dodges.");
            log.WriteLine("Break/shield/echo/vision/stake traces per gate. FX counted separately. Scores, names, sound excluded.");
            log.WriteLine("Modes: 0 exact, 1 occasional misses, 2 frequent misses. IDs start at zero. Not a test of human perception.");
            foreach(int mode in new[]{0,1,2})
            {
                var before=new Dictionary<string,int>();
                var after=new Dictionary<string,int>();
                var beforeFx=new Dictionary<string,int>();
                var afterFx=new Dictionary<string,int>();
                int prev=0,now=0,prevFx=0,nowFx=0;
                for(int seed=4;seed<4+seeds;seed++)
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
                    if(total!=2024 || (mode==0 && seed==4 && (a!=1508 || ax!=1892)))
                        throw new Exception($"Unexpected reference coverage {total} {a} {ax}");
                    details.WriteLine($"{mode},{seed},{a},{b},{ax},{bx}");
                    prev+=a;now+=b;prevFx+=ax;nowFx+=bx;
                }
                int oldAlways=0,newAlways=0,oldAlwaysFx=0,newAlwaysFx=0;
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
                    if(fx==seeds)oldAlwaysFx++;
                    if(fy==seeds)newAlwaysFx++;
                    pairs.WriteLine($"{mode},{key},{x},{y},{seeds},{fx},{fy}");
                }
                log.WriteLine($"Mode {mode} mean over {seeds} seeds, states {prev/(double)seeds:F2} -> {now/(double)seeds:F2}, with FX {prevFx/(double)seeds:F2} -> {nowFx/(double)seeds:F2}, pairs equal in all seeds {oldAlways} -> {newAlways}, with FX {oldAlwaysFx} -> {newAlwaysFx}");
            }
        }
    }
}
