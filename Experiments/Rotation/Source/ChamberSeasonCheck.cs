using System;
using System.IO;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class ChamberSave
    {
        public static void CheckSeasons(string folder)
        {
            void Assert(bool ok,string message)
            {
                if (!ok) throw new InvalidOperationException("Season: "+message);
            }
            var epoch=SeasonRules.Epoch;
            Assert(SeasonRules.PeriodAt(epoch.AddDays(14).AddTicks(-1))==0 &&
                   SeasonRules.PeriodAt(epoch.AddDays(14))==1 &&
                   SeasonRules.PeriodAt(epoch.AddDays(28))==2,"KST rollover");
            var rules=new SeasonRules(0);
            var four=Directory.CreateDirectory(Path.Combine(folder,"version-four")).FullName;
            var previousSave=new VersionFour { normalBest=420, subtle=false };
            previousSave.slots[0]=new Pack {starter=2,uses=2,gifts=new[]{14,5,13}};
            var previousFile=Path.Combine(four,"greed-chamber-v1.json");
            var encoded=previousSave.Encode();
            File.WriteAllText(previousFile,encoded);
            var imported=new ChamberSave(four,()=>rules);
            Assert(imported.Uses(0)==2 && imported.NormalBest==420 && !imported.Subtle &&
                File.ReadAllText(previousFile)==encoded && imported.SetSubtle(true) &&
                new ChamberSave(four,()=>rules).PreviewGift(0,2)==13,"v4 slot to v5");
            var ids=new[]{4,5,20};
            var dir=Directory.CreateDirectory(Path.Combine(folder,"version-three")).FullName;
            // Seal from 0accf6's synthetic cross-process fixture, before storing the pending pack.
            var golden=new VersionThree { best=42208,subtle=false };
            golden.slots[0]=new Pack { starter=0,uses=2,gifts=new[]{0,0,0} };
            golden.slots[3]=new Pack { starter=0,uses=2,gifts=new[]{9,19,11} };
            golden.last=new Summary { slot=1,seed=93,starter=1,bonus=0,relic=2,gifts=new[]{2,3,2},
                seconds=25.5f,miss=7,effect="체력 −1" };
            string previous=golden.Encode();
            Assert(golden.seal=="4be87f0c2ec36c44b9944d01fdab613c","0accf6 schema");
            string goldenDir=Directory.CreateDirectory(Path.Combine(dir,"golden")).FullName;
            File.WriteAllText(Path.Combine(goldenDir,"greed-chamber-v1.json"),previous);
            var oldBuild=Fixture(goldenDir);
            Assert(oldBuild.Pending && oldBuild.Uses(0)==2 && oldBuild.Restricted(0) &&
                oldBuild.Best==42208 && oldBuild.Store(2) && Fixture(goldenDir).Uses(2)==2,"0accf6 pending");
            var old=new VersionThree { best=3900,normalBest=9500,showResult=true,subtle=false };
            old.slots[0]=new Pack { starter=1,uses=2,gifts=ids };
            old.slots[1]=new Pack { starter=1,uses=2,gifts=new[]{5,5,5} };
            old.slots[3]=new Pack { starter=0,uses=2,gifts=new[]{1,3,5} };
            old.last=new Summary { slot=0,starter=1,bonus=1,relic=2,gifts=ids,hp=6,score=120,retired=true };
            string json=old.Encode();
            string file=Path.Combine(dir,"greed-chamber-v1.json");
            File.WriteAllText(file,json);
            ChamberSave ReadSave()=>new ChamberSave(dir,()=>rules);
            var t=ReadSave();
            Assert(t.HasResult && t.RestoreResult(out _,out _,out _,out _)?.Score==120 &&
                t.Pending && t.NormalBest==9500 && t.Best==3900 && !t.Subtle && t.Total(0)==0 &&
                !t.CanRetry(0) && File.ReadAllText(file)==json && t.ClearResult(),"v3 neutral result");
            t=ReadSave();
            Assert(t.Pending && t.Uses(1)==2 && t.Plan(1).Duplicate && t.Plan(1).Count==3 &&
                t.PreviewGift(1,2)==5 && !t.Restricted(0),"v4 migration");
            var plan=t.Plan(0);
            Assert(t.Take(plan,0,10,-1,2)==null && t.Take(plan,0,10,2,3)==null &&
                t.Take(plan,1,10,2,2)==null && t.Uses(0)==2,"bad setup");
            rules=new SeasonRules(0,new[]{20,4});
            Assert(t.Take(plan,0,10,1,2)==null && t.Restricted(0) && t.Uses(0)==2 &&
                !new SeasonRules(1,new[]{5,20,4}).Allows(ids),"stale or permuted ban");
            var forbidden=new int[Expedition.GiftCount][];
            for(int i=0;i<forbidden.Length;i++) forbidden[i]=new[]{i};
            rules=new SeasonRules(0,forbidden);
            Assert(t.Plan(0).Count==0 && t.Take(t.Plan(0),0,10,1,2)==null && t.Uses(0)==2,"no substitute");
            rules=new SeasonRules(0);
            var shield=t.Take(t.Plan(0),0,10,1,2);
            for(int i=0;i<3;i++)shield.Resolve(Result.Miss,2);
            Assert(shield.ShieldedHit && shield.Hp==shield.MaxHp-2 && shield.Combo==0,"third miss");
            shield.Resolve(Result.Miss,2);
            shield.Resolve(Result.Success,2);
            rules=new SeasonRules(1);
            Assert(shield.Hp==shield.MaxHp-3 && t.FinishInfinite(shield,14,0,true,10) &&
                !t.CanRetry(0) && t.Retry(0,11)==null && t.Uses(0)==1,"bound at entry");
            t=ReadSave();
            Assert(t.RestoreResult(out _,out _,out _,out _)?.Hp==shield.Hp && t.PeriodRecord &&
                t.High(0)==shield.Score && t.High(1)==0 && t.ClearResult(),"shield reload");
            var pulse=t.Take(t.Plan(0),0,11,1,2);
            for(int i=0;i<4;i++)pulse.Resolve(Result.Good,2);
            Assert(pulse.SeasonBonus==0 && pulse.Combo==0,"first four");
            pulse.Resolve(Result.Success,2);
            Assert(pulse.SeasonBonus==12 && pulse.Clean==5,"fifth");
            pulse.Resolve(Result.Good,2);
            Assert(pulse.SeasonBonus==12,"sixth");
            pulse.Resolve(Result.Miss,2);
            Assert(pulse.SeasonBonus==0 && pulse.Clean==0 && pulse.Hp==pulse.MaxHp-1,"reset");
            Assert(t.FinishInfinite(pulse,18,0,true,11) && t.Total(0)==shield.Score+pulse.Score &&
                t.Best==3900 && t.Pending && t.Uses(0)==0 && t.ClearResult(),"sum and all-time");
            var stale=t.Plan(1);
            rules=new SeasonRules(2);
            Assert(t.Take(stale,0,12,1,2)==null && t.Uses(1)==2 && t.Total(1)==0,"new season preview");
            var next=t.Take(t.Plan(1),0,12,1,2);
            next.Resolve(Result.Success,1);
            Assert(t.FinishInfinite(next,3,1,true,12) && t.CanRetry(1),"new season score");
            rules=new SeasonRules(2,new[]{next.Gifts[0],next.Gifts[1]});
            Assert(!t.CanRetry(1) && t.Retry(1,13)==null && t.Uses(1)==1,"restricted retry");
            rules=new SeasonRules(2);
            var retry=t.Retry(1,13);
            Assert(retry!=null && t.FinishInfinite(retry,2,1,true,13) && !t.PeriodRecord,"lower score");
            t=ReadSave();
            Assert(t.Total(0)==shield.Score+pulse.Score && t.Total(1)==next.Score && t.Pending &&
                t.Uses(1)==0 && t.NormalBest==9500 && !t.Subtle,"previous season");
            var max=new State();
            max.Tally(0,int.MaxValue,ids);
            max.Tally(1,int.MaxValue,ids);
            var totals=new ChamberSave(Path.Combine(dir,"max")) { data=max };
            Assert(totals.Total(0)==4294967294L,"64-bit total");
        }
    }

    internal sealed partial class Chamber
    {
        void SeasonReview()
        {
            ChamberSave original=save;
            ChamberSave.CheckSeasons(check);
            var rules=new SeasonRules(0,new[]{20,4});
            save=new ChamberSave(Path.Combine(check,"season-menu"),()=>rules);
            var build=Expedition.Infinite(7,new[]{2,2,2},new[]{4,5,20});
            build.StartGift(1);
            Require(save.Offer(build) && save.Store(0),"season fixture");
            Prepare(0);
            Require(plan.Replaced && plan.Count==3 && plan.Gift(0,2)!=20,"replacement");
            Choose(3);
            Require(alternative==1 && save.Uses(0)==2,"browse");
            Capture("season-replace");
            Back();
            Prepare(0);
            rules=new SeasonRules(1);
            Choose(0);
            Require(page==Page.Prep && !plan.Replaced && periodChanged && save.Uses(0)==2 && menuLock>=.35f,"reconfirm");
            menuLock=0;
            Choose(0);
            Require(Playing && run.Period==1 && run.Gifts[2]==20 && save.Uses(0)==1,"entry");
            Auto(15,2);
            Require(run.Clean>=5 && run.SeasonBonus==12,"pulse play");
            Capture("season-pulse");
            Finish(false);
            Capture("season-result");
            save=original;
            Home();
            File.WriteAllText(Path.Combine(check,"seasons.txt"),"PASS v3-v4, bans, recovery, UI, rollover, totals, retry, shield, pulse");
        }
    }
}
