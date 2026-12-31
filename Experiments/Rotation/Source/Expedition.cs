using System;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    // The chart reads route decisions only. Neither a lucky roll nor a long combo can increase risk.
    internal sealed partial class Expedition
    {
        static readonly string[] Starters = { "생명 · 체력 +1", "집중 · 회피 +8", "본능 · 정확 +14" };
        static readonly string[] Relics = { "호루스 · 체력 +1", "매듭 · Good 콤보 유지", "태양 · 3콤보마다 +60" };
        readonly int[,] offers = new int[3, 3];
        readonly bool infinite;
        int evadeBonus, exactBonus;

        public readonly int[] Paths = { -1, -1, -1 };
        public readonly int[] Gifts = { -1, -1, -1 };
        public int Starter { get; private set; } = -1;
        public int BonusGift { get; private set; } = -1;
        public bool RecoveredCore { get; private set; }
        public readonly int[] ChapterHits=new int[4],ChapterMisses=new int[4],ChapterPoints=new int[4];
        public int Relic { get; private set; } = -1;
        public int Hp { get; private set; }
        public int MaxHp { get; private set; }
        public int Risk { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Exact { get; private set; }
        public int Good { get; private set; }
        public int Miss { get; private set; }
        public int LastAward { get; private set; }
        // Only a normal heist carries gold. The saved loadout never carries its proceeds.
        public int Gold { get; private set; }
        public int Secured { get; private set; }
        public int EscapeAward { get; private set; }
        public int LostGold { get; private set; }
        public int LastGold { get; private set; }
        public int Resonances { get; private set; }
        public int PulseValue { get; private set; } = 40;
        public bool Settled { get; private set; }
        public readonly int[] AtFork = new int[3];
        public static int Loot(int path) => path==2 ? 240 : path==1 ? 100 : 0;
        public string LastEffect { get; private set; } = "";
        public string BuildName { get; private set; } = "위험 0 · 미선택";

        public Expedition(int seed, int hp = 6)
        {
            if (hp < 1 || hp > int.MaxValue - 8) throw new ArgumentOutOfRangeException(nameof(hp));
            Hp = MaxHp = hp;
            draw = new Random(seed);
            Deal(0);
        }

        public static string StarterName(int id) => (uint)id < 3 ? Starters[id] : "–";
        public static string RelicName(int id) => (uint)id < 3 ? Relics[id] : "–";

        public static bool Valid(int[] paths, int[] gifts)
        {
            if (paths == null || gifts == null || paths.Length != 3 || gifts.Length != 3) return false;
            for (int i = 0; i < 3; i++)
                if ((uint)gifts[i] >= GiftCount || paths[i] != GiftPath(gifts[i])) return false;
            return true;
        }

        public static Expedition Infinite(int seed, int[] paths, int[] gifts)
        {
            if (!Valid(paths, gifts)) throw new ArgumentException("Invalid expedition gifts");
            return new Expedition(seed, gifts);
        }

        Expedition(int seed, int[] gifts) : this(seed)
        {
            infinite = true;
            for (int i = 0; i < 3; i++) ApplyGift(i, gifts[i]);
            LastEffect = "";
        }

        void AddHealth(int amount)
        {
            MaxHp += amount;
            Hp += amount;
        }

        public void StartGift(int path)
        {
            if ((uint)path >= 3 || Starter >= 0 || Exact != 0 || Good != 0 || Miss != 0) return;
            Starter = path;
            if (path == 0) AddHealth(1);
            else if (path == 1) evadeBonus += 8;
            else exactBonus += 14;
            LastEffect = StarterName(path);
        }

        public void GiveRelic(int id)
        {
            if ((uint)id >= 3 || Relic >= 0 || Hp == 0) return;
            Relic = id;
            if (id == 0) AddHealth(1);
            LastAward = 0;
            LastEffect = RelicName(id);
        }

        public void GiveBonusGift(int id)
        {
            if(!infinite || (uint)id>=3 || BonusGift>=0 || Exact+Miss+Good!=0)return;
            BonusGift=id;
            if(id==0)AddHealth(1);
            else if(id==1)evadeBonus+=8;
            else exactBonus+=14;
        }

        public void RecoverCore()
        {
            if(infinite || RecoveredCore || Hp==0 || !Valid(Paths,Gifts))return;
            RecoveredCore=true;
            if(Hp<MaxHp){Hp++;LastEffect="체력 +1";}
            else {Score+=100;ChapterPoints[3]+=100;LastEffect="만체력 +100점";}
        }

        public int OfferedGift(int chapterIndex,int path) => offers[chapterIndex,path];
        public string Preview(int chapterIndex, int path) =>
            !infinite && (uint)chapterIndex < 3 && (uint)path < 3 ? GiftLabel(offers[chapterIndex,path]) : "";

        public void Choose(int chapterIndex, int path)
        {
            if (infinite || Settled || Hp == 0 || (uint)chapterIndex >= 3 || (uint)path >= 3
                || Paths[chapterIndex] != -1 || (chapterIndex > 0 && Paths[chapterIndex - 1] < 0)) return;
            ApplyGift(chapterIndex, offers[chapterIndex, path]);
            LastBank=LastLost=0;
            if(chapterIndex<2)Deal(chapterIndex+1);
            if (path == 0)
            {
                Gold+=SecureStake();
                AtFork[chapterIndex] = Gold;
                Score += Gold;
                Secured += Gold;
                ChapterPoints[chapterIndex] += Gold;
                Gold = 0;
            }
            else
            {
                AtFork[chapterIndex] = Loot(path);
                Gold += Loot(path);
            }
        }

        // Kept separate from the practice judgement and from the core pickup.
        // Only the caller playing the normal run collects unsecured treasure.
        void Collect(Result result)
        {
            LastGold = 20 + ExtraGold;
            if (result == Result.Success && Combo > 0 && Combo % 3 == 0)
            {
                LastGold += PulseValue;
                Resonances++;
            }
            Gold += LastGold;
        }

        public void Settle()
        {
            if (Settled || infinite || (Hp > 0 && !RecoveredCore)) return;
            Settled = true;
            LastBank=LastLost=0;
            if (Hp == 0) LostGold = Gold;
            else
            {
                Gold+=SecureStake();
                EscapeAward = Gold * 2;
                Score += EscapeAward;
                ChapterPoints[3] += EscapeAward;
            }
            Gold = 0;
        }

        void ApplyGift(int chapter, int gift)
        {
            int path = GiftPath(gift);
            int power = 1 + gift % 2;
            Paths[chapter] = path;
            EquipSkill(gift);
            Gifts[chapter] = gift;
            EquipLink();
            Risk += path;
            if (path == 0) AddHealth(gift==1 ? 2 : 1);
            else if (gift==2 || gift==3) evadeBonus += 8 * power;
            else if(path==2)
            {
                if(gift==4)exactBonus+=16;
                if(gift==5)exactBonus+=12;
                PulseValue += gift==5 ? 40 : 20;
            }
            LastAward = 0;
            GiftBonus=0;
            Trigger="";
            LastEffect = GiftLabel(gift);
            BuildName = $"위험 {Risk} · {GiftName(Gifts[0])} / {GiftName(Gifts[1])} / {GiftName(Gifts[2])}";
        }

        public void Resolve(Result result, int difficulty, bool heist = false, Gate? gate=null, float offset=0)
        {
            LastGold = 0;
            Parried=false;
            BeginEvent();
            LinkFired=false;
            LinkBonus=ExtraGold=0;
            LastAward = 0;
            GiftBonus=0;
            Trigger="";
            if (Settled || Hp == 0 || result == Result.None) return;
            if (result == Result.Miss)
            {
                // A charged ward intercepts the device. No fake Good, combo,
                // income or seasonal progress. The next real hit still counts.
                Parried=gate.HasValue && Barrier;
                if(Parried){Barrier=false;Blocks++;}
                else Miss++;
                SeasonMiss();
                if(!Parried && !ShieldedHit)Hp--;
                LostRhythm();
                Combo = 0;
                afterMiss=true;
                InterruptLink();
                BreakGiftChain();
                LastEffect = Parried?"방패로 막음":ShieldedHit ? "모래 방패 · 체력 보전" : "체력 −1";
                return;
            }

            // Reward the gate actually faced, never a second multiplier for total risk.
            int tier = Math.Max(1, Math.Min(5, difficulty)) - 1;
            int points;
            if (result == Result.Good)
            {
                Good++;
                bool kept = (Relic == 1 || gate.HasValue && Guard) && Combo > 0;
                if (!kept) Combo = 0;
                points = 25 + 4 * tier + evadeBonus;
                LastEffect = kept ? (Relic==1?"매듭":"합주")+" · 콤보 유지" : "Good";
            }
            else if (result == Result.Success)
            {
                Exact++;
                Combo++;
                BestCombo = Math.Max(BestCombo, Combo);
                bool sun = Relic == 2 && Combo % 3 == 0;
                points = 100 + 15 * tier + evadeBonus + exactBonus
                    + 3 * Math.Min(10, Combo - 1) + (sun ? 60 : 0);
                LastEffect = sun ? "태양 발동" : "정확";
            }
            else throw new ArgumentOutOfRangeException(nameof(result));

            if(gate.HasValue)
            {
                AutoGifts(result==Result.Success,gate.Value,offset);
                int active=AwardGifts(result==Result.Success,gate.Value,offset);
                PlayLink(result==Result.Success,gate.Value,active,heist);
                if(EchoPoints>0)
                {
                    int extra=Math.Min(12,GiftBonus)+(LinkFired?8:0);
                    EchoPoints+=extra;
                    EchoTotal+=extra;
                }
                points+=GiftBonus+LinkBonus+EchoPoints+SkillAward;
            }
            else {BreakGiftChain();InterruptLink();}
            points+=ApplySeason(result);
            afterMiss=false;
            LastAward = Math.Min(int.MaxValue - Score, points);
            Score += LastAward;
            LastEffect += $" +{LastAward}";
            if (heist && !infinite) Collect(result);
        }
    }
}
