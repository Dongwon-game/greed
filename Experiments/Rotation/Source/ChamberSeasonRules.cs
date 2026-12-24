using System;
using System.Collections.Generic;

namespace GreedChamber
{
    // Standalone calendar. Each entry checks the same KST boundary regardless of the OS timezone.
    internal sealed class SeasonRules
    {
        internal static readonly DateTime Epoch = new DateTime(2026,12,20,15,0,0,DateTimeKind.Utc);
        public static int PeriodAt(DateTime utc) => Math.Max(0,(int)((utc-Epoch).TotalDays/14));
        public static string Dates(int period)
        {
            var start = Epoch.AddHours(9).AddDays(14d*period);
            return $"{start:MM.dd} – {start.AddDays(13):MM.dd}  한국 시간";
        }

        // No live exclusions. To test a sunset, inject rules for that period into ChamberSave.
        static SeasonRules current;
        public static SeasonRules Current()
        {
            int period = PeriodAt(DateTime.UtcNow);
            if (current == null || current.Period != period) current = new SeasonRules(period);
            return current;
        }

        public readonly int Period;
        readonly int[] exclusions;
        public bool HasLimits => exclusions.Length != 0;

        public SeasonRules(int period, params int[][] combinations)
        {
            if (period < 0) throw new ArgumentOutOfRangeException(nameof(period));
            Period = period;
            exclusions = new int[combinations.Length];
            for (int i=0; i<combinations.Length; i++)
            {
                var ids = combinations[i];
                if (ids == null || ids.Length < 1 || ids.Length > 3)
                    throw new ArgumentException("Invalid exclusion size");
                foreach (int id in ids)
                {
                    if ((uint)id >= Expedition.GiftCount || (exclusions[i] & (1<<id)) != 0)
                        throw new ArgumentException("Invalid exclusion ID");
                    exclusions[i] |= 1<<id;
                }
            }
        }

        public bool Allows(int[] ids)
        {
            if (ids == null || ids.Length != 3) return false;
            int mask = 0;
            foreach (int id in ids)
            {
                if ((uint)id >= Expedition.GiftCount || (mask & (1<<id)) != 0) return false;
                mask |= 1<<id;
            }
            foreach (int excluded in exclusions)
                if ((mask & excluded) == excluded) return false;
            return true;
        }

        // Only replace the fewest possible IDs, never the chosen paths. Earlier slots win ties.
        // Try the original ID first so duplicate imports retain their first occurrence.
        public List<int[]> Choices(int[] source)
        {
            var choices = new List<int[]>();
            if (Allows(source)) { choices.Add((int[])source.Clone()); return choices; }
            int best = 4;
            var candidate = new int[3];
            void Search(int slot, int changes)
            {
                if (changes > best || (changes == best && choices.Count >= 3)) return;
                if (slot == 3)
                {
                    if (!Allows(candidate)) return;
                    if (changes < best) { best = changes; choices.Clear(); }
                    choices.Add((int[])candidate.Clone());
                    return;
                }
                int original = source[slot];
                candidate[slot] = original;
                Search(slot+1, changes);
                if (changes >= best) return;
                for (int id=0; id<Expedition.GiftCount; id++)
                {
                    if (id == original || Expedition.GiftPath(id) != Expedition.GiftPath(original)) continue;
                    candidate[slot] = id;
                    Search(slot+1, changes+1);
                }
            }
            Search(0,0);
            return choices;
        }
    }

    internal sealed class SeasonPlan
    {
        public readonly SeasonRules Rules;
        public readonly int Slot, Starter;
        readonly int[] source;
        readonly List<int[]> options;
        public bool Replaced => !Rules.Allows(source);
        public bool Duplicate => source[0]==source[1] || source[0]==source[2] || source[1]==source[2];
        public int Count => options.Count;

        public SeasonPlan(SeasonRules rules,int slot,int starter,int[] gifts)
        {
            Rules=rules; Slot=slot; Starter=starter;
            source=(int[])gifts.Clone();
            options=rules.Choices(source);
        }

        public int Gift(int option,int index) => (uint)option < Count ? options[option][index] : -1;
        public bool Matches(int starter,int[] ids) => Starter==starter && Same(source,ids);
        public static bool Same(int[] a,int[] b) => a[0]==b[0] && a[1]==b[1] && a[2]==b[2];
        public int[] Select(int option) => (uint)option < Count ? (int[])options[option].Clone() : null;
    }
}
