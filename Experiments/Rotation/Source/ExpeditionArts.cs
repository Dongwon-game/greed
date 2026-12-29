using System;
using Key = GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    [Flags] internal enum PowerFX
    {
        None=0, Dash=1, Sun=2, Flame=4, Ward=8, Counter=16, Echo=32,
        Gold=64, Sight=128, Pulse=256, Heal=512
    }

    internal sealed partial class Expedition
    {
        // The save ID, never the road index, owns the gesture. Gifts on the
        // same gesture play together. A catalyst may listen to other gestures.
        const int Hold=0, RepeatTap=1, Cross=2;
        static readonly (int gesture,string verb,string hint)[] Skills={
            (Hold,"숨결","방패 충전 · 돌진도 충전"),
            (Hold,"반격","방패 파손 시 다음 함정 반격"),
            (RepeatTap,"잔상","다음 회피 복제 · 실수 1회 보호"),
            (Hold,"쌍울림","다음 두 회피에 잔상"),
            (Cross,"조준","약점 노출 · 정확이면 장전"),
            (RepeatTap,"태양","정확과 돌진으로 태양탄 충전"),
            (RepeatTap,"유영","정확 뒤 방패와 잔상 충전"),
            (RepeatTap,"연쇄","연속 재입력으로 장전"),
            (Hold,"처형","방 후반 즉시 장전"),
            (Cross,"측돌","측면 회피 뒤 돌진과 정찰"),
            (Hold,"관통","60ms 안이면 즉시 장전"),
            (RepeatTap,"채굴","세 번 채굴해 황금 회수"),
            (Cross,"과열","위험 돌진 · 연속 시 장전"),
            (Hold,"회복","부상 후 정확이면 체력 회복"),
            (Cross,"돌파","돌진 충전 · 연타 뒤 즉시 장전"),
            (Hold,"구원","반피 이하 즉시 방패"),
            (RepeatTap,"반전","Good 뒤 방패와 잔상"),
            (Cross,"베팅","판돈 누적 · 꾹 눌러 회수"),
            (Hold,"정박","정박이면 방패와 박자 저장"),
            (RepeatTap,"물결","박자가 바뀌면 잔상 두 번"),
            (Hold,"예지","중앙 뒤 세 함정까지 예고"),
            (Cross,"반향","다음 기술을 한 번 더 증폭"),
            (RepeatTap,"엇박","엇박 증폭 · 사격 후 한 발 재장전"),
            (RepeatTap,"불꽃","연타 첫 함정 사격 시 둘 다 파괴")
        };
        static readonly string[] Inputs={"꾹","같은 키","옆 키"};
        public static string SkillHint(int id)=>(uint)id<GiftCount?Inputs[Skills[id].gesture]+" · "+Skills[id].hint:"";
        public static int Gesture(int id)=>Skills[id].gesture;
        public static string SkillLabel(int id)=>Inputs[Gesture(id)]+" "+Skills[id].verb;
        public bool Owns(int id)=>(owned&(1<<id))!=0;
        int owned,actions,shieldLimit;
        void EquipSkill(int id)
        {
            if(Owns(id))return;
            owned|=1<<id;
            actions|=1<<Gesture(id);
            if(id==0 || id==1 || id==2 || id==6 || id==15 || id==16 || id==18)
                shieldLimit=Math.Min(3,shieldLimit+1);
        }

        bool mayPlay,perfect,onSide,syncopated,switched,paired,late,needle;
        int guardBeads,echoes,repeatChain,heat,ore,power,boost,clutch;
        int lastHand=-1,bullet,echoSource;
        public int ArtGift {get;private set;}=-1;
        public int FiredGifts {get;private set;}
        public PowerFX FX {get;private set;}
        public int Blocks {get;private set;}
        public int Beads=>guardBeads;
        public bool Barrier {get;private set;}
        public bool Parried {get;private set;}
        public bool EchoArmed=>echoes>0;
        public int EchoPoints {get;private set;}
        public int EchoTotal {get;private set;}
        public int Raids {get;private set;}
        public int RaidTotal {get;private set;}
        public int RaidAward {get;private set;}
        public int Chains {get;private set;}
        public int Casts {get;private set;}
        public int Shatters {get;private set;}
        public int HitsRecovered {get;internal set;}
        public int Stake {get;private set;}
        public int Vision {get;private set;}
        public int Power=>power;
        public int Amplified=>boost;
        public bool Marked=>bullet!=0;
        public bool CounterReady {get;private set;}
        public int BrokenByHand {get;private set;}
        public int FireChains {get;private set;}
        public bool FirePending {get;private set;}
        public int SkillSerial {get;private set;}
        public string ActionName {get;private set;}="";
        public bool Offers(int hand)=>(uint)hand<3 && ((actions&(1<<hand))!=0 || hand==Hold && Stake>0);
        public bool CanPlay(int hand)=>mayPlay && Offers(hand) && !Settled && Hp>0;
        public string ActionLabel(int hand)
        {
            if(hand==Hold && Stake>0)return "회수";
            string name="";
            for(int i=0;i<3;i++)
            {
                int id=Gifts[i];
                if(id<0 || Gesture(id)!=hand)continue;
                name+=(name==""?"":"+")+Skills[id].verb;
            }
            return name;
        }

        void DropArt()
        {
            mayPlay=false;
            guardBeads=echoes=boost=Stake=heat=ore=repeatChain=Vision=0;
            lastHand=-1;
            power=bullet=0;
            CounterReady=false;
            if(!Parried)return;
            CounterReady=Owns(1);
            if(CounterReady)bullet=2;
            Signal(CounterReady?1:clutch,PowerFX.Ward|(CounterReady?PowerFX.Counter:PowerFX.None),
                CounterReady?"방패 반격":"방패 방어");
        }

        void ChargeArts(bool exact,Gate gate,float offset)
        {
            mayPlay=true;
            perfect=exact;
            needle=exact && Math.Abs(offset)<=.06001f;
            paired=gate.SecondStrike;
            syncopated=Offbeat(gate);
            switched=previousOffbeat.HasValue && previousOffbeat.Value!=syncopated;
            onSide=gate.Answer!=Key.Center;
            late=gate.Center%Trial.Passage>=Trial.Passage/2;
            if(Vision>0)Vision--;
            if(!EchoArmed)return;
            echoes--;
            EchoPoints=18;
            EchoTotal+=EchoPoints;
            Signal(echoSource,PowerFX.Echo,"잔상 회피");
        }

        void Signal(int id,PowerFX flags,string name)
        {
            SkillSerial++;
            ArtGift=id;
            FiredGifts=1<<id;
            FX=flags;
            ActionName=name;
        }
        void Join(int id,PowerFX flags)
        {
            FiredGifts|=1<<id;
            FX|=flags;
        }
        void Pay(int value)
        {
            if(value<=0)return;
            RaidAward=infinite?Math.Min(int.MaxValue-Score,value*2):value;
            if(infinite)Score+=RaidAward;
            else Gold+=RaidAward;
            RaidTotal+=RaidAward;
        }

        // Gate packets are consumed once. A shatter never calls Resolve, never
        // fabricates a perfect, and cannot itself feed another attack or link.
        float lastBroken=float.NegativeInfinity;
        public bool BreakDevice(Gate gate,bool shot,float absoluteBeat,bool pairedTarget=false)
        {
            if(!Marked || gate.SecondStrike || shot==CounterReady || Settled || Hp==0 ||
                absoluteBeat<=lastBroken || FirePending)return false;
            lastBroken=absoluteBeat;
            int id=bullet-1;
            Shatters++;
            bullet=0;
            CounterReady=mayPlay=false;
            RaidAward=0;
            Signal(id,shot?PowerFX.Sun|PowerFX.Dash:PowerFX.Ward|PowerFX.Counter,shot?"파괴 사격":"방패 반격");
            if(shot)
            {
                BrokenByHand++;
                if(Owns(23))
                {
                    Join(23,PowerFX.Flame);
                    FirePending=pairedTarget;
                }
                // A single deliberate shot replaces a dodge, including its
                // forgone combo/loot income. Never pay a second time on fire.
                if(Owns(22) && boost>0)
                {
                    Join(22,PowerFX.Pulse);
                    boost=0;
                    bullet=23;
                    ActionName+=" 재장전";
                }
                Pay((infinite?123+2*Risk:172+6*Risk)+(FirePending?(infinite?109:147):0));
            }
            return true;
        }

        public bool FinishFire(Gate gate)
        {
            if(!FirePending || !gate.SecondStrike || Settled || Hp==0)return false;
            FirePending=false;
            FireChains++;
            Shatters++;
            return true;
        }

        // Build one bounded packet from the hand, then apply catalysts once.
        // The masks, caps and sums are independent of the order of the slots.
        public bool UseArt(int hand)
        {
            if(!CanPlay(hand))return false;
            mayPlay=false;
            Casts++;
            RaidAward=0;
            int mask=0;
            for(int i=0;i<3;i++)
            {
                int id=Gifts[i];
                if(id>=0 && Gesture(id)==hand)mask|=1<<id;
            }
            bool Held(int id)=>(mask&(1<<id))!=0;
            bool cash=hand==Hold && Stake>0;
            int lead=0;
            if(mask==0)lead=17;
            else while(!Held(lead))lead++;
            Signal(lead,PowerFX.None,ActionLabel(hand));
            FiredGifts=mask;
            bool dash=Held(14)||Held(12)||Held(9);
            bool attack=dash||Held(4)||Held(5)||Held(8)||Held(10)||Held(23);
            int gain=boost;
            boost=0;
            int ward=0,fire=0,loot=0,ghost=0,sight=0;
            repeatChain=hand==RepeatTap?repeatChain+1:0;
            heat=hand==Cross?Math.Min(3,heat+1):0;
            if(hand==Cross)Raids++;
            if(dash)FX|=PowerFX.Dash;
            if(Owns(0) && (hand==Hold || dash)){Join(0,PowerFX.Ward);ward++;}
            if(Held(1)){ward++;FX|=PowerFX.Counter;}
            if(Held(2)){ghost=1;ward++;}
            if(Held(3))ghost=2;
            if(Held(4)){sight=2;fire+=perfect?4:1;}
            if(Owns(5) && (hand==RepeatTap || dash))
            {
                Join(5,PowerFX.Sun);
                fire+=perfect?2:1;
            }
            if(Held(6)){FX|=PowerFX.Pulse;if(perfect){ward++;ghost=Math.Max(1,ghost);}}
            if(Held(7)){ghost=Math.Max(1,ghost);fire+=repeatChain>=2?3:1;}
            if(Held(8)){fire+=late?4:1;sight=Math.Max(sight,1);}
            if(Held(9)){sight=Math.Max(sight,onSide?2:1);fire+=onSide?2:1;}
            if(Held(10)){fire+=needle?4:1;FX|=PowerFX.Sight;}
            if(Held(11))
            {
                ore++;
                FX|=PowerFX.Gold;
                if(ore==3){ore=0;loot+=64;gain++;}
                else ActionName+=" "+ore+"/3";
            }
            if(Held(12)){fire+=heat;loot+=Math.Min(12,Risk*2)*heat;FX|=PowerFX.Gold;}
            if(Owns(13) && (hand==Hold || dash))
            {
                Join(13,PowerFX.Heal);
                if(perfect && Hp<MaxHp && HitsRecovered<2)
                {
                    Hp++;HitsRecovered++;ActionName+=" 체력 +1";
                }
                else sight=Math.Max(1,sight);
            }
            if(Held(14))fire+=paired?4:2;
            if(Held(15)){ward+=2*Hp<=MaxHp?2:1;sight=Math.Max(1,sight);}
            if(Held(16)){ghost=Math.Max(1,ghost);ward+=perfect?0:2;}
            if(cash)
            {
                Join(17,PowerFX.Gold);
                loot+=Stake;Stake=0;
            }
            else if(Owns(17) && (hand==Cross || attack))
            {
                Join(17,PowerFX.Gold);
                Stake=Math.Min(144,Stake+24+Math.Min(24,Stake/2));
                ActionName+=" 베팅";
            }
            if(Held(18)){ward++;FX|=PowerFX.Pulse;if(!syncopated)boost=1;}
            if(Held(19)){ghost=switched?2:Math.Max(1,ghost);FX|=PowerFX.Pulse;if(switched)gain++;}
            if(Held(20))sight=onSide?Math.Max(1,sight):3;
            if(Held(21)){boost=2;FX|=PowerFX.Echo;}
            if(Owns(22) && (hand==RepeatTap || syncopated))
            {
                Join(22,PowerFX.Pulse);
                if(syncopated){fire+=2;boost=Math.Max(boost,1);}
                else ghost=Math.Max(1,ghost);
            }
            if(Owns(23) && attack)
            {
                Join(23,PowerFX.Flame);
                fire+=hand==RepeatTap?2:1;
                loot+=8;
            }
            if(ward>0)
            {
                FX|=PowerFX.Ward;
                if(!Barrier && Blocks<shieldLimit)
                {
                    guardBeads+=ward+(EchoPoints>0?1:0)+gain;
                    if(guardBeads>=2){guardBeads=0;Barrier=true;clutch=lead;}
                }
                else sight=Math.Max(1,sight);
            }
            if(ghost>0)
            {
                echoes=Math.Min(2,Math.Max(echoes,ghost+gain));
                echoSource=lead;
                FX|=PowerFX.Echo;
            }
            if(sight>0){Vision=Math.Max(Vision,Math.Min(3,sight+gain));FX|=PowerFX.Sight;}
            if(fire>0)
            {
                FX|=PowerFX.Sun;
                if(!Marked && (power=Math.Min(4,power+fire+gain))>=4)
                {
                    bullet=lead+1;
                    power=0;
                    ActionName+=" 장전";
                }
            }
            bool linked=(FiredGifts&(FiredGifts-1))!=0 || gain>0 || (EchoPoints>0 && lastHand!=hand);
            if(linked)Chains++;
            lastHand=hand;
            int baseLoot=hand==Cross?12:8;
            Pay(Math.Min(224,baseLoot+loot+(linked?6:0)+gain*5));
            return true;
        }
    }
}
