using System;
using System.IO;
using UnityEngine;

namespace GreedChamber
{
    // Private to the experiment. Slots 0..2 are playable, slot 3 is the unsaved clear.
    internal sealed class ChamberSave
    {
        [Serializable]
        sealed class Pack
        {
            public int starter = -1, uses;
            public int[] gifts = { -1, -1, -1 };

            public bool Valid()
            {
                if (gifts == null || gifts.Length != 3 || (uint)uses > 2) return false;
                if (uses == 0) return starter == -1 && Array.TrueForAll(gifts, id => id == -1);
                return (uint)starter < 3 && Array.TrueForAll(gifts, id => (uint)id < 6);
            }
        }

        [Serializable]
        sealed class State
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

        readonly string path;
        State data = new State();
        bool recovered, locked;
        public int Best => data.best;
        public bool Subtle => data.subtle;
        public bool Pending => data.slots[3].uses == 2;
        public string Error { get; private set; } = "";

        public ChamberSave(string directory)
        {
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
                var candidate = JsonUtility.FromJson<State>(json);
                if (candidate == null || candidate.version != 1 || candidate.best < 0 ||
                    candidate.slots == null || candidate.slots.Length != 4 || candidate.slots[3] == null ||
                    candidate.slots[3].uses == 1 || !Array.TrueForAll(candidate.slots, p => p != null && p.Valid()) ||
                    string.IsNullOrEmpty(candidate.seal) || candidate.Encode() != json) return false;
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
        public bool Offer(Expedition e) => !Pending && e != null && e.Hp > 0 && (uint)e.Starter < 3 &&
            Expedition.Valid(e.Paths, e.Gifts) && Commit(next => next.slots[3] = new Pack {
                starter = e.Starter, uses = 2, gifts = (int[])e.Gifts.Clone() });
        public bool Store(int slot) => (uint)slot < 3 && Pending && Commit(next => {
            next.slots[slot] = next.slots[3];
            next.slots[3] = new Pack();
        });
        public bool Discard() => Pending && Commit(next => next.slots[3] = new Pack());
        public int Uses(int slot) => (uint)slot < 3 ? data.slots[slot].uses : 0;

        public string Describe(int slot)
        {
            if (Uses(slot) == 0) return "빈 칸";
            Pack p = data.slots[slot];
            int risk = p.gifts[0] / 2 + p.gifts[1] / 2 + p.gifts[2] / 2;
            string start = Expedition.StarterName(p.starter).Split(' ')[0];
            return $"위험 {risk} · {start} · " + string.Join("/", Array.ConvertAll(p.gifts, Expedition.GiftName));
        }

        public Expedition Peek(int slot, int seed)
        {
            if (Uses(slot) == 0) return null;
            Pack p = data.slots[slot];
            var run = Expedition.Infinite(seed, Array.ConvertAll(p.gifts, id => id / 2), p.gifts);
            run.StartGift(p.starter);
            return run;
        }

        public Expedition Take(int slot, int seed)
        {
            var run = Peek(slot, seed);
            if (run == null || !Commit(next => {
                if (--next.slots[slot].uses == 0) next.slots[slot] = new Pack();
            })) return null;
            return run;
        }

        public static void Check(string directory)
        {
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
            if (save.Take(0, 8)?.Starter != 0 || stale.Take(0, 8) != null) throw new InvalidOperationException("Stale save");
            save = new ChamberSave(dir);
            if (save.Uses(0) != 1 || save.Take(0, 9)?.Risk != 3 || save.Take(0, 10) != null ||
                !save.Record(999) || !save.Record(17)) throw new InvalidOperationException("Second use");
            save = new ChamberSave(dir);
            if (save.Best != 999 || save.Uses(0) != 0 || !save.SetSubtle(true)) throw new InvalidOperationException("Reload");
            File.WriteAllText(save.path, "{");
            save = new ChamberSave(dir);
            if (save.Best != 999 || save.Subtle || !save.SetSubtle(true)) throw new InvalidOperationException("Backup");
        }
    }
}
