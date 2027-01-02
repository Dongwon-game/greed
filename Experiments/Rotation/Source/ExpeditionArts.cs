using System;
using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    [Flags] internal enum PowerFX
    {
        None=0, Dash=1, Sun=2, Flame=4, Ward=8, Counter=16, Echo=32,
        Gold=64, Sight=128, Pulse=256, Heal=512
    }

    internal sealed partial class Expedition
    {
        // Stable IDs are shared with saved loadouts, the band and season rules.
        static readonly string[] Skills={
            "첫 충전 두 칸 · 방패 중 중앙 잔상","방패가 깨지거나 넘치면 반격",
            "회피 뒤 잔상 · Good은 방패도","방향 전환 시 잔상 · 겹치면 방패 충전",
            "정확 회피로 예지 · 좌우는 두 칸","정확 회피와 돌진으로 태양 폭발",
            "연속 정확 회피로 방패와 잔상","정확 세 번마다 잔상과 관통",
            "후반 돌진·불꽃 파괴 뒤 회피에 잔상","측면 돌진 · 좌우 반전 시 세 칸 예지",
            "정밀 회피로 충전 · 중앙 우선 파괴","정확 세 번에 황금과 다음 길 예고",
            "위험 돌진 · 연타와 엇박 우선 파괴","부상 후 정확 회피·돌진으로 회복",
            "두 타 회피 시 돌진 · 예지 또는 잔상","방 후반·반피에 방패와 예지",
            "Good은 방패 · 3콤보에 잔상과 예지","회피로 판돈 축적 · 피격 시 손실",
            "정박으로 방패와 다음 기술 강화","박자 전환 시 공명과 두 칸 예지",
            "중앙 회피로 다음 세 함정 예지","같은 박자 연속 회피로 잔상 증폭",
            "엇박에 기술 강화 · 잔상 중 예지 두 칸","불꽃 폭발로 연속 함정까지 파괴"
        };
        public static string SkillHint(int id)=>(uint)id<GiftCount?Skills[id]:"";
        int owned,shieldLimit,guardSource,echoSource,boostSource,attackSource;
        int guard,echoes,power,boost,cleanDodges,sinceBreak,ore,salvage;
        bool loaded,brokenOpener,leaveVolley;
        float lastBroken=float.NegativeInfinity;
        public bool Owns(int id)=>(uint)id<GiftCount && (owned&(1<<id))!=0;
        void EquipSkill(int id)
        {
            if(Owns(id))return;
            owned|=1<<id;
            if(id==0||id==1||id==2||id==6||id==15||id==16||id==18)
                shieldLimit=Math.Min(3,shieldLimit+1);
        }

        public int ArtGift {get;private set;}=-1;
        public int FiredGifts {get;private set;}
        public PowerFX FX {get;private set;}
        public int SkillSerial {get;private set;}
        public string ActionName {get;private set;}="";
        public bool LastOffbeat {get;private set;}
        public int Blocks {get;private set;}
        public int Beads=>guard;
        public bool Barrier {get;private set;}
        public bool Parried {get;private set;}
        public bool EchoArmed=>echoes>0;
        public int EchoPoints {get;private set;}
        public int EchoTotal {get;private set;}
        public int RaidTotal {get;private set;}
        public int SkillAward {get;private set;}
        public int Chains {get;private set;}
        public int Casts {get;private set;}
        public int Shatters {get;private set;}
        public int BrokenOpeners {get;private set;}
        public int HitsRecovered {get;internal set;}
        public int Stake {get;private set;}
        public int LastBank {get;private set;}
        public int LastLost {get;private set;}
        public int BankedStake {get;private set;}
        public int LostStake {get;private set;}
        public int BankCount {get;private set;}
        public int Vision {get;private set;}
        public int Power=>power;
        public int Amplified=>boost;
        public bool Marked=>loaded || CounterReady;
        public bool CounterReady {get;private set;}
        public int FireChains {get;private set;}
        public bool FirePending {get;private set;}

        void Join(int id,PowerFX flags)
        {
            if(FiredGifts==0)ArtGift=id;
            FiredGifts|=1<<id;
            FX|=flags;
        }
        void BeginEvent()
        {
            LastBank=LastLost=SkillAward=EchoPoints=0;
            FiredGifts=0;
            LastOffbeat=false;
            FX=PowerFX.None;
            ActionName="";
        }

        int SecureStake()
        {
            if(Stake==0)return 0;
            LastBank=Stake;
            BankedStake+=Stake;
            BankCount++;
            Stake=0;
            return LastBank;
        }

        void LostRhythm()
        {
            guard=echoes=power=cleanDodges=ore=boost=salvage=0;
            loaded=CounterReady=FirePending=false;
            Vision=0;
            if(!Parried)
            {
                LastLost=Stake;
                LostStake+=Stake;
                Stake=0;
                return;
            }
            CounterReady=Owns(1);
            Join(guardSource,PowerFX.Ward);
            if(CounterReady)Join(1,PowerFX.Counter);
            ActionName=CounterReady?"방패 반격":"방패 방어";
            SkillSerial++;
        }

        // The call and its telegraph read the very same predicate. A charged
        // flame waits briefly for a volley, never replacing its second hit alone.
        public bool WillBreak(Gate gate,bool pairedTarget)
        {
            if(Settled || Hp<=0)return false;
            if(gate.SecondStrike)return FirePending;
            if(CounterReady)return true;
            if(!loaded)return false;
            if(sinceBreak>=6)return true;
            // The mark and the actual strike share a target. Wait at most
            // two further dodges. Flame can spend the charge on its partner's
            // preferred single. After a double burn, save one volley for a
            // direct breakthrough before aiming at another opener.
            bool late=gate.Center%Trial.Passage>=Trial.Passage/2;
            if(Owns(23))
            {
                if(Owns(14) && leaveVolley)return !pairedTarget;
                return pairedTarget || Owns(8) && late || Owns(10) && gate.Answer==Key.Center;
            }
            if(Owns(14) && pairedTarget)return false;
            if(Owns(12))
            {
                if(pairedTarget || Offbeat(gate))return true;
                if(!Owns(10) && !Owns(8) && !Owns(9))return false;
            }
            if(Owns(8) && !late)return false;
            if(Owns(10) && gate.Answer!=Key.Center)return false;
            if(Owns(9) && !Owns(10) && gate.Answer==Key.Center)return false;
            return true;
        }

        public bool TryBreak(Gate gate,float absoluteTime,bool pairedTarget)
        {
            if(!WillBreak(gate,pairedTarget) || absoluteTime<=lastBroken)return false;
            lastBroken=absoluteTime;
            brokenOpener=pairedTarget;
            Shatters++;
            if(pairedTarget)BrokenOpeners++;
            bool tail=FirePending;
            bool counter=CounterReady;
            loaded=CounterReady=false;
            sinceBreak=power=0;
            FirePending=!counter && !tail && Owns(23) && pairedTarget;
            // Debris is collectible only by the next *real* dodge. A missed
            // attempt loses it. No points, synthetic grades or combo on clears.
            if(!counter || Barrier)
            {
                if(counter)attackSource=1;
                salvage=Math.Min(2,salvage+1);
            }
            if(tail){FireChains++;leaveVolley=Owns(14);return true;}
            BeginEvent();
            if(counter)Join(1,PowerFX.Counter|PowerFX.Ward);
            else
            {
                Join(attackSource,PowerFX.Sun);
                if(Owns(23))Join(23,PowerFX.Flame);
            }
            ActionName=counter?"반격":FirePending?"연속 파괴":"함정 파괴";
            SkillSerial++;
            return true;
        }

        void AutoGifts(bool exact,Gate gate,float offset)
        {
            if(owned==0)return;
            cleanDodges++;sinceBreak++;
            LastOffbeat=Offbeat(gate);
            bool off=LastOffbeat,side=gate.Answer!=Key.Center;
            bool change=previousOffbeat.HasValue && off!=previousOffbeat.Value;
            bool late=gate.Center%Trial.Passage>=Trial.Passage/2;
            bool breakthrough=Owns(14) && (gate.SecondStrike?CompletedPair(gate):cleanDodges%3==0);
            if(gate.SecondStrike && breakthrough)leaveVolley=false;
            bool dash=breakthrough ||
                      Owns(9) && side || Owns(12) && cleanDodges%2==0;
            int shield=0,blast=0,echo=0,preview=0,gain=boost;
            // Read the source before consuming the debris. Only an actual
            // dodge after a flame, never a counter or the auto-clear, qualifies.
            bool afterFlame=salvage>0 && Owns(23) && attackSource!=1;
            boost=0;
            if(Vision>0)Vision--;
            if(salvage>0)
            {
                SkillAward=salvage*(exact?(infinite?199+8*Risk:225+15*Risk):87+7*Risk);
                salvage=0;
                Join(attackSource,PowerFX.Gold);
            }
            bool returningEcho=echoes>0;
            if(returningEcho)
            {
                echoes--;
                EchoPoints=exact?14:10;
                EchoTotal+=EchoPoints;
                Join(echoSource,PowerFX.Echo);
            }
            if(gain>0)Join(boostSource,PowerFX.Pulse);
            // Pass 1: independent responses. No slot iteration, nested calls,
            // repeat judgements or feedback into this same event.
            void Ward(int id,int amount)
            {
                if(shield==0)guardSource=id;
                shield+=amount;
                Join(id,PowerFX.Ward);
            }
            void Echo(int id,int length)
            {
                if(length>echo){echo=length;echoSource=id;}
                Join(id,PowerFX.Echo);
            }
            void Strike(int id,int strength,PowerFX type)
            {
                if(blast==0 && !loaded)attackSource=id;
                blast+=strength;
                Join(id,type);
            }
            void Empower(int id){boost=1;boostSource=id;Join(id,PowerFX.Pulse);}

            if(Owns(0))
            {
                Ward(0,dash || guard==0?2:1);
                if(Barrier && !side){Echo(0,1);preview=2;Join(0,PowerFX.Sight);}
            }
            if(Owns(1) && (exact || Barrier || cleanDodges%2==0))Ward(1,1);
            if(Owns(2)){Echo(2,1);if(!exact)Ward(2,1);}
            if(Owns(3) && previousAnswer!=Key.None && previousAnswer!=gate.Answer)
            {
                Echo(3,2);
                // An echo consumed by a turn can charge one protective shell.
                // Never feed a freshly emitted echo back into this dodge.
                if(returningEcho)Ward(3,1);
            }
            if(Owns(4) && exact){preview=Math.Max(preview,side?2:1);Strike(4,side?2:1,PowerFX.Sight);}
            if(Owns(5) && (exact||dash))Strike(5,dash?2:1,PowerFX.Sun);
            if(Owns(6) && exact && previousExact){Ward(6,1);Echo(6,1);}
            if(Owns(7) && exact && Combo%3==0){Echo(7,2);Strike(7,2,PowerFX.Pulse);}
            if(Owns(8) && late)
            {
                Strike(8,2,PowerFX.Sun);
                if(dash || afterFlame)Echo(8,2);
            }
            if(Owns(9) && side)
            {
                Strike(9,1,PowerFX.Dash);
                bool cross=previousAnswer!=Key.None && previousAnswer!=Key.Center && previousAnswer!=gate.Answer;
                preview=Math.Max(preview,cross?3:1);
            }
            if(Owns(10) && exact && Math.Abs(offset)<=.06001f)Strike(10,2,PowerFX.Sight);
            if(Owns(11) && exact)
            {
                ore++;
                if(ore==3)
                {
                    ore=0;
                    preview=3;
                    Join(11,PowerFX.Gold|PowerFX.Sight);
                    SkillAward+=32;
                }
            }
            if(Owns(12) && cleanDodges%2==0)
            {
                Strike(12,Risk>=3?2:1,PowerFX.Dash|PowerFX.Gold);
                SkillAward+=3*Risk;
            }
            if(Owns(13) && (dash || exact && (!Owns(14) || cleanDodges>=3)))
            {
                if(Hp<MaxHp && HitsRecovered<2 && exact)
                {
                    Hp++;HitsRecovered++;
                    Join(13,PowerFX.Heal);
                }
                else
                {
                    preview=Math.Min(3,preview+1);
                    Join(13,PowerFX.Sight);
                }
            }
            // Link a real volley to a resource from a previous dodge.
            // Otherwise extend the forecast at the end of this event.
            bool scout=false;
            if(breakthrough)
            {
                Strike(14,2,PowerFX.Dash);
                if(gate.SecondStrike)
                {
                    if(Barrier || guard>0 || gain>0 || returningEcho)Echo(14,2);
                    else{scout=true;Join(14,PowerFX.Sight);}
                }
            }
            if(Owns(15) && (Hp*2<=MaxHp || late))
            {
                Ward(15,Hp*2<=MaxHp?2:1);
                if(Barrier || Hp*2<=MaxHp){preview=Math.Max(preview,2);Join(15,PowerFX.Sight);}
            }
            if(Owns(16) && !exact){Ward(16,2);Echo(16,1);}
            else if(Owns(16) && Combo%3==0)
            {
                Echo(16,1);
                preview=Math.Max(preview,returningEcho && side?3:2);
                Join(16,PowerFX.Sight);
            }
            if(Owns(17))
            {
                Join(17,PowerFX.Gold);
                // Start each pot strongly. Neither a growing balance nor a
                // dash can raise the cap. Only a real dodge earns a deposit.
                int deposit=exact?(Stake==0?24:15):5;
                Stake=Math.Min(StakeCap,Stake+deposit+(dash?4:0));
                if(infinite && Stake==StakeCap)SkillAward+=SecureStake();
            }
            if(Owns(18) && !off){Ward(18,1);Empower(18);}
            if(Owns(19) && change)
            {
                Echo(19,2);
                preview=Math.Max(preview,2);
                Join(19,PowerFX.Pulse|PowerFX.Sight);
            }
            if(Owns(20) && !side){preview=3;Join(20,PowerFX.Sight);}
            if(Owns(21) && previousOffbeat==off){Echo(21,1);Empower(21);}
            if(Owns(22) && off)
            {
                Empower(22);Strike(22,1,PowerFX.Pulse);
                preview=Math.Max(preview,returningEcho?2:1);
                Join(22,PowerFX.Sight);
            }
            if(Owns(23) && (blast>0 || gate.SecondStrike || change))
                Strike(23,1,PowerFX.Flame);

            // Pass 2: shared resources. A shield is finite; keeping it intact
            // can instead drive a riposte. Power always costs real dodges.
            if(shield>0)
            {
                // An intact shield counters more slowly than an offensive build.
                // Breaking a shield still prepares the immediate counter.
                if(Barrier && Owns(1) && exact && sinceBreak>=6 && !CounterReady)
                {
                    CounterReady=true;
                    Join(1,PowerFX.Counter);
                }
                else if(!Barrier && Blocks<(Owns(3)?Math.Max(1,shieldLimit):shieldLimit))
                {
                    guard+=shield+gain;
                    if(guard>=3){Barrier=true;guard=0;}
                }
                else if(exact && cleanDodges%3==0)preview=Math.Max(preview,1);
            }
            if(echo>0)echoes=Math.Max(echoes,Math.Min(2,echo+gain));
            if(gain>0 && dash)preview=Math.Max(1,preview);
            if(scout)preview+=2;
            if(preview>0)Vision=Math.Max(Vision,Math.Min(3,preview+gain));
            if(blast>0 && !loaded)
            {
                power=Math.Min(4,power+blast+gain);
                if(power>=4 && sinceBreak>=4){loaded=true;power=0;}
                else power=Math.Min(power,3);
            }
            if(FiredGifts==0)return;
            if((FiredGifts&(FiredGifts-1))!=0)Chains++;
            Casts++;SkillSerial++;
            RaidTotal+=SkillAward;
            ActionName=LastBank>0?"황금 회수":(FX&PowerFX.Heal)!=0?"체력 +1":
                CounterReady?"반격 준비":dash?
                    ((FX&PowerFX.Flame)!=0?"불꽃 돌진":(FX&PowerFX.Ward)!=0?"방패 돌진":
                    (FX&PowerFX.Pulse)!=0?"공명 돌진":Owns(17)?"황금 돌진":"돌진"):
                (FX&PowerFX.Pulse)!=0 && off?"엇박 공명":
                Barrier && shield>0?"방패":(FX&PowerFX.Flame)!=0?"불의 메아리":
                echo>0?"잔상":preview>0?"예지":(FX&PowerFX.Gold)!=0?"황금":
                shield>0?"보호":(FX&PowerFX.Sun)!=0?"태양":"공명";
        }
    }
}
