using System;
using System.Collections;
using System.IO;
using System.Text;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        IEnumerable WorkshopReview()
        {
            var original=save;
            var log=new StringBuilder();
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
                // Same miss, same offbeat pair, same side gesture, same shot.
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
                    Tick(gates[2].Center+Trial.Beat,grabKey);
                    Require(run.Casts==1 && run.Miss==1 && run.Exact==2 && run.Marked && (run.FX&PowerFX.Dash)!=0 &&
                        ((run.FX&PowerFX.Flame)!=0)==(i==0) && (run.Beads>0 || run.Barrier)==(i==1) &&
                        (run.Stake>0)==(i==2) && (run.Amplified>0)==(i==3) && (run.HitsRecovered>0)==(i==4),
                        "same dash different third gift "+i);
                    log.AppendLine($"Same inputs {WorkshopName}: {run.FX}, guard {run.Beads}, stake {run.Stake}, boost {run.Amplified}, healed {run.HitsRecovered}");
                    Tick(clock+.14f,Key.None);
                    DrawWorld();
                    yield return null;
                    Capture("same-dash-"+(i+1));
                    if(i==0)
                    {
                        Tick(clock+.52f,Key.None);DrawWorld();
                        yield return null;Capture("fire-follow");
                    }
                    Tick(gates[3].Warning,Grab(gates[3].Answer,gates[3].Side));
                    Require(next==4 && run.BrokenByHand==1 && run.Exact==2 && run.Miss==1,"aimed shot "+i);
                    Require(run.Marked==(i==3),"only an offbeat battery reloads the shot");
                    Pause(true);
                    SelectRow(1);
                }
                Course baseline=null;
                int gestureMask=0;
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
                    var first=chart.Gates[0];
                    int hand=Expedition.Gesture(Trials[i].c);
                    gestureMask|=1<<hand;
                    Tick(first.Center,first.Answer,first.Answer);
                    Require(artOpen,"first call opens a skill");
                    Key tap=hand==1?first.Answer:hand==2?grabKey:Key.None;
                    Tick(first.Center+Trial.Beat,tap,hand==0?first.Answer:Key.None);
                    Require(run.Casts==1 && (run.FiredGifts&(1<<Trials[i].c))!=0,"third gift fired "+i);
                    log.AppendLine($"{i+1} {WorkshopName}: risk {run.Risk}, calls {calls}, pairs {pairs}, offbeat {off}, gesture {hand}, effect {run.FX}");
                    Tick(clock+.11f,Key.None);
                    DrawWorld();
                    yield return null;
                    if(i==0 || i==5 || i==6 || i==7)Capture("workshop-"+(i+1));
                    Auto(WorkshopSeconds+.1f,0);
                    Require(page==Page.Result && workshop && passed && next==calls && run.Miss==0,"sample completion "+i);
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
                Require(gestureMask==7,"hold repeat and cross available");
                log.AppendLine("PASS 24 selectable, 8 presets, fixed chart, custom start, retry, pause exit, loss, clear, pending and slot unchanged");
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
