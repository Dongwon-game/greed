using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GreedLast.Editor
{
    public static class GreedLastPrototypeChoiceMatrixCheck
    {
        [MenuItem("Greed Last/Run Legacy Gift Preparation Check")]
        public static void RunLegacyPreparationCheck()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Legacy preparation checks require Edit mode.");
            string[] gifts = { "집중 축", "생존 축", "연쇄 축" };
            string[] relics = { "황금 박동", "사막의 잔상", "파라오의 각인" };
            string[] routes = { "", "안정 루트", "변주 루트", "압박 루트" };
            var mismatches = new List<string>();
            int cases = 0;
            foreach (string original in gifts)
            foreach (string route in routes)
            foreach (string added in gifts)
            foreach (string relic in relics)
            {
                VerifyPreparedGiftValues(original, route, original, added, relic, mismatches);
                cases++;
            }
            // Existing histories stay authoritative even when a legacy-looking primary field differs.
            foreach (string history in gifts)
            foreach (string added in gifts)
            {
                string primary = history == gifts[0] ? gifts[1] : gifts[0];
                VerifyPreparedGiftValues(primary, history, history, added, relics[0], mismatches);
                cases++;
            }
            foreach (string original in gifts)
            {
                VerifyPreparedGiftValues(original, "", original, "", relics[0], mismatches);
                cases++;
            }
            Debug.Log("Greed legacy preparation controls: " + cases + " actual core starts, mismatches=" + mismatches.Count);
            Require(cases == 120 && mismatches.Count == 0,
                "Legacy stored gift must survive preparation: " + string.Join(" | ", mismatches));
            int persistedStarts = VerifyLegacyPreparationPersistence(gifts, relics);
            Require(persistedStarts == 54, "All legacy preparation reload/use controls must finish.");
            int authoritativeStarts = VerifyAuthoritativeHistoryPersistence(gifts, relics);
            Require(authoritativeStarts == 108, "All authoritative history reload/use controls must finish.");
            Debug.Log("Greed legacy preparation passed: 108 legacy gift/route/preparation/relic combinations, "
                + "nine authoritative modern-history controls, three no-gift controls and 54 persisted prepared starts across 27 dedicated keys. "
                + "Also 108 authoritative-history persisted starts across 54 other dedicated keys. Independent initial values and restored stacks, "
                + "two-use reload/auto-clear, stored originals unchanged; no personal saves or new-process proof.");
        }

        private static void VerifyPreparedGiftValues(string primary, string summary, string expectedGift,
            string added, string relic, List<string> mismatches)
        {
            var stored = new GreedLastRunRecord(true, 100, 3, 0, 0, 0, 0, 0, 0,
                20f, "legacy-preparation-control", "", primary, "", summary, "");
            VerifyPreparedGiftRecord(stored, expectedGift, added, relic, mismatches);
        }

        private static void VerifyPreparedGiftRecord(GreedLastRunRecord stored, string expectedGift,
            string added, string relic, List<string> mismatches)
        {
            string primary = stored.PrimaryGift, summary = stored.ChoiceSummary;
            GreedLastRunRecord prepared = GreedLastRunCore.CreatePreparedInfiniteLoadout(stored, added, relic);
            int survival = (expectedGift == "생존 축" ? 1 : 0) + (added == "생존 축" ? 1 : 0);
            int focus = (expectedGift == "집중 축" ? 1 : 0) + (added == "집중 축" ? 1 : 0);
            int chain = (expectedGift == "연쇄 축" ? 1 : 0) + (added == "연쇄 축" ? 1 : 0);
            int expectedHealth = 3 + Math.Min(2, survival + (summary == "안정 루트" ? 1 : 0));
            int expectedFocus = Math.Min(3, (focus > 0 ? focus + 1 : 0) + (summary == "변주 루트" ? 1 : 0));
            int expectedCombo = Math.Min(5, chain * 2 + (summary == "압박 루트" ? 1 : 0));
            int expectedScore = 10 + chain * 60 + (summary == "압박 루트" ? 50 : 0);
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            try
            {
                core.EnterInfiniteRun(prepared);
                if (run.SurvivalGiftStacks != survival || run.FocusGiftStacks != focus || run.ChainGiftStacks != chain)
                    mismatches.Add("stacks " + primary + ":" + summary + "+" + added
                        + " actual=" + run.SurvivalGiftStacks + "," + run.FocusGiftStacks + "," + run.ChainGiftStacks
                        + " expected=" + survival + "," + focus + "," + chain);
                if (run.Health != expectedHealth || run.Combo != expectedCombo || run.Score != expectedScore
                    || run.Focus != (expectedFocus >= 3 ? 0 : expectedFocus) || run.FocusStateActive != (expectedFocus >= 3))
                    mismatches.Add(primary + ":" + summary + "+" + added + "/" + relic
                        + " actual=" + run.Health + "," + run.Focus + "," + run.Combo + "," + run.Score
                        + " expected=" + expectedHealth + "," + expectedFocus + "," + expectedCombo + "," + expectedScore);
                Require(stored.ChoiceSummary == summary && stored.PrimaryGift == primary
                    && prepared.PrimaryGift == primary && prepared.Relic == relic,
                    "Preparing a legacy gift must not mutate its stored record or chosen relic.");
            }
            finally { core.Exit(); }
        }

        private static int VerifyLegacyPreparationPersistence(string[] gifts, string[] relics)
        {
            string prefix = GreedLastMockBackend.PersistenceTestKeyPrefix + "legacy-preparation-" + Guid.NewGuid().ToString("N");
            var keys = new List<string>();
            int starts = 0;
            try
            {
                foreach (string original in gifts)
                foreach (string added in gifts)
                foreach (string relic in relics)
                {
                    string key = prefix + "." + keys.Count;
                    Require(!PlayerPrefs.HasKey(key), "A legacy reload fixture must use a fresh test key.");
                    keys.Add(key);
                    var record = new GreedLastRunRecord(true, 100, 3, 0, 0, 0, 0, 0, 0,
                        20f, "legacy-reload-control", "", original, "", "", "");
                    var backend = GreedLastMockBackend.CreatePersistenceTestBackendForEditor(key);
                    backend.RegisterClear(record);
                    int slot = (keys.Count - 1) % 3;
                    backend.SelectSaveLoadoutSlot(slot);
                    backend.ConfirmSaveLoadout();
                    for (int use = 0; use < 2; use++)
                    {
                        backend = GreedLastMockBackend.CreatePersistenceTestBackendForEditor(key);
                        Require(backend.LoadLobby().SaveSlotOccupied[slot], "A legacy slot must survive until its second use.");
                        backend.SelectSaveLoadoutSlot(slot);
                        Require(backend.TryConsumeSelectedSaveLoadout(out GreedLastRunRecord stored, out _, out _, added, relic)
                            && stored.PrimaryGift == original && stored.ChoiceSummary == original && stored.Relic == "" && stored.Score == 100,
                            "The backend must retain its existing canonical gift-history repair before preparation.");
                        string afterConsume = PlayerPrefs.GetString(key);
                        var mismatches = new List<string>();
                        VerifyPreparedGiftRecord(stored, original, added, relic, mismatches);
                        Require(mismatches.Count == 0 && PlayerPrefs.GetString(key) == afterConsume,
                            "A reloaded legacy start must retain its independently expected bonus without rewriting stored originals.");
                        var reloaded = GreedLastMockBackend.CreatePersistenceTestBackendForEditor(key);
                        Require(reloaded.LoadLobby().SaveSlotOccupied[slot] == (use == 0),
                            "Legacy reloads must preserve one remaining use, then the automatically emptied slot.");
                        if (use == 1)
                            Require(!reloaded.TryConsumeSelectedSaveLoadout(out _, out _, out _), "A legacy slot must not revive a third use on reload.");
                        starts++;
                    }
                }
            }
            finally
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            foreach (string key in keys) Require(!PlayerPrefs.HasKey(key), "The owned legacy preparation test keys must be removed.");
            return starts;
        }

        private static int VerifyAuthoritativeHistoryPersistence(string[] gifts, string[] relics)
        {
            string prefix = GreedLastMockBackend.PersistenceTestKeyPrefix + "authoritative-history-" + Guid.NewGuid().ToString("N");
            var keys = new List<string>();
            int starts = 0;
            try
            {
                foreach (string history in gifts)
                foreach (string primary in gifts)
                {
                    if (history == primary) continue;
                    foreach (string added in gifts)
                    foreach (string relic in relics)
                    {
                        string key = prefix + "." + keys.Count;
                        Require(!PlayerPrefs.HasKey(key), "Authoritative history reloads must own fresh test keys.");
                        keys.Add(key);
                        var record = new GreedLastRunRecord(true, 100, 3, 0, 0, 0, 0, 0, 0,
                            20f, "authoritative-history-control", "", primary, "", history, "");
                        var backend = GreedLastMockBackend.CreatePersistenceTestBackendForEditor(key);
                        backend.RegisterClear(record);
                        int slot = (keys.Count - 1) % 3;
                        backend.SelectSaveLoadoutSlot(slot);
                        backend.ConfirmSaveLoadout();
                        for (int use = 0; use < 2; use++)
                        {
                            backend = GreedLastMockBackend.CreatePersistenceTestBackendForEditor(key);
                            backend.SelectSaveLoadoutSlot(slot);
                            Require(backend.TryConsumeSelectedSaveLoadout(out GreedLastRunRecord stored, out _, out _, added, relic)
                                && stored.PrimaryGift == primary && stored.ChoiceSummary == history && stored.Relic == "" && stored.Score == 100,
                                "Save/reload must preserve authoritative history without rewriting its older primary field.");
                            string afterConsume = PlayerPrefs.GetString(key);
                            var mismatches = new List<string>();
                            VerifyPreparedGiftRecord(stored, history, added, relic, mismatches);
                            Require(mismatches.Count == 0 && PlayerPrefs.GetString(key) == afterConsume,
                                "Reloaded preparation must agree on bonuses/stacks without rewriting stored originals.");
                            var reloaded = GreedLastMockBackend.CreatePersistenceTestBackendForEditor(key);
                            Require(reloaded.LoadLobby().SaveSlotOccupied[slot] == (use == 0),
                                "Authoritative history use counts must survive reload then automatically empty at the second use.");
                            if (use == 1)
                                Require(!reloaded.TryConsumeSelectedSaveLoadout(out _, out _, out _),
                                    "An authoritative history slot must not accept a third use after reload.");
                            starts++;
                        }
                    }
                }
            }
            finally
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            foreach (string key in keys) Require(!PlayerPrefs.HasKey(key), "Owned authoritative history keys must be removed.");
            return starts;
        }

        [MenuItem("Greed Last/Run Mixed Choice Pair Check")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Mixed choice checks require Edit mode.");
            RunLegacyPreparationCheck();
            RunGiftStackBoundaryCheck();
            int[,] matrix = BuildMatrix();
            Require(CoversEveryPair(matrix), "The authored matrix must cover all nine values of every choice pair.");
            var duplicate = (int[,])matrix.Clone();
            for (int row = 0; row < duplicate.GetLength(0); row++) duplicate[row, 9] = duplicate[row, 0];
            Require(!CoversEveryPair(duplicate), "Coverage validation must reject a duplicated choice column.");
            duplicate = (int[,])matrix.Clone();
            duplicate[0, 0] = 3;
            Require(!CoversEveryPair(duplicate), "Coverage validation must reject out-of-range choices.");
            int clears = 0, starts = 0;
            foreach (int accuracy in new[] { 0, 1, 2, 3 })
            for (int row = 0; row < matrix.GetLength(0); row++)
            {
                VerifyPath(matrix, row, accuracy, ref starts);
                clears++;
            }
            int failures = 0;
            for (int row = 0; row < matrix.GetLength(0); row++)
            {
                VerifyNaturalFailure(matrix, row);
                failures++;
            }
            Require(clears == 108 && starts == 216 && failures == 27, "Every mixed path and negative control must finish.");
            Debug.Log("Greed mixed choice pairs passed: 27 rows cover all 45 choice pairs / 405 pair values, "
                + "108 actual normal clears (exact/Good/mixed/one miss), 1620 clear judgements, 864 clear choices, "
                + "27 natural no-input failures, 216 prepared infinite starts and first traps, "
                + "one save/two uses/automatic clear, third-use rejection and live last-use preservation. "
                + "Memory-only backends and synthetic core clocks; not 216 full infinite runs or native input/device proof.");
        }

        [MenuItem("Greed Last/Run Prepared Gift Stack Boundary Check")]
        public static void RunGiftStackBoundaryCheck()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Gift stack boundaries require Edit mode.");
            string[] gifts = { "집중 축", "생존 축", "연쇄 축" };
            string[] starts = { "박자 감각", "안정 호흡", "고점 본능" };
            string[] routes = { "안정 루트", "변주 루트", "압박 루트" };
            int[] healthByCount = { 0, 1, 2, 2, 2 }, focusByCount = { 0, 2, 3, 3, 3 };
            int[] comboByCount = { 0, 2, 4, 5, 5 }, scoreByCount = { 0, 60, 120, 180, 180 };
            int cases = 0, distributions = 0;
            for (int focus = 0; focus <= 3; focus++)
            for (int survival = 0; survival <= 3 - focus; survival++)
            {
                int chain = 3 - focus - survival;
                distributions++;
                for (int routeMask = 0; routeMask < 8; routeMask++)
                for (int start = 0; start < starts.Length; start++)
                for (int added = 0; added < gifts.Length; added++)
                for (int reverse = 0; reverse < 2; reverse++)
                {
                    var history = new List<string>();
                    int[] counts = { focus, survival, chain };
                    for (int gift = 0; gift < gifts.Length; gift++)
                        for (int i = 0; i < counts[gift]; i++) history.Add(gifts[gift]);
                    if (reverse != 0) history.Reverse();
                    string primary = history[history.Count - 1];
                    for (int route = 0; route < routes.Length; route++)
                        if ((routeMask & (1 << route)) != 0) history.Add(routes[route]);
                    string summary = string.Join(" / ", history);
                    var stored = new GreedLastRunRecord(true, 100, 3, 0, 0, 0, 0, 0, 0,
                        20f, "prepared-stack-boundary", starts[start], primary, "", summary, "");
                    var prepared = GreedLastRunCore.CreatePreparedInfiniteLoadout(stored, gifts[added], "황금 박동");
                    counts[added]++;
                    int expectedHealth = 3 + Math.Min(2, healthByCount[counts[1]] + (start == 1 ? 1 : 0)
                        + ((routeMask & 1) != 0 ? 1 : 0));
                    int expectedFocus = Math.Min(3, focusByCount[counts[0]] + (start == 0 ? 1 : 0)
                        + ((routeMask & 2) != 0 ? 1 : 0));
                    int expectedCombo = Math.Min(5, comboByCount[counts[2]] + ((routeMask & 4) != 0 ? 1 : 0));
                    int expectedScore = Math.Min(300, 10 + scoreByCount[counts[2]] + (start == 2 ? 80 : 0)
                        + ((routeMask & 4) != 0 ? 50 : 0));
                    var core = new GreedLastRunCore();
                    GreedLastRunSnapshot run = default;
                    core.SnapshotChanged += value => run = value;
                    try
                    {
                        core.EnterInfiniteRun(prepared);
                        string context = "counts=" + string.Join(",", counts) + " routes=" + routeMask
                            + " start=" + start + " reverse=" + reverse;
                        Require(run.Health == expectedHealth && run.Score == expectedScore && run.Combo == expectedCombo
                            && run.Focus == (expectedFocus == 3 ? 0 : expectedFocus)
                            && run.FocusStateActive == (expectedFocus == 3), "Prepared gift cap boundary differs: " + context);
                        Require(run.FocusGiftStacks == counts[0] && run.SurvivalGiftStacks == counts[1]
                            && run.ChainGiftStacks == counts[2], "Prepared gift history counts differ: " + context);
                        Require(stored.ChoiceSummary == summary && stored.PrimaryGift == primary && stored.Relic == ""
                            && prepared.PrimaryGift == primary && prepared.Relic == "황금 박동",
                            "Preparation must preserve the original while adding only the run-local gift/relic: " + context);
                    }
                    finally { core.Exit(); }
                    cases++;
                }
            }
            Require(distributions == 10 && cases == 1440, "All authored gift-count boundary controls must finish.");
            Debug.Log("Greed prepared gift stack boundaries passed: ten three-gift count distributions, eight route-presence masks, "
                + "three start gifts, three preparation gifts and two history orders; 1440 synthetic core starts with independent "
                + "health/focus/combo/score cap tables and restored stack counts. Fixed score/no accuracy or growth bonus, one relic; "
                + "not normal clears, all choice permutations, persisted saves, complete infinite runs or native input/device proof.");
        }

        private static int[,] BuildMatrix()
        {
            // Distinct projective directions over F3 give pairwise coverage without 3^10 full paths.
            int[,] directions = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 }, { 1, 1, 0 }, { 1, 2, 0 },
                { 1, 0, 1 }, { 1, 0, 2 }, { 0, 1, 1 }, { 0, 1, 2 }, { 1, 1, 1 } };
            var matrix = new int[27, 10];
            for (int row = 0; row < 27; row++)
            for (int column = 0; column < 10; column++)
                matrix[row, column] = (row / 9 * directions[column, 0]
                    + row / 3 % 3 * directions[column, 1] + row % 3 * directions[column, 2]) % 3;
            return matrix;
        }

        private static bool CoversEveryPair(int[,] matrix)
        {
            for (int row = 0; row < matrix.GetLength(0); row++)
            for (int column = 0; column < matrix.GetLength(1); column++)
                if (matrix[row, column] < 0 || matrix[row, column] >= 3) return false;
            for (int first = 0; first < matrix.GetLength(1); first++)
            for (int second = first + 1; second < matrix.GetLength(1); second++)
            {
                var pairs = new HashSet<int>();
                for (int row = 0; row < matrix.GetLength(0); row++)
                    pairs.Add(matrix[row, first] * 3 + matrix[row, second]);
                if (pairs.Count != 9) return false;
            }
            return true;
        }

        private static void VerifyPath(int[,] matrix, int row, int accuracy, ref int starts)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            float clock = Time.realtimeSinceStartup;
            core.Enter();
            int choices = 0, judgements = 0;
            GreedLastChoiceKind[] order = { GreedLastChoiceKind.StartGift, GreedLastChoiceKind.Node,
                GreedLastChoiceKind.Gift, GreedLastChoiceKind.Node, GreedLastChoiceKind.Gift,
                GreedLastChoiceKind.Relic, GreedLastChoiceKind.Node, GreedLastChoiceKind.Gift };
            string context = "row=" + row + " accuracy=" + accuracy;
            try
            {
                for (int step = 0; !run.Stopped && step < 100; step++)
                {
                    if (run.ChoiceActive)
                    {
                        Require(choices < order.Length && run.ChoiceKind == order[choices], "Unexpected choice order: " + context);
                        core.HandleInput((GreedLastRunChannel)(matrix[row, choices] + 1), clock += 0.1f);
                        choices++;
                        continue;
                    }
                    if (run.StartCountdownActive) { core.Tick(clock += 2f); core.Tick(clock += 1f); }
                    if (!run.ActivePattern) core.RequestNextPattern(clock += 2f);
                    Require(run.ActivePattern && !run.CountdownActive, "Mixed paths must reach authored traps: " + context);
                    bool exact = accuracy == 0 || accuracy == 3 || accuracy == 2 && judgements % 2 == 0;
                    float delta = exact ? 0f : (run.Pattern.SuccessWindowSeconds + run.Pattern.GoodWindowSeconds) * 0.5f;
                    clock += run.Pattern.CoreSeconds + delta - run.ElapsedSeconds - core.InputTimingOffsetSeconds;
                    GreedLastRunChannel channel = accuracy == 3 && judgements == 4
                        ? (GreedLastRunChannel)((int)run.Pattern.ResponseChannel % 3 + 1) : run.Pattern.ResponseChannel;
                    core.HandleInput(channel, clock);
                    judgements++;
                }
                int expectedMiss = accuracy == 3 ? 1 : 0;
                int traps = GreedLastRunCore.NormalCoursePatternCount;
                int expectedExact = accuracy == 1 ? 0 : accuracy == 2 ? (traps + 1) / 2 : traps - expectedMiss;
                Require(core.CanExitAfterClear && run.EscapeSucceeded && run.SaveEligible && run.Health > 0
                    && choices == 8 && judgements == traps && run.SuccessCount == expectedExact
                    && run.GoodCount == traps - expectedExact - expectedMiss && run.MissCount == expectedMiss,
                    "Every mixed path must finish the real core, including all-Good survival: " + context);
                var backend = new GreedLastMockBackend(loadPersistedData: false, persistData: false);
                backend.RegisterClear(core.CreateRunRecord());
                backend.SelectSaveLoadoutSlot(row % 3);
                backend.ConfirmSaveLoadout();
                Require(!backend.HasSaveLoadoutCandidate, "A mixed clear can be saved only once: " + context);
                backend.ConfirmSaveLoadout();
                string[] gifts = { "집중 축", "생존 축", "연쇄 축" };
                string[] relics = { "황금 박동", "사막의 잔상", "파라오의 각인" };
                string gift = gifts[matrix[row, 8]], relic = relics[matrix[row, 9]];
                for (int use = 0; use < 2; use++)
                {
                    Require(backend.TryConsumeSelectedSaveLoadout(out GreedLastRunRecord stored, out string detail,
                        out string error, gift, relic) && string.IsNullOrEmpty(error) && stored.IsValid
                        && string.IsNullOrEmpty(stored.Relic), "Mixed saved gifts must permit exactly two prepared starts: " + context);
                    GreedLastRunRecord prepared = GreedLastRunCore.CreatePreparedInfiniteLoadout(stored, gift, relic);
                    Require(prepared.Relic == relic && detail.Contains(GreedLastRunCore.BuildInfiniteLoadoutBonusPreview(prepared), StringComparison.Ordinal)
                        && detail.Contains(GreedLastRunCore.BuildInfiniteLoadoutStartStatePreview(prepared, 0, 0, 0), StringComparison.Ordinal),
                        "The actual prepared preview must describe this start, not the normal relic: " + context);
                    VerifyInfiniteStart(backend, prepared, use == 1, context);
                    starts++;
                }
            }
            finally { core.Exit(); }
        }

        private static void VerifyNaturalFailure(int[,] matrix, int row)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            core.Enter();
            float clock = Time.realtimeSinceStartup;
            int choices = 0;
            try
            {
                for (int step = 0; !run.Stopped && step < 100; step++)
                {
                    if (run.ChoiceActive)
                    {
                        Require(choices < 8, "Failure controls must not invent extra choices.");
                        core.HandleInput((GreedLastRunChannel)(matrix[row, choices++] + 1), clock += 0.1f);
                        continue;
                    }
                    if (run.StartCountdownActive) { core.Tick(clock += 2f); core.Tick(clock += 1f); }
                    if (!run.ActivePattern) core.RequestNextPattern(clock += 2f);
                    Require(run.ActivePattern, "Failure controls must reach real traps.");
                    clock += Mathf.Max(run.Pattern.HitSeconds,
                        run.Pattern.CoreSeconds + run.Pattern.GoodWindowSeconds - core.InputTimingOffsetSeconds) + 0.1f - run.ElapsedSeconds;
                    core.Tick(clock);
                }
                Require(run.Stopped && run.Health == 0 && run.MissCount >= 3
                    && run.SuccessCount == 0 && run.GoodCount == 0 && !core.CanExitAfterClear
                    && !run.SaveEligible && !core.CreateRunRecord().IsValid,
                    "Mixed choices must naturally fail without creating a clear candidate: row=" + row);
                var backend = new GreedLastMockBackend(loadPersistedData: false, persistData: false);
                backend.RegisterClear(core.CreateRunRecord());
                Require(backend.RegisterNormalAttempt(core.CreateNormalAttemptRecord(GreedLastRunAttemptOutcome.Failed))
                    && !backend.HasSaveLoadoutCandidate && !backend.TryConsumeSelectedSaveLoadout(out _, out _, out _),
                    "A failed attempt must remain a failure record, not a stored clear: row=" + row);
            }
            finally { core.Exit(); }
        }

        private static void VerifyInfiniteStart(GreedLastMockBackend backend, GreedLastRunRecord prepared, bool lastUse, string context)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            float clock = Time.realtimeSinceStartup;
            try
            {
                core.EnterInfiniteRun(prepared);
                Require(run.InfiniteMode && !run.Stopped && run.StartCountdownActive && run.Health > 0,
                    "Prepared mixed paths must begin their own countdown: " + context);
                core.Tick(clock += 2f);
                core.Tick(clock += 1f);
                if (!run.ActivePattern) core.RequestNextPattern(clock += 2f);
                Require(run.ActivePattern, "Prepared mixed paths must publish a first infinite trap: " + context);
                clock += run.Pattern.CoreSeconds - run.ElapsedSeconds - core.InputTimingOffsetSeconds;
                core.HandleInput(run.Pattern.ResponseChannel, clock);
                Require(run.SuccessCount == 1 && run.GoodCount == 0 && run.MissCount == 0 && !run.Stopped,
                    "Prepared mixed paths must resolve a real first trap: " + context);
                if (lastUse)
                {
                    Require(!backend.TryConsumeSelectedSaveLoadout(out _, out _, out _)
                        && run.InfiniteMode && !run.Stopped && run.SuccessCount == 1,
                        "A cleared slot must reject a third start without ending its active last-use run: " + context);
                }
            }
            finally { core.Exit(); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
