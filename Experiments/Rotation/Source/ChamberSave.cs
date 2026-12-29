using System;
using System.IO;
using UnityEngine;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class Expedition
    {
        // The result screen reads a snapshot. Never replay judgements to reconstruct its score.
        internal void RestoreTotals(ChamberSave.Summary s)
        {
            Hp = s.hp;
            Score = s.score;
            Exact = s.exact;
            Good = s.good;
            Miss = s.miss;
            Combo = s.combo;
            BestCombo = s.bestCombo;
            LastAward = s.award;
            LastEffect = s.effect;
            Array.Copy(s.hits, ChapterHits, 4);
            Array.Copy(s.misses, ChapterMisses, 4);
            Array.Copy(s.points, ChapterPoints, 4);
        }
    }

    // Private to the experiment. Slots 0..2 are playable, slot 3 is the unsaved clear.
    internal sealed partial class ChamberSave
    {
        // The save keeps the three ordered IDs. Repeated legacy gifts are valid
        // even though a fresh run no longer offers duplicates.
        static bool ValidGifts(int[] gifts) => gifts != null && gifts.Length == 3 &&
            Array.TrueForAll(gifts, id => (uint)id < Expedition.GiftCount);

        static Expedition LoadBuild(int seed, int[] gifts) =>
            Expedition.Infinite(seed, Array.ConvertAll(gifts, Expedition.GiftPath), gifts);

        [Serializable]
        sealed class Pack
        {
            public int starter = -1, uses;
            public int[] gifts = { -1, -1, -1 };

            public bool Valid()
            {
                if (gifts == null || gifts.Length != 3 || (uint)uses > 2) return false;
                if (uses == 0) return starter == -1 && Array.TrueForAll(gifts, id => id == -1);
                return (uint)starter < 3 && ValidGifts(gifts);
            }
        }

        [Serializable]
        sealed class Legacy
        {
            public int version = 1, best;
            public bool subtle = true;
            public Pack[] slots = { new Pack(), new Pack(), new Pack(), new Pack() };
            public string seal = "";

            public string Encode()
            {
                seal = "";
                seal = Hash128.Compute(JsonUtility.ToJson(this)).ToString();
                return JsonUtility.ToJson(this);
            }
        }

        [Serializable]
        internal sealed class Summary
        {
            public int slot = -1, seed, starter, bonus, relic;
            public int[] gifts = new int[3];
            public int[] hits = new int[4], misses = new int[4], points = new int[4];
            public float seconds;
            public bool retired, record;
            public int hp, score, exact, good, miss, combo, bestCombo, award;
            public string effect = "";

            static bool Counts(int[] values) => values != null && values.Length == 4 && Array.TrueForAll(values, n => n >= 0);
            public Expedition Restore(int period = -1,int healed=0)
            {
                if ((uint)slot >= 3 || (uint)starter >= 3 || bonus < -1 || bonus > 2 || (uint)relic >= 3 ||
                    !ValidGifts(gifts) ||
                    !Counts(hits) || !Counts(misses) || !Counts(points) ||
                    !(seconds >= 0 && seconds < float.PositiveInfinity) || retired != (hp > 0) || hp < 0 ||
                    score < 0 || exact < 0 || good < 0 || miss < 0 || combo < 0 || bestCombo < combo ||
                    bestCombo > exact || award < 0 || award > score || effect == null || effect.Length > 100) return null;
                var run = LoadBuild(seed, gifts);
                run.StartGift(starter);
                if (bonus >= 0) run.GiveBonusGift(bonus);
                run.GiveRelic(relic);
                if (period >= 0) run.EnterPeriod(period);
                int protectedHit = period >= 0 && period % 2 == 0 && miss >= 3 ? 1 : 0;
                if ((uint)healed>2 || healed>miss-protectedHit || healed>exact ||
                    (healed>0 && !run.Owns(13)) || run.MaxHp - miss + protectedHit + healed != hp) return null;
                run.HitsRecovered=healed;
                run.RestoreTotals(this);
                return run;
            }
        }

        [Serializable]
        class VersionTwo
        {
            public int version = 2, best;
            public bool subtle = true, showResult;
            public Pack[] slots = { new Pack(), new Pack(), new Pack(), new Pack() };
            public Summary last = new Summary();
            public string seal = "";

            public string Encode()
            {
                seal = "";
                seal = Hash128.Compute(JsonUtility.ToJson(this)).ToString();
                return JsonUtility.ToJson(this);
            }
        }

        // Keep the version 2 field layout intact so its seal can be verified before upgrading.
        [Serializable]
        class VersionThree : VersionTwo
        {
            public int normalBest;
            public VersionThree() { version=3; }
        }

        [Serializable]
        class VersionFour : VersionThree
        {
            public int season=-1, first, second, previous=-1, previousFirst, previousSecond;
            public int lastPeriod=-1;
            public bool periodRecord;
            public int[] source = { -1,-1,-1 };
            public VersionFour() { version=4; }

            public bool ValidSeason()
            {
                if (season < -1 || previous < -1 || (previous >= 0 && previous != season-1) ||
                    first < 0 || second < 0 || previousFirst < 0 || previousSecond < 0 ||
                    Math.Max(Math.Max(first,second),Math.Max(previousFirst,previousSecond)) > best ||
                    (season < 0 && (first != 0 || second != 0)) ||
                    (previous < 0 && (previousFirst != 0 || previousSecond != 0))) return false;
                if (lastPeriod == -1) return !periodRecord && season == -1;
                if (lastPeriod < 0 || lastPeriod/2 != season || !ValidGifts(source) || last.slot == -1 ||
                    !ValidGifts(last.gifts) || last.score > (lastPeriod%2==0 ? first : second)) return false;
                for (int i=0; i<3; i++)
                    if (Expedition.GiftPath(source[i]) != Expedition.GiftPath(last.gifts[i])) return false;
                return true;
            }

            public void Tally(int period,int score,int[] original)
            {
                int index = period/2;
                if (season != index)
                {
                    previous = season == index-1 ? season : -1;
                    previousFirst = previous >= 0 ? first : 0;
                    previousSecond = previous >= 0 ? second : 0;
                    first = second = 0;
                    season = index;
                }
                lastPeriod = period;
                source = (int[])original.Clone();
                periodRecord = score > (period%2==0 ? first : second);
                if (period%2==0) first = Math.Max(score,first);
                else second = Math.Max(score,second);
            }
        }

        // Keep v1-v4 summary layouts byte-for-byte identical for seal checks.
        [Serializable]
        sealed class State : VersionFour
        {
            public int healed;
            public State() {version=5;}
        }

        readonly string path;
        readonly Func<SeasonRules> rules;
        public SeasonRules Rules => rules();
        public bool PeriodRecord => HasResult && data.periodRecord;
        public int High(int period)
        {
            if (period < 0) return 0;
            if (period/2 == data.season) return period%2==0 ? data.first : data.second;
            if (period/2 == data.previous) return period%2==0 ? data.previousFirst : data.previousSecond;
            return 0;
        }
        public long Total(int season) => (long)High(season*2)+High(season*2+1);
        State data = new State();
        bool recovered, locked;
        Expedition active;
        int[] activeOriginal;
        int activeSlot, activeSeed;
        public int Best => data.best;
        public int NormalBest => data.normalBest;
        public bool Subtle => data.subtle;
        public bool Pending => data.slots[3].uses == 2;
        public string PendingName => Pending ? Label(data.slots[3]) : "";
        public bool HasResult => data.showResult;
        public bool ResultIsBest => HasResult && data.last.record;
        public string Error { get; private set; } = "";

        public ChamberSave(string directory, Func<SeasonRules> calendar = null)
        {
            rules = calendar ?? SeasonRules.Current;
            path = Path.Combine(directory, "greed-chamber-v1.json");
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return;
            if (Read(path, out var primary)) data = primary;
            else if (Read(path + ".bak", out var backup))
            {
                data = backup;
                recovered = true;
                Error = "이전 저장본을 복구했어요.";
            }
            else { locked = true; Error = "저장 파일을 확인해 주세요."; }
        }

        static bool Read(string file, out State state)
        {
            state = null;
            try
            {
                if (!File.Exists(file) || new FileInfo(file).Length > 8192) return false;
                string json = File.ReadAllText(file);
                State candidate;
                if (json.StartsWith("{\"version\":1,", StringComparison.Ordinal))
                {
                    // Verify the original v1 seal with the exact v1 field order. Upgrade on the next commit.
                    var old = JsonUtility.FromJson<Legacy>(json);
                    if (old == null || old.version != 1 || old.Encode() != json) return false;
                    candidate = new State { best = old.best, subtle = old.subtle, slots = old.slots, seal = old.seal };
                }
                else if (json.StartsWith("{\"version\":2,", StringComparison.Ordinal))
                {
                    var old = JsonUtility.FromJson<VersionTwo>(json);
                    if (old == null || old.version != 2 || old.Encode() != json) return false;
                    candidate = new State { best=old.best, subtle=old.subtle, slots=old.slots, seal=old.seal,
                        showResult=old.showResult, last=old.last };
                }
                else
                {
                    var old = JsonUtility.FromJson<VersionThree>(json);
                    if (old != null && old.version == 3)
                    {
                        if (old.Encode() != json) return false;
                        candidate = new State { best=old.best, normalBest=old.normalBest, subtle=old.subtle,
                            slots=old.slots, seal=old.seal, showResult=old.showResult, last=old.last };
                    }
                    else
                    {
                        candidate = JsonUtility.FromJson<State>(json);
                        if(candidate==null)return false;
                        if(candidate.version==4)
                        {
                            var v4=JsonUtility.FromJson<VersionFour>(json);
                            if(v4==null || v4.Encode()!=json)return false;
                            candidate.version=5;
                            candidate.healed=0;
                        }
                        else if(candidate.version!=5 || candidate.Encode()!=json)return false;
                    }
                }
                if (candidate.best < 0 || candidate.normalBest < 0 || candidate.last == null || !candidate.ValidSeason() ||
                    (candidate.last.slot == -1 ? candidate.showResult :
                        candidate.last.score > candidate.best || candidate.last.Restore(candidate.lastPeriod,candidate.healed) == null) ||
                    candidate.slots == null || candidate.slots.Length != 4 || candidate.slots[3] == null ||
                    candidate.slots[3].uses == 1 || !Array.TrueForAll(candidate.slots, p => p != null && p.Valid())) return false;
                state = candidate;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException)
            { return false; }
        }

        // Write the modified copy first. A failed replacement never spends a use in memory.
        bool Commit(Action<State> update)
        {
            if (locked) return false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write,
                    FileShare.None, 1, FileOptions.DeleteOnClose);
                bool exists = File.Exists(path);
                if ((exists || recovered || data.seal != "") &&
                    (!Read(recovered ? path + ".bak" : path, out var latest) || latest.seal != data.seal ||
                    (recovered && Read(path, out _))))
                { Error = "저장이 변경됐어요. 다시 실행해 주세요."; return false; }
                var next = JsonUtility.FromJson<State>(JsonUtility.ToJson(data));
                update(next);
                string temp = path + ".new";
                File.WriteAllText(temp, next.Encode());
                if (exists) File.Replace(temp, path, recovered ? null : path + ".bak");
                else File.Move(temp, path);
                data = next;
                recovered = false;
                Error = "";
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { Error = "저장 실패 · 다시 시도해 주세요."; return false; }
        }

        public bool SetSubtle(bool value) => Commit(next => next.subtle = value);
        public bool Record(int score) => score >= 0 && (score <= Best || Commit(next => next.best = score));
        public bool FinishNormal(Expedition e) => e != null && e.Settled && (e.Hp > 0
            ? Offer(e) : e.Score <= NormalBest || Commit(next => next.normalBest = e.Score));
        public bool Offer(Expedition e) => !Pending && e != null && e.Hp > 0 && (uint)e.Starter < 3 &&
            Expedition.Valid(e.Paths, e.Gifts) && Commit(next => {
                if (e.Settled) next.normalBest = Math.Max(next.normalBest, e.Score);
                next.slots[3] = new Pack { starter = e.Starter, uses = 2, gifts = (int[])e.Gifts.Clone() };
            });
        public bool Store(int slot) => active == null && (uint)slot < 3 && Pending && Commit(next => {
            next.slots[slot] = next.slots[3];
            next.slots[3] = new Pack();
        });
        public bool Discard() => Pending && Commit(next => next.slots[3] = new Pack());
        public int Uses(int slot) => (uint)slot < 3 ? data.slots[slot].uses : 0;
        public bool Restricted(int slot) => Uses(slot)>0 && !Rules.Allows(data.slots[slot].gifts);
        public int PreviewGift(int slot,int index) =>
            Uses(slot)>0 && (uint)index<3 ? data.slots[slot].gifts[index] : -1;

        public string Describe(int slot) => Uses(slot) == 0 ? "빈 칸" : Label(data.slots[slot]);
        static string Label(Pack p)
        {
            int risk = 0;
            foreach (int gift in p.gifts) risk += Expedition.GiftPath(gift);
            string start = Expedition.StarterName(p.starter).Split(' ')[0];
            return $"위험 {risk}·{start}  " + string.Join("/", Array.ConvertAll(p.gifts, Expedition.GiftName));
        }

        public Expedition Peek(int slot, int seed)
        {
            if (Uses(slot) == 0) return null;
            Pack p = data.slots[slot];
            var run = LoadBuild(seed, p.gifts);
            run.StartGift(p.starter);
            return run;
        }

        public SeasonPlan Plan(int slot)
        {
            if (Uses(slot)==0) return null;
            var pack = data.slots[slot];
            return new SeasonPlan(Rules,slot,pack.starter,pack.gifts);
        }

        public bool CanRetry(int slot)
        {
            var last = data.last;
            var now = Rules;
            if (!HasResult || last.slot != slot || Uses(slot)==0 || last.bonus<0 || last.relic<0 ||
                data.lastPeriod != now.Period || !now.Allows(last.gifts)) return false;
            var pack = data.slots[slot];
            return pack.starter == last.starter && SeasonPlan.Same(pack.gifts,data.source);
        }

        public Expedition Retry(int slot,int seed)
        {
            if (!CanRetry(slot) || data.last.seed==seed) return null;
            return Start(slot,seed,data.last.gifts,data.last.bonus,data.last.relic,data.lastPeriod);
        }

        public Expedition Take(SeasonPlan plan,int option,int seed,int bonus,int relic)
        {
            if (HasResult || plan == null || Uses(plan.Slot)==0) return null;
            var pack = data.slots[plan.Slot];
            if (!plan.Matches(pack.starter,pack.gifts) || plan.Rules != Rules) return null;
            return Start(plan.Slot,seed,plan.Select(option),bonus,relic,plan.Rules.Period);
        }

        Expedition Start(int slot,int seed,int[] ids,int bonus,int relic,int period)
        {
            var now = Rules;
            if (active != null || now.Period != period || !now.Allows(ids) ||
                (uint)bonus >= 3 || (uint)relic >= 3) return null;
            if (period < data.lastPeriod) { Error="기록보다 이른 기간입니다. PC 시계를 확인해 주세요."; return null; }
            var run = LoadBuild(seed,ids);
            run.StartGift(data.slots[slot].starter);
            run.GiveBonusGift(bonus);
            run.GiveRelic(relic);
            run.EnterPeriod(period);
            var original = data.slots[slot].gifts;
            if (!Commit(next => {
                if (--next.slots[slot].uses == 0) next.slots[slot] = new Pack();
                next.showResult = false;
            })) return null;
            active = run;
            activeOriginal = original;
            activeSlot = slot;
            activeSeed = seed;
            return run;
        }

        public void Abandon() => active = null;
        public bool ClearResult() => !HasResult || Commit(next => next.showResult = false);

        public bool FinishInfinite(Expedition e, float seconds, int slot, bool retired, int seed)
        {
            if (e == null || e != active || activeSlot != slot || activeSeed != seed || HasResult) return false;
            var ended = new Summary {
                slot = slot, seed = seed, seconds = seconds, retired = retired,
                starter = e.Starter, bonus = e.BonusGift, relic = e.Relic, gifts = (int[])e.Gifts.Clone(),
                score = e.Score, record = e.Score > Best, hp = e.Hp,
                exact = e.Exact, good = e.Good, miss = e.Miss, combo = e.Combo,
                hits = (int[])e.ChapterHits.Clone(), misses = (int[])e.ChapterMisses.Clone(),
                points = (int[])e.ChapterPoints.Clone(),
                bestCombo = e.BestCombo, award = e.LastAward, effect = e.LastEffect
            };
            if (ended.Restore(e.Period,e.HitsRecovered) == null || !Commit(next => {
                next.Tally(e.Period,ended.score,activeOriginal);
                next.best = Math.Max(next.best, ended.score);
                next.last = ended;
                next.healed = e.HitsRecovered;
                next.showResult = true;
            })) return false;
            active = null;
            return true;
        }

        public Expedition RestoreResult(out float seconds, out int slot, out bool retired, out int seed)
        {
            seconds = HasResult ? data.last.seconds : 0;
            slot = HasResult ? data.last.slot : -1;
            retired = HasResult && data.last.retired;
            seed = HasResult ? data.last.seed : 0;
            return HasResult ? data.last.Restore(data.lastPeriod,data.healed) : null;
        }

        // Use one dedicated fixture directory across two actual player launches.
        static readonly SeasonRules FixtureRules = new SeasonRules(0);
        static ChamberSave Fixture(string directory) => new ChamberSave(directory,()=>FixtureRules);

        public static void CrossCheck(string directory, bool first)
        {
            string dir = Path.Combine(directory, "expedition-cross-check");
            if (first)
            {
                if (Directory.Exists(dir)) throw new InvalidOperationException("Fixture directory already exists");
                Directory.CreateDirectory(dir);
                // Match the golden v1 seal produced by the previous isolated Windows test.
                var legacy = new Legacy { best = 30345 };
                legacy.slots[0] = new Pack { starter = 0, uses = 2, gifts = new[] { 0, 0, 0 } };
                legacy.slots[1] = new Pack { starter = 1, uses = 2, gifts = new[] { 2, 3, 2 } };
                string old = legacy.Encode();
                if (legacy.seal != "c29f379da7b372dbc585a97fd6ff813b") throw new InvalidOperationException("v1 schema");
                string file = Path.Combine(dir, "greed-chamber-v1.json");
                File.WriteAllText(file, old);
                var a = Fixture(dir);
                if (a.Pending || !a.Subtle || a.HasResult || a.Best != 30345 || a.Uses(0) != 2 || a.Uses(1) != 2 ||
                    a.Peek(1, 92)?.Starter != 1 || File.ReadAllText(file) != old)
                    throw new InvalidOperationException("Version 1 compatibility");
                var clear = new Expedition(17);
                clear.StartGift(0);
                for (int i = 0; i < 3; i++) clear.Choose(i, i);
                clear.RecoverCore();
                if (!a.Offer(clear) || !a.SetSubtle(false)) throw new InvalidOperationException("Migration");
                var plan = a.Plan(1);
                if (!plan.Replaced || !plan.Duplicate || plan.Count==0 ||
                    a.Take(plan,-1,92,0,2)!=null || a.Uses(1)!=2) throw new InvalidOperationException("Duplicate import");
                var run = a.Take(plan,0,92,0,2);
                run.Resolve(Result.Miss, 2);
                run.Resolve(Result.Good, 3);
                for (int i = 0; i < 180; i++) run.Resolve(Result.Success, 4);
                run.ChapterPoints[0] = run.Score;
                if (a.Take(plan,0,92,0,2) != null || !a.FinishInfinite(run, 315.75f, 1, true, 92) ||
                    a.FinishInfinite(run, 316, 1, true, 92) || a.Uses(1) != 1 || !a.ResultIsBest)
                    throw new InvalidOperationException("First process finish");
                CheckExpandedBuild(dir, true);
                return;
            }

            CheckExpandedBuild(dir, false);
            var b = Fixture(dir);
            var restored = b.RestoreResult(out float seconds, out int slot, out bool retired, out int seed);
            if (!b.Pending || b.Subtle || !b.ResultIsBest || b.Uses(1) != 1 || restored == null ||
                seconds != 315.75f || slot != 1 || !retired || seed != 92 || restored.Starter != 1 ||
                restored.BonusGift != 0 || restored.Relic != 2 || restored.Exact != 180 || restored.Good != 1 ||
                restored.Miss != 1 || restored.Combo != 180 || restored.BestCombo != 180 ||
                restored.Hp != restored.MaxHp - 1 || restored.Score != b.Best || restored.ChapterPoints[0] != b.Best ||
                restored.Gifts[0] != 2 || restored.Gifts[1] != 3 || !b.Rules.Allows(restored.Gifts) ||
                b.PreviewGift(1,2)!=2 || restored.Paths[2]!=1 || b.Uses(0) != 2)
                throw new InvalidOperationException("Second process restore");
            if (!b.CanRetry(slot) || b.Retry(0, seed + 1) != null || b.Retry(slot, seed) != null ||
                b.Uses(0) != 2 || b.Uses(slot) != 1) throw new InvalidOperationException("Invalid retry spent a use");
            var retry = b.Retry(slot, seed + 1);
            if (b.HasResult || b.Uses(slot) != 0 || retry.Score != 0 || retry.Hp != restored.MaxHp ||
                retry.BuildName != restored.BuildName || retry.Starter != restored.Starter ||
                retry.BonusGift != restored.BonusGift || retry.Relic != restored.Relic)
                throw new InvalidOperationException("New attempt");
            while (retry.Hp > 0) retry.Resolve(Result.Miss, 2);
            if (!b.FinishInfinite(retry, 25.5f, slot, false, seed + 1)) throw new InvalidOperationException("Death");
            b = Fixture(dir);
            if (b.RestoreResult(out _, out _, out bool quit, out _)?.Hp != 0 || quit || b.ResultIsBest ||
                b.Best != restored.Score || !b.ClearResult() || !b.Store(2) || b.Peek(2, 42)?.Starter != 0 ||
                b.Uses(2) != 2 || Fixture(dir).HasResult)
                throw new InvalidOperationException("Death reload or pending clear");
        }

        // Exercise high IDs across the same two player launches as the v1 fixture.
        static void CheckExpandedBuild(string dir, bool first)
        {
            var save = Fixture(Path.Combine(dir, "gift-catalogue"));
            bool Matches(Expedition e) => e != null && e.Risk == 3 && e.Starter == 2 &&
                e.Gifts[0] == 23 && e.Gifts[1] == 21 && e.Gifts[2] == 22 &&
                e.Paths[0] == 2 && e.Paths[1] == 0 && e.Paths[2] == 1;
            if (first)
            {
                var build = Expedition.Infinite(41, new[] { 2, 0, 1 }, new[] { 23, 21, 22 });
                build.StartGift(2);
                if (!save.Offer(build) || !save.Store(0) || !Matches(save.Peek(0, 42)) ||
                    !save.Describe(0).Contains(Expedition.GiftName(23)) || save.Uses(0) != 2)
                    throw new InvalidOperationException("Expanded gift preview");
                var run = save.Take(save.Plan(0),0,42,1,0);
                run.Resolve(Result.Success, 2);
                if (!Matches(run) || !save.FinishInfinite(run, 2, 0, true, 42))
                    throw new InvalidOperationException("Expanded gift finish");
                return;
            }
            var last = save.RestoreResult(out _, out int slot, out _, out int seed);
            if (!Matches(last) || slot != 0 || seed != 42 || !save.CanRetry(0) || save.Uses(0) != 1)
                throw new InvalidOperationException("Expanded gift reload");
            var retry = save.Retry(0, 43);
            if (!Matches(retry) || retry.BonusGift != 1 || retry.Relic != 0 || retry.Score != 0 ||
                save.Uses(0) != 0 || save.HasResult)
                throw new InvalidOperationException("Expanded gift retry");
        }

        public static void Check(string directory)
        {
            foreach (int invalid in new[] { -1, Expedition.GiftCount })
            {
                var gifts = new[] { 0, invalid, 5 };
                var pack = new Pack { starter = 0, uses = 1, gifts = gifts };
                var result = new Summary { slot = 0, starter = 1, gifts = gifts, hp = 7, retired = true, relic = 1 };
                if (pack.Valid() || result.Restore() != null)
                    throw new InvalidOperationException("Invalid gift ID accepted");
            }
            string oldDir = Directory.CreateDirectory(Path.Combine(directory,"version-two")).FullName;
            var v2 = new VersionTwo { best=573, subtle=false };
            v2.slots[1] = new Pack {starter=1, uses=1, gifts=new[]{0,3,4}};
            string oldPath = Path.Combine(oldDir,"greed-chamber-v1.json");
            string legacy = v2.Encode();
            File.WriteAllText(oldPath,legacy);
            var migrated = new ChamberSave(oldDir);
            var lost = new Expedition(1,1);
            lost.Resolve(Result.Success,1,true);
            lost.Choose(0,0);
            lost.Choose(1,2);
            while (lost.Hp > 0) lost.Resolve(Result.Miss, 1, true);
            lost.Settle();
            if (File.ReadAllText(oldPath)!=legacy || migrated.NormalBest!=0 || !migrated.FinishNormal(lost))
                throw new InvalidOperationException("Version 2 upgrade");
            migrated = new ChamberSave(oldDir);
            if (migrated.Pending || migrated.Best!=573 || migrated.NormalBest!=120 || migrated.Subtle ||
                migrated.Uses(1)!=1 || migrated.Peek(1,1)?.Gifts[1]!=3 || lost.LostGold!=240)
                throw new InvalidOperationException("Banked score reload");
            string dir = Path.Combine(directory, "slot-check-" + Guid.NewGuid().ToString("N"));
            var e = new Expedition(19);
            e.StartGift(0);
            var save = new ChamberSave(dir);
            if (save.Offer(e)) throw new InvalidOperationException("Incomplete candidate");
            for (int i = 0; i < 3; i++) e.Choose(i, i);
            int hp = e.Hp;
            e.GiveRelic(0);
            if (!save.Offer(e) || save.Offer(e) || !save.SetSubtle(false)) throw new InvalidOperationException("Offer");
            save = new ChamberSave(dir);
            if (!save.Pending || save.Subtle || save.Store(3) || !save.Store(0) || save.Store(1) ||
                save.Peek(0, 7)?.Hp != hp || save.Uses(0) != 2) throw new InvalidOperationException("Save and preview");
            var stale = new ChamberSave(dir);
            if (save.Take(save.Plan(0),0,8,1,0)?.Starter != 0 || stale.Take(stale.Plan(0),0,8,1,0) != null)
                throw new InvalidOperationException("Stale save");
            save = new ChamberSave(dir);
            if (save.Uses(0) != 1 || save.Take(save.Plan(0),0,9,1,0)?.Risk != 3 || save.Take(save.Plan(0),0,10,1,0) != null ||
                !save.Record(999) || !save.Record(17)) throw new InvalidOperationException("Second use");
            save = new ChamberSave(dir);
            if (save.Best != 999 || save.Uses(0) != 0 || !save.SetSubtle(true)) throw new InvalidOperationException("Reload");
            File.WriteAllText(save.path, "{");
            save = new ChamberSave(dir);
            if (save.Best != 999 || save.Subtle || !save.SetSubtle(true)) throw new InvalidOperationException("Backup");
        }
    }
}
