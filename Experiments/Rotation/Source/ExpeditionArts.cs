using System;

namespace GreedChamber
{
    internal sealed partial class Expedition
    {
        // The hand played after a dodge is optional. Each road adds an action,
        // duplicates improve it, and live gift procs strengthen the matching action.
        // A new Expedition always starts empty, even on a retry with the same gift IDs.
        readonly int[] ranks=new int[3], charged=new int[3];
        bool mayPlay,echoArmed;
        int strikes,guardBeads,lastGift=-1;
        public int Level(int path)=>ranks[path];
        public int ArtGift=>lastGift;
        public int Blocks {get;private set;}
        public int BarrierCost=>ranks[0]>1?1:2;
        public int Beads=>guardBeads;
        public bool Barrier {get;private set;}
        public bool Parried {get;private set;}
        public bool EchoArmed=>echoArmed;
        public int EchoPoints {get;private set;}
        public int EchoTotal {get;private set;}
        public int Raids {get;private set;}
        public int RaidTotal {get;private set;}
        public int RaidAward {get;private set;}
        public int Chains {get;private set;}
        public int MaxChain {get;private set;}
        public bool ShieldAvailable=>ranks[0]>Blocks && !Barrier;
        public bool Empowered(int path)=>charged[path]>0;
        public bool CanPlay(int path)=>mayPlay && ranks[path]>0 && (path!=0 || ShieldAvailable);

        void DropArt()
        {
            mayPlay=false;
            echoArmed=false;
            strikes=0;
            guardBeads=0;
        }

        void ChargeArts(int active)
        {
            mayPlay=true;
            charged[0]=charged[1]=charged[2]=0;
            for(int i=0;i<3;i++)
                if((active&(1<<i))!=0)charged[Paths[i]]++;
            if(!echoArmed)return;
            echoArmed=false;
            EchoPoints=20+ranks[1]*14+GiftBonus+(LinkFired?36:0);
            EchoTotal+=EchoPoints;
        }

        public bool UseArt(int path)
        {
            if((uint)path>=3 || !CanPlay(path) || Settled || Hp<=0)return false;
            mayPlay=false;
            RaidAward=0;
            bool chain=EchoPoints>0 && path!=1;
            if(chain)Chains++;
            for(int i=0;i<3;i++)
                if(Paths[i]==path)
                {
                    lastGift=Gifts[i];
                    if((procMask&(1<<i))!=0)break;
                }
            if(path==0)
            {
                guardBeads+=chain?2:1;
                if(guardBeads>=BarrierCost){Barrier=true;guardBeads=0;}
            }
            else if(path==1)echoArmed=true;
            else
            {
                strikes=Math.Min(3,strikes+1);
                MaxChain=Math.Max(strikes,MaxChain);
                Raids++;
                int loot=12+6*ranks[2]+6*strikes+6*charged[2];
                RaidAward=loot*(chain?2:1);
                if(infinite)
                {
                    RaidAward=Math.Min(int.MaxValue-Score,RaidAward*2);
                    Score+=RaidAward;
                }
                else Gold+=RaidAward;
                RaidTotal+=RaidAward;
            }
            return true;
        }
        int procMask;
    }
}
