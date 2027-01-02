using System;
using System.Collections;
using System.IO;
using System.Text;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        static void VerifyPatrons(StringBuilder log)
        {
            var singles=new int[5];var triples=new int[5];
            Require(Expedition.PatronOf(-1,-1,-1)==Divinity.None,"unadorned runner");
            for(int a=0;a<Expedition.GiftCount;a++)
            {
                var god=Expedition.Affinity(a);
                Require(god!=Divinity.None && Expedition.PatronOf(a,-1,-1)==god,"first seal");
                singles[(int)god]++;
                for(int b=a+1;b<Expedition.GiftCount;b++)
                {
                    var second=Expedition.Affinity(b);
                    Require(Expedition.PatronOf(a,b,-1)==(god==second?god:Divinity.None),"second seal");
                    for(int c=b+1;c<Expedition.GiftCount;c++)
                    {
                        var third=Expedition.Affinity(c);
                        var p=Expedition.PatronOf(a,b,c);
                        Require(p!=Divinity.None && Expedition.PatronOf(b,a,c)==p && Expedition.PatronOf(c,b,a)==p &&
                            Expedition.PatronOf(b,c,a)==p && Expedition.PatronOf(a,c,b)==p && Expedition.PatronOf(c,a,b)==p,
                            "patron invariant under reorder");
                        int matches=(god==p?1:0)+(second==p?1:0)+(third==p?1:0);
                        Require(god!=second && god!=third && second!=third?matches==0:matches>=2,"majority or hidden fourth seal");
                        triples[(int)p]++;
                    }
                }
            }
            for(int j=1;j<=4;j++)
            {
                Require(singles[j]==6 && triples[j]==506,"balanced seals");
                log.AppendLine($"{(Divinity)j}: {singles[j]} gifts, {triples[j]} unordered trios, six permutations each");
            }
        }
        IEnumerable WorkshopReview()
        {
            var original=save;
            var log=new StringBuilder();
            VerifyPatrons(log);
            try
            {
                var rules=new SeasonRules(0);
                string dir=Path.Combine(check,"workshop-save");
                save=new ChamberSave(dir,()=>rules);
                Home();
                rememberedRow=-1;
                MoveFocus(1);
                Require(!HasSlot && FocusedRow==2,"workshop available before a clear");
                SelectRow(FocusedRow);
                Require(page==Page.Workshop && FocusedRow==0,"workshop keyboard entry");
                Capture("workshop");
                SelectRow(3);
                Require(page==Page.Swap && FocusedRow==SwapRow(23) && !RowEnabled(SwapRow(14)) &&
                    !RowEnabled(SwapRow(5)),"no duplicate gifts");
                Capture("workshop-swap");
                SelectRow(SwapRow(14));
                Require(page==Page.Swap && MatchesTrial(0),"reject duplicate");
                SelectRow(9);
                Require(page==Page.Workshop && FocusedRow==3 && MatchesTrial(0),"cancel swap");
                for(int id=0;id<Expedition.GiftCount;id++)
                {
                    int index=Array.IndexOf(workshopGifts,id);
                    int target=index<0?id%3:index;
                    SelectRow(1+target);
                    SelectRow(SwapRow(id));
                    Require(page==Page.Workshop && workshopGifts[target]==id && FocusedRow==0,"all gift swaps "+id);
                }
                SelectRow(0);
                Auto(2,0);
                Require(Playing && workshop && run.Exact==1 && SeasonPlan.Same(workshopGifts,run.Gifts),"custom departure");
                Pause(true);
                SelectRow(1);
                Require(page==Page.Workshop && !workshop && !save.Pending && !save.HasResult,"free pause exit");
                SelectRow(9);
                Require(page==Page.Home && !HasSlot,"free exit");

                var stored=Expedition.Infinite(912,new[]{0,1,2},new[]{0,2,4});
                stored.StartGift(1);
                Require(save.Offer(stored) && save.Store(1) && save.Offer(stored),"protect pending and stored gifts");
                string path=Path.Combine(dir,"greed-chamber-v1.json");
                string originalBytes=File.ReadAllText(path);
                SelectRow(2);
                // Same miss and same two taps, no other input.
                // Only the last slot changes. The injury also tests recovery.
                for(int i=0;i<5;i++)
                {
                    SelectRow(10+i);
                    SelectRow(0);
                    var gates=chart.Gates;
                    Require(gates[2].SecondStrike && Expedition.Offbeat(gates[2]),"comparison offbeat pair");
                    Tick(gates[0].Deadline+.02f,Key.None);
                    Tick(gates[1].Center,gates[1].Answer);
                    Tick(gates[2].Center,gates[2].Answer);

                    Require(run.Casts>=1 && run.Miss==1 && run.Exact==2 && (run.FX&PowerFX.Dash)!=0 &&
                        ((run.FX&PowerFX.Flame)!=0)==(i==0) && (run.Beads>0 || run.Barrier)==(i==1) &&
                        (run.Stake>0)==(i==2) && (run.Amplified>0)==(i==3) && (run.HitsRecovered>0)==(i==4),
                        "same dash different third gift "+i);
                    if(i==3)Require(run.Vision>=2,"amplified dash foresight");
                    log.AppendLine($"Same inputs {WorkshopName}: {run.FX}, shield {run.Barrier}, charge {run.Beads}, stake {run.Stake}, vision {run.Vision}, boost {run.Amplified}, healed {run.HitsRecovered}");
                    Tick(clock+.14f,Key.None);
                    DrawWorld();
                    yield return null;
                    Capture("same-dash-"+(i+1));
                    if(i==0)
                    {
                        Tick(clock+.52f,Key.None);DrawWorld();
                        yield return null;Capture("fire-follow");
                    }
                    Tick(gates[3].Center,gates[3].Answer);
                    Require(next==4 && run.Exact==3,"single dodge");
                    Pause(true);
                    SelectRow(1);
                }
                Course baseline=null;
                var workload=new System.Collections.Generic.HashSet<int>();

                for(int i=0;i<Trials.Length;i++)
                {
                    SelectRow(10+i);
                    Require(MatchesTrial(i) && FocusedRow==0,"preset "+i);
                    SelectRow(FocusedRow);
                    Require(workshop && Playing && seed==WorkshopSeed && run.Risk==3 && run.Period<0 &&
                        run.Casts==0 && !run.Barrier && !run.Marked && SeasonPlan.Same(workshopGifts,run.Gifts),"new sample "+i);
                    if(baseline==null)baseline=chart;
                    int calls=0,devices=0,pairs=0,off=0;
                    foreach(var g in chart.Gates)
                    {
                        if(g.Center>=WorkshopSeconds)break;
                        var reference=baseline.Gates[calls];
                        Require(reference.Center==g.Center && reference.Answer==g.Answer && reference.Side==g.Side &&
                            reference.SecondStrike==g.SecondStrike && chart.Difficulty[calls]==baseline.Difficulty[calls],
                            "sample must not reroll the room");
                        calls++;
                        devices|=1<<(int)g.Side;
                        if(g.SecondStrike)pairs++;
                        if(Expedition.Offbeat(g))off++;
                    }
                    Require(devices==15 && pairs>=3 && off>0,"mixed sample "+devices+" "+pairs+" "+off);
                    if(i<4)
                    {
                        Require(run.GiftStage==3 && run.God==new[]{Divinity.Horus,Divinity.Anubis,Divinity.Ra,Divinity.Khepri}[i],"awakening "+i);
                        Auto(.9f,0);
                        yield return null;
                        Capture("awake-"+run.God);
                    }
                    Auto(chart.Gates[2].Center+.13f,0);
                    Require(run.Casts>0 && run.Exact==3,"automatic opener");
                    DrawWorld();
                    yield return null;
                    Capture("workshop-"+(i+1));
                    Auto(WorkshopSeconds+.1f,0);
                    Require(page==Page.Result && workshop && passed && next==calls && run.Miss==0 &&
                        run.Exact+run.Shatters==calls && run.Casts<=run.Exact,"sample completion "+i);
                    log.AppendLine($"{i+1} {WorkshopName} hits={run.Exact} broken={run.Shatters} flame={run.FireChains} bank={run.BankedStake} echo={run.EchoTotal}");
                    if(i==0)Require(run.FireChains>0,"fire combo");
                    if(i==5)Require(run.Shatters>0 && run.Barrier,"full health counter");
                    if(i==6)Require(run.EchoTotal>0 && run.FireChains==0,"rhythm echo");
                    if(i==7)Require(run.BankedStake>0 && run.Shatters==0,"automatic bank without attack");
                    if(i==0 || i>=5)workload.Add(run.Exact);
                    if(i==0)
                    {
                        Capture("workshop-result");
                        SelectRow(0);
                        Require(workshop && Playing && run.Casts==0 && clock==0 && run.Hp==run.MaxHp,"clean replay");
                        while(Playing && clock<WorkshopSeconds)Tick(clock+.1f,Key.None);
                        Require(page==Page.Result && !passed && run.Hp==0,"sample loss");
                        SelectRow(9);
                        Require(page==Page.Home && !workshop,"sample back");
                        SelectRow(2);
                    }
                    else SelectRow(1);
                    Require(page==Page.Workshop && save.Pending && save.Uses(1)==2 && !save.HasResult &&
                        File.ReadAllText(path)==originalBytes,"sample must not touch the save");
                }

                Require(workload.Count==4,"different input load on fixed road");
                log.AppendLine("PASS 24 selectable, 8 presets, fixed chart, different input counts, custom start, retry, pause exit, loss, clear, pending and slot unchanged");
                File.WriteAllText(Path.Combine(check,"workshop.txt"),log.ToString());
            }
            finally
            {
                rememberedRow=-1;
                workshopGifts[0]=14;workshopGifts[1]=5;workshopGifts[2]=23;
                save=original;
                Home();
            }
        }
    }
}
