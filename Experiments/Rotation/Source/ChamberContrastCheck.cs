using System;
using System.Text;
using Result=GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        void ContrastReview(StringBuilder log)
        {
            Expedition Pack(params int[] ids)=>Expedition.Infinite(33,Array.ConvertAll(ids,Expedition.GiftPath),ids);
            var center=new Gate(judge.Sources[0],Face.Floor,2);
            var side=new Gate(judge.Sources[1],Face.Floor,4);
            var late=new Gate(judge.Sources[1],Face.Floor,7);
            var off=new Gate(judge.Sources[1],Face.Floor,4.25f);
            var reply=new Gate(judge.Sources[3],Face.Floor,5.25f,true);
            void Dodge(Expedition e,Gate g)=>e.Resolve(Result.Success,1,false,g);
            void Charge(Expedition e)
            {
                for(int i=0;i<4;i++)Dodge(e,side);
                Require(e.Marked,"charged after four direct dodges");
            }

            var breath=Pack(0,1,2);
            var step=Pack(1,2,6);
            var echo=Pack(0,4,20);
            var counter=Pack(1,4,20);
            foreach(var e in new[]{breath,step,echo,counter})
            {
                for(int i=0;i<3;i++)Dodge(e,side);
                Require(e.Barrier,"shield before center");
                Dodge(e,center);
            }
            Require(breath.Vision==2 && step.Vision==0 && echo.EchoArmed && !counter.EchoArmed,
                "shield overflow kept distinct under echo or preview");
            var edge=Pack(4,9,10);
            var risk=Pack(4,10,12);
            foreach(var e in new[]{edge,risk}){Dodge(e,side);Dodge(e,reply);}
            Require(edge.Vision==3 && risk.Vision==2,"crossing sides previews the third gate");
            var beat=Pack(2,5,7);
            var pulse=Pack(2,5,22);
            foreach(var e in new[]{beat,pulse}){Dodge(e,side);Dodge(e,off);}
            Require(beat.Vision==0 && pulse.Vision>0,"offbeat during an echo");
            var margin=Pack(2,5,16);
            for(int i=0;i<3;i++)Dodge(margin,side);
            Require(margin.Vision==3 && margin.EchoArmed,"three-combo side during echo");
            var marginCenter=Pack(2,5,16);
            for(int i=0;i<3;i++)Dodge(marginCenter,center);
            Require(marginCenter.Vision==2 && marginCenter.EchoArmed,"three-combo center");
            log.AppendLine("PASS shield overflow, reversal, echo on offbeat and three-combo foresight");

            var finale=Pack(4,8,23);
            var needle=Pack(4,10,23);
            var burst=Pack(4,14,23);
            var wager=Pack(4,5,12);
            foreach(var e in new[]{finale,needle,burst,wager})Charge(e);
            Require(finale.WillBreak(late,false) && !finale.WillBreak(center,false) &&
                needle.WillBreak(center,false) && !needle.WillBreak(late,false) &&
                !burst.WillBreak(late,false) && !burst.WillBreak(center,false),"partner selects flame target");
            Require(!wager.WillBreak(side,false) && wager.WillBreak(off,false),"risk prefers offbeat");
            var sun=Pack(5,10,23);
            var dusk=Pack(8,10,23);
            foreach(var e in new[]{sun,dusk})
            {
                Charge(e);
                int before=e.Score;
                Require(e.TryBreak(center,6,false) && !e.EchoArmed && e.Score==before,
                    "no reward on flame destruction");
                Dodge(e,late);
            }
            Require(!sun.EchoArmed && dusk.EchoArmed && dusk.EchoPoints==0,
                "late dodge after flame arms a delayed echo");
            Dodge(dusk,late);
            Require(dusk.EchoPoints>0,"direct dodge earns the late flame echo");
            log.AppendLine("PASS 5/10/23 vs 8/10/23, same break, late echo waits for manual dodge");
            int score=burst.Score;
            Require(burst.TryBreak(off,4.25f,true) && burst.TryBreak(reply,5.25f,false) &&
                burst.Score==score && burst.FireChains==1,"automatic flame pays no pair bonus");
            Charge(burst);
            Require(!burst.WillBreak(off,true) && burst.WillBreak(side,false),"preserve a direct volley");
            Dodge(burst,off);Dodge(burst,reply);
            Require(!burst.EchoArmed && burst.Vision==3 && (burst.FiredGifts&(1<<14))!=0,
                "direct volley extends hawk preview");
            var solo=Pack(14,5,23);
            var ward=Pack(14,5,0);
            foreach(var e in new[]{solo,ward}){Dodge(e,off);Dodge(e,reply);}
            Require(!solo.EchoArmed && solo.Vision==2 && ward.EchoArmed && ward.Barrier && ward.Vision==0,
                "two real dodges, free forecast or ward echo");
            Dodge(ward,side);
            Require(ward.EchoPoints>0 && ward.EchoArmed,"ward leaves a second echo");
            ward.Resolve(Result.Miss,1,false,side);
            Require(!ward.EchoArmed && ward.LastAward==0,"no echo payout on miss");
            log.AppendLine("PASS late, center and direct volley partners, no automatic score, forecast vs ward echo");

            var pot=Pack(17,4,20);
            for(int i=0;i<5;i++)Dodge(pot,side);
            Require(pot.Stake==84 && pot.BankedStake==0,"unsecured wager");
            Dodge(pot,side);
            Require(pot.BankCount==1 && pot.LastBank==96 && pot.Stake==0 && pot.BankedStake==96,"one capped bank");
            pot.Resolve(Result.Good,1,false,center);
            Require(pot.Stake==5 && pot.LastBank==0,"Good deposit");
            pot.Resolve(Result.Miss,1,false,side);
            Require(pot.Stake==0 && pot.LastLost==5 && pot.BankedStake==96,"only open stake at risk");
            log.AppendLine("PASS 84 plus final dodge banks 96 once, lost only next 5");
        }
    }
}
