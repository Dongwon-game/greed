using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GreedLast.Editor
{
    public static class GreedLastPrototypeClockCheck
    {
        [MenuItem("Greed Last/Run Frame Clock Check")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Frame-clock checks require Edit mode.");
            VerifyCountdownOrigin();
            VerifyJudgementOrigin();
            VerifyFocusInputOrder();
            VerifyPauseInputOrder();
            VerifyPausePhaseBoundaries();
            VerifyBackgroundPresentationClock();
            VerifyCalibratedInputDeadlines();
            VerifyFrameInterruption();
            float[][] frames = { new[] { 1f / 30f }, new[] { 1f / 60f }, new[] { 1f / 120f }, new[] { 0.008f, 0.04f, 0.017f, 0.025f } };
            foreach (float[] frameSteps in frames) VerifyFrames(frameSteps);
            Debug.Log("Greed frame clock passed: 30/60/120 Hz and uneven synthetic ticks, one publication on trap creation, coherent elapsed/beat/core delta, judgement gaps/stagger, ignored countdown inputs and long-pause lead-in. No preferences or saved slots changed.");
        }

        [MenuItem("Greed Last/Run Frame Clock Check", true)]
        private static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Greed Last/Run Calibrated Input Deadline Check")]
        public static void VerifyCalibratedInputDeadlines()
        {
            Require(CanRun(), "Calibrated deadline checks require Edit mode.");
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var deck = (GreedLastPatternModel[])typeof(GreedLastRunCore)
                .GetField("patternDeck", fields).GetValue(new GreedLastRunCore());
            int cases = 0;
            foreach (GreedLastPatternModel source in deck)
            foreach (int mode in new[] { 0, 1, 2, 3, 4, 5 })
            foreach (int growth in new[] { 0, 3 })
            foreach (float offset in new[] { -0.2f, -0.02f, 0f, 0.02f, 0.2f })
            {
                GreedLastRunSnapshot run = default;
                GreedLastRunCore Fresh()
                {
                    var core = new GreedLastRunCore();
                    core.ConfigureGrowth(growth, 0, growth);
                    core.SnapshotChanged += value => run = value;
                    core.RestartPractice(20f);
                    core.Tick(22f);
                    void Set(string name, object value) => typeof(GreedLastRunCore).GetField(name, fields).SetValue(core, value);
                    // Only isolated fixture state changes; never rewrite the personal calibration preference.
                    Set("inputTimingOffsetSeconds", offset);
                    Set("infiniteMode", mode >= 4);
                    Set("infiniteThreatTestOffset", mode == 5 ? 4 : 0);
                    Set("chapterIndex", mode == 2 ? 4 : 1);
                    Set("phase", mode == 3 ? GreedLastRunPhase.EscapeRunning : GreedLastRunPhase.RunPlaying);
                    Set("lastNode", mode == 1 ? "안정 루트" : mode == 2 ? "압박 루트" : string.Empty);
                    Set("devNextPatternOverride", source);
                    core.RequestNextPattern(23f);
                    Require(run.ActivePattern && run.Pattern.Channel == source.Channel,
                        "The deadline fixture must start the requested authored trap through the core.");
                    return core;
                }

                foreach (float deltaScale in new[] { 0f, 0.95f })
                {
                    GreedLastRunCore core = Fresh();
                    float delta = run.Pattern.GoodWindowSeconds * deltaScale;
                    float tapAt = 23f + run.Pattern.CoreSeconds - offset + delta;
                    float clock = 23f;
                    float step = cases % 3 == 0 ? 1f / 30f : cases % 3 == 1 ? 1f / 60f : 1f / 120f;
                    while (clock + step < tapAt) core.Tick(clock += step);
                    core.Tick(tapAt);
                    Require(run.ActivePattern && run.MissCount == 0,
                        $"A valid calibrated tap must survive preceding frame ticks: {source.PatternId}, mode={mode}, growth={growth}, offset={offset}, delta={delta}, elapsed={run.ElapsedSeconds}, reason={run.MissReason}.");
                    int beforeScore = run.Score;
                    core.HandleInput(run.Pattern.ResponseChannel, tapAt);
                    Require(run.LastResult == (deltaScale == 0f ? GreedLastJudgementResult.Success : GreedLastJudgementResult.Good)
                        && run.LastJudgementScoreGain == run.Score - beforeScore
                        && Mathf.Abs(run.LastInputTimingDeltaSeconds - delta) < 0.00001f,
                        "Preserving a calibrated input window must not change its result, actual reward or signed timing.");
                    core.HandleInput(source.ResponseChannel, tapAt);
                    Require(run.SuccessCount + run.GoodCount == 1 && run.MissCount == 0,
                        "An extended deadline must still resolve exactly one tap.");
                    cases++;
                }

                GreedLastRunCore timeoutCore = Fresh();
                float deadline = Mathf.Max(run.Pattern.HitSeconds,
                    run.Pattern.CoreSeconds + run.Pattern.GoodWindowSeconds - offset);
                int health = run.Health;
                timeoutCore.Tick(23f + deadline - 0.001f);
                Require(run.ActivePattern && run.Health == health && run.MissCount == 0,
                    "No-input resolution must wait for both authored impact and the calibrated late Good edge.");
                timeoutCore.Tick(23f + deadline + 0.001f);
                Require(!run.ActivePattern && run.MissCount == 1 && run.MissReason == "no_input"
                    && !run.HasJudgedInputTiming && run.Health == health - 1,
                    "Passing the complete calibrated window without a tap must charge one real no-input miss.");
                cases++;
            }
            Debug.Log($"Greed calibrated deadlines passed: {cases} exact/late-Good/no-input cases across the authored deck, six tempo/route modes, timing growth and five offsets; 30/60/120 Hz preceding ticks. No personal preferences changed.");
        }

        [MenuItem("Greed Last/Run Focus Input Clock Check")]
        public static void VerifyFocusInputOrder()
        {
            Require(CanRun(), "Focus clock checks require Edit mode.");
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            bool hadCalibration = PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey);
            float calibration = PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f);
            int cases = 0, activations = 0, extensions = 0, misses = 0, terminals = 0;
            foreach (int mode in new[] { 0, 1, 2 })
            foreach (float gap in new[] { 1f / 30f, 0.249f, 0.49f })
            {
                var cores = new[] { new GreedLastRunCore(), new GreedLastRunCore() };
                var runs = new GreedLastRunSnapshot[2];
                float clock = Time.realtimeSinceStartup + 1f;
                for (int i = 0; i < cores.Length; i++)
                {
                    int index = i;
                    typeof(GreedLastRunCore).GetField("inputTimingOffsetSeconds", fields).SetValue(cores[i], 0f);
                    cores[i].SnapshotChanged += value => runs[index] = value;
                    if (mode == 0) cores[i].RestartPractice(clock);
                    else if (mode == 1)
                    {
                        cores[i].Enter();
                        cores[i].HandleInput(GreedLastRunChannel.Center, clock);
                    }
                    else cores[i].EnterInfiniteRun();
                }
                void TickBoth(float at)
                {
                    cores[0].Tick(at);
                    cores[1].Tick(at);
                    clock = at;
                }
                // Infinite entry reads real time separately; compare only after a common countdown finish.
                TickBoth(Mathf.Max(clock, Time.realtimeSinceStartup) + 2f);
                Require(!runs[0].CountdownActive && !runs[1].CountdownActive
                    && !runs[0].ActivePattern && !runs[1].ActivePattern,
                    "Paired focus fixtures must share a published countdown finish before timed comparisons.");
                int trapLimit = mode == 1 ? GreedLastRunCore.NormalCoursePatternCount : 24;
                for (int step = 0; step < trapLimit && !runs[0].Stopped; step++)
                {
                    for (int wait = 0; !runs[0].ActivePattern && wait < 1000; wait++)
                    {
                        if (runs[0].ChoiceActive)
                        {
                            cores[0].HandleInput(GreedLastRunChannel.Right, clock);
                            cores[1].HandleInput(GreedLastRunChannel.Right, clock);
                        }
                        TickBoth(clock + 0.01f);
                    }
                    Require(runs[0].ActivePattern && runs[1].ActivePattern
                        && runs[0].Pattern.PatternId == runs[1].Pattern.PatternId,
                        $"Focus order fixtures must reach the same trap through ordinary public progression: mode={mode},"
                            + $" step={step}, gap={gap}, clock={clock}, active={runs[0].ActivePattern}/{runs[1].ActivePattern},"
                            + $" stopped={runs[0].Stopped}/{runs[1].Stopped}, phase={runs[0].Phase}/{runs[1].Phase},"
                            + $" pattern={runs[0].Pattern.PatternId}/{runs[1].Pattern.PatternId}.");
                    float at = clock + runs[0].Pattern.CoreSeconds - runs[0].ElapsedSeconds;
                    if (step == 3) at += (runs[0].Pattern.SuccessWindowSeconds + runs[0].Pattern.GoodWindowSeconds) * 0.5f;
                    float before = at - gap;
                    while (clock < before - 0.0001f) TickBoth(Mathf.Min(before, clock + 0.01f));
                    Require(at - clock <= 0.5f && at - clock > 0f,
                        "The compared input frame must be inside the ordinary half-second interaction budget.");
                    GreedLastRunSnapshot prior = runs[0];
                    GreedLastRunChannel channel = step == 4 || (mode == 2 && (step == 8 || step == 12))
                        ? (runs[0].Pattern.ResponseChannel == GreedLastRunChannel.Left ? GreedLastRunChannel.Right : GreedLastRunChannel.Left)
                        : runs[0].Pattern.ResponseChannel;
                    // Compare app-first and EventSystem-first delivery at exactly the same public time.
                    cores[0].Tick(at);
                    cores[0].HandleInput(channel, at);
                    cores[1].HandleInput(channel, at);
                    cores[1].Tick(at);
                    clock = at;
                    GreedLastRunSnapshot a = runs[0], b = runs[1];
                    Require(Mathf.Abs(a.FocusStateRemainingSeconds - b.FocusStateRemainingSeconds) < 0.001f
                        && Mathf.Abs(a.Distance - b.Distance) < 0.001f
                        && Mathf.Abs(a.FocusStateActiveSeconds - b.FocusStateActiveSeconds) < 0.001f
                        && a.FocusStateActivationCount == b.FocusStateActivationCount
                        && a.Score == b.Score && a.Health == b.Health && a.Focus == b.Focus
                        && a.Phase == b.Phase && a.Stopped == b.Stopped
                        && a.SuccessCount == b.SuccessCount && a.GoodCount == b.GoodCount && a.MissCount == b.MissCount,
                        $"Focus timing must not depend on input/update order. mode={mode}, step={step}, gap={gap}, "
                            + $"remaining={a.FocusStateRemainingSeconds}/{b.FocusStateRemainingSeconds}, "
                            + $"active={a.FocusStateActiveSeconds}/{b.FocusStateActiveSeconds}, score={a.Score}/{b.Score}, "
                            + $"distance={a.Distance}/{b.Distance}, phase={a.Phase}/{b.Phase}.");
                    if (a.FocusStateActivationCount > prior.FocusStateActivationCount) activations++;
                    if (prior.FocusStateActive && a.LastResult == GreedLastJudgementResult.Success) extensions++;
                    if (a.LastResult == GreedLastJudgementResult.Miss) misses++;
                    cases++;
                }
                Require(runs[0].Stopped && runs[1].Stopped,
                    "Each clock-order course must reach an ordinary practice/normal finish or natural infinite failure.");
                terminals++;
                foreach (GreedLastRunCore core in cores) core.Exit();
            }
            Require(activations >= 9 && extensions >= 3 && misses >= 6 && terminals == 9,
                "Focus clock coverage must include genuine activations, active successes and damage in all frame gaps.");
            Require(PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey) == hadCalibration
                && PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f).Equals(calibration),
                "Focus order checks must leave personal correction unchanged.");
            Debug.Log($"Greed focus input order passed: {cases} paired judgements, {activations} activations, "
                + $"{extensions} active successes, {misses} damage cases and {terminals} terminal distance comparisons "
                + "across practice/normal/infinite and three frame gaps. "
                + "Public synthetic core progression, neutral transient calibration only; no private gameplay clocks, persistence or hardware claim.");
        }

        [MenuItem("Greed Last/Run Pause Input Clock Check")]
        public static void VerifyPauseInputOrder()
        {
            Require(CanRun(), "Pause clock checks require Edit mode.");
            bool hadCalibration = PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey);
            float calibration = PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f);
            int cases = 0;
            foreach (bool infinite in new[] { false, true })
            foreach (bool background in new[] { false, true })
            foreach (float gap in new[] { 1f / 30f, 0.249f, 0.49f })
            {
                var cores = new[] { new GreedLastRunCore(), new GreedLastRunCore() };
                var runs = new GreedLastRunSnapshot[2];
                float clock = Time.realtimeSinceStartup + 1f;
                for (int i = 0; i < cores.Length; i++)
                {
                    int index = i;
                    typeof(GreedLastRunCore).GetField("inputTimingOffsetSeconds", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(cores[i], 0f);
                    cores[i].SnapshotChanged += value => runs[index] = value;
                    if (infinite) cores[i].EnterInfiniteRun();
                    else { cores[i].Enter(); cores[i].HandleInput(GreedLastRunChannel.Center, clock); }
                }
                void TickBoth(float at)
                { foreach (GreedLastRunCore core in cores) core.Tick(at); clock = at; }
                TickBoth(Mathf.Max(clock, Time.realtimeSinceStartup) + 2f);
                Require(!runs[0].CountdownActive && !runs[1].CountdownActive
                    && !runs[0].ActivePattern && !runs[1].ActivePattern,
                    "Paired pause fixtures must share a published countdown finish before timed comparisons.");
                for (int wait = 0; !(runs[0].FocusStateActive && runs[0].ActivePattern) && wait < 10000; wait++)
                {
                    Require(!runs[0].Stopped, "The pause fixture must reach a live focus state through ordinary play.");
                    if (runs[0].ChoiceActive)
                        foreach (GreedLastRunCore core in cores) core.HandleInput(GreedLastRunChannel.Right, clock);
                    else if (runs[0].ActivePattern)
                    {
                        float target = clock + runs[0].Pattern.CoreSeconds - runs[0].ElapsedSeconds;
                        while (clock < target - 0.0001f) TickBoth(Mathf.Min(target, clock + 0.01f));
                        for (int i = 0; i < cores.Length; i++) cores[i].HandleInput(runs[i].Pattern.ResponseChannel, target);
                    }
                    TickBoth(clock + 0.01f);
                }
                Require(runs[0].FocusStateActive && runs[0].ActivePattern && runs[1].ActivePattern,
                    "Pause comparisons require an earned focus state and a fresh live trap.");
                float at = clock + Mathf.Min(gap, runs[0].Pattern.CoreSeconds - runs[0].ElapsedSeconds - 0.01f);
                Require(at > clock, "The paired pause must precede the trap target.");
                void Pause(int i)
                { if (background) cores[i].PauseForAppBackground(at); else cores[i].TogglePause(at); }
                GreedLastRunSnapshot beforePause = runs[0];
                if (!background) cores[0].Tick(at);
                Pause(0);
                Pause(1);
                cores[1].Tick(at);
                if (background)
                    Require(runs[0].Distance == beforePause.Distance
                        && runs[0].FocusStateRemainingSeconds == beforePause.FocusStateRemainingSeconds
                        && runs[0].FocusStateActiveSeconds == beforePause.FocusStateActiveSeconds,
                        "Background loss must preserve the last presented movement/focus instead of charging unseen time.");
                void Compare(string stage)
                {
                    GreedLastRunSnapshot a = runs[0], b = runs[1];
                    Require(a.Paused == b.Paused && a.ActivePattern == b.ActivePattern
                        && a.Pattern.PatternId == b.Pattern.PatternId && a.Health == b.Health && a.Score == b.Score
                        && a.MissCount == b.MissCount && Mathf.Abs(a.Distance - b.Distance) < 0.001f
                        && Mathf.Abs(a.FocusStateRemainingSeconds - b.FocusStateRemainingSeconds) < 0.001f
                        && Mathf.Abs(a.FocusStateActiveSeconds - b.FocusStateActiveSeconds) < 0.001f
                        && Mathf.Abs(a.ElapsedSeconds - b.ElapsedSeconds) < 0.001f,
                        $"Pause must not depend on input/update order: {stage}, infinite={infinite}, background={background}, "
                            + $"gap={gap}, distance={a.Distance}/{b.Distance}, focus={a.FocusStateRemainingSeconds}/{b.FocusStateRemainingSeconds}.");
                }
                Compare("pause");
                GreedLastRunSnapshot frozen = runs[0];
                TickBoth(at + 25f);
                Compare("suspended");
                Require(runs[0].Distance == frozen.Distance && runs[0].FocusStateRemainingSeconds == frozen.FocusStateRemainingSeconds,
                    "Suspended wall time must not charge movement or focus.");
                foreach (GreedLastRunCore core in cores) core.TogglePause(clock);
                TickBoth(clock + 1.5f);
                Compare("resume");
                Require(!runs[0].Paused && runs[0].Distance == frozen.Distance,
                    "The resume countdown must preserve earned movement and focus.");
                float inputAt = clock + runs[0].Pattern.CoreSeconds - runs[0].ElapsedSeconds;
                while (clock < inputAt - 0.0001f) TickBoth(Mathf.Min(inputAt, clock + 0.01f));
                for (int i = 0; i < cores.Length; i++) cores[i].HandleInput(runs[i].Pattern.ResponseChannel, inputAt);
                Compare("fresh exact input");
                Require(runs[0].LastResult == GreedLastJudgementResult.Success && runs[0].MissCount == frozen.MissCount,
                    "The same resumed trap must still accept a fresh exact input once.");
                foreach (GreedLastRunCore core in cores) core.Exit();
                cases++;
            }
            Require(PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey) == hadCalibration
                && PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f).Equals(calibration),
                "Pause clock checks must leave personal correction unchanged.");
            Debug.Log($"Greed pause input order passed: {cases / 2} paired manual pauses and {cases / 2} last-presentation background controls, "
                + "three frame gaps, earned focus, 25-second suspension, ordinary lead-in and same-trap exact recovery. "
                + "Public synthetic core progression; neutral transient correction only, no personal writes or hardware claim.");
        }

        [MenuItem("Greed Last/Run Pause Phase Boundary Check")]
        public static void VerifyPausePhaseBoundaries()
        {
            Require(CanRun(), "Pause boundary checks require Edit mode.");
            int cases = 0;
            foreach (int boundary in new[] { 0, 1, 2, 3 })
            {
                var cores = new[] { new GreedLastRunCore(), new GreedLastRunCore() };
                var runs = new GreedLastRunSnapshot[2];
                float clock = Time.realtimeSinceStartup + 1f;
                int ticks = 0;
                for (int i = 0; i < cores.Length; i++)
                {
                    int index = i;
                    cores[i].SnapshotChanged += value => runs[index] = value;
                    cores[i].RestartPractice(clock);
                }
                void TickBoth(float at)
                {
                    Require(++ticks < 4000, $"Pause fixture exceeded its bounded progression: boundary={boundary}, "
                        + $"clock={clock}, next={at}, phase={runs[0].Phase}, active={runs[0].ActivePattern}, stopped={runs[0].Stopped}.");
                    foreach (GreedLastRunCore core in cores) core.Tick(at);
                    clock = at;
                }
                float at;
                if (boundary == 0) at = clock + runs[0].StartCountdownRemainingSeconds + 0.01f;
                else
                {
                    while (!runs[0].ActivePattern) TickBoth(clock + 0.01f);
                    if (boundary == 3)
                    {
                        for (int trap = 0; trap < 2; trap++)
                        {
                            float target = clock + runs[0].Pattern.CoreSeconds - runs[0].ElapsedSeconds - runs[0].InputTimingOffsetSeconds;
                            while (clock < target - 0.0001f) TickBoth(Mathf.Min(target, clock + 0.01f));
                            for (int i = 0; i < cores.Length; i++) cores[i].HandleInput(runs[i].Pattern.ResponseChannel, target);
                            while (!runs[0].ActivePattern) TickBoth(clock + 0.01f);
                        }
                    }
                    if (boundary == 1 || boundary == 3)
                    {
                        at = clock + Mathf.Max(runs[0].Pattern.HitSeconds,
                            runs[0].Pattern.CoreSeconds + runs[0].Pattern.GoodWindowSeconds - runs[0].InputTimingOffsetSeconds) + 0.01f;
                        float before = at - 0.1f;
                        while (clock < before - 0.0001f) TickBoth(Mathf.Min(before, clock + 0.01f));
                    }
                    else
                    {
                        float target = clock + runs[0].Pattern.CoreSeconds - runs[0].ElapsedSeconds - runs[0].InputTimingOffsetSeconds;
                        for (int i = 0; i < cores.Length; i++)
                            cores[i].HandleInput(runs[i].Pattern.ResponseChannel, target);
                        clock = target;
                        at = clock + 0.9f;
                        float before = at - 0.1f;
                        while (clock < before - 0.0001f) TickBoth(Mathf.Min(before, clock + 0.01f));
                    }
                }
                cores[0].Tick(at);
                cores[0].TogglePause(at);
                cores[1].TogglePause(at);
                cores[1].Tick(at);
                GreedLastRunSnapshot a = runs[0], b = runs[1];
                Require(a.Paused == b.Paused && a.ActivePattern == b.ActivePattern && a.StartCountdownActive == b.StartCountdownActive
                    && a.Pattern.PatternId == b.Pattern.PatternId && a.Phase == b.Phase && a.Stopped == b.Stopped
                    && a.Score == b.Score && a.Health == b.Health && a.MissCount == b.MissCount
                    && Mathf.Abs(a.Distance - b.Distance) < 0.001f && Mathf.Abs(a.ElapsedSeconds - b.ElapsedSeconds) < 0.001f,
                    $"Pause boundary must not depend on command/update order: boundary={boundary}, active={a.ActivePattern}/{b.ActivePattern}, "
                        + $"phase={a.Phase}/{b.Phase}, miss={a.MissCount}/{b.MissCount}, distance={a.Distance}/{b.Distance}.");
                if (boundary == 0) Require(!a.StartCountdownActive && a.Paused, "A completed opening must not be paused as an unfinished countdown.");
                if (boundary == 1) Require(a.MissCount == 1 && !a.ActivePattern, "An expired input must resolve once before a visible pause.");
                if (boundary == 2) Require(a.ActivePattern && a.Paused, "A due next trap must start before the pause is captured.");
                if (boundary == 3) Require(a.Stopped && !a.Paused && a.MissCount == 1,
                    "A terminal timeout must keep its result, not open a pause or resurrect the final trap.");
                foreach (GreedLastRunCore core in cores) core.Exit();
                cases++;
            }
            Debug.Log($"Greed pause phase boundaries passed: {cases} paired opening/timeout/next-trap transitions. Public core time, no personal writes.");
        }

        [MenuItem("Greed Last/Run Background Presentation Clock Check")]
        public static void VerifyBackgroundPresentationClock()
        {
            Require(CanRun(), "Background presentation checks require Edit mode.");
            bool hadCalibration = PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey);
            float calibration = PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f);
            int cases = 0;
            foreach (bool infinite in new[] { false, true })
            foreach (int stage in new[] { 0, 1, 2, 3, 4, 5 })
            foreach (float gap in new[] { 1f / 30f, 0.249f, 0.49f, 0.75f })
            {
                var core = new GreedLastRunCore();
                GreedLastRunSnapshot run = default;
                core.SnapshotChanged += value => run = value;
                float clock = Time.realtimeSinceStartup + 1f;
                typeof(GreedLastRunCore).GetField("inputTimingOffsetSeconds", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(core, 0f);
                if (infinite) core.EnterInfiniteRun();
                else core.RestartPractice(clock);
                core.Tick(clock += 0.2f);
                if (stage > 0)
                {
                    core.Tick(clock += 1.5f);
                    core.Tick(clock += 0.3f);
                    Require(run.ActivePattern, "Background fixtures must reach a real trap before suspending it.");
                    core.Tick(clock += 0.05f);
                    if (stage == 2 || stage == 3)
                    {
                        float target = clock + run.Pattern.CoreSeconds - run.ElapsedSeconds;
                        core.Tick(target - 0.01f);
                        if (stage == 2) clock = target - 0.01f;
                        else
                        {
                            clock = target;
                            core.HandleInput(run.Pattern.ResponseChannel, clock);
                            Require(!run.ActivePattern && run.SuccessCount == 1,
                                "Post-input background loss must preserve a judgement published after the last Tick.");
                        }
                    }
                    if (stage == 4)
                    {
                        clock += 0.01f;
                        core.HandleInput(run.Pattern.ResponseChannel == GreedLastRunChannel.Left
                            ? GreedLastRunChannel.Right : GreedLastRunChannel.Left, clock);
                        Require(run.MissCount == 1 && run.StaggerRemainingSeconds > 0f,
                            "The background stagger case needs one real wrong-channel miss.");
                    }
                    if (stage == 5)
                    {
                        core.TogglePause(clock);
                        core.TogglePause(clock += 0.1f);
                        core.Tick(clock += 0.2f);
                        Require(run.ResumeCountdownActive, "The background resume case must have a visible countdown.");
                    }
                }
                GreedLastRunSnapshot frozen = run;
                clock += gap;
                if (gap > 0.5f)
                    Require(core.PauseForInterruptedFrame(clock), "A long unseen frame must use interruption recovery.");
                else core.PauseForAppBackground(clock);
                Require(run.Paused && !run.ResumeCountdownActive && run.ActivePattern == frozen.ActivePattern
                    && run.Pattern.PatternId == frozen.Pattern.PatternId && run.Health == frozen.Health
                    && run.Score == frozen.Score && run.MissCount == frozen.MissCount
                    && run.SuccessCount == frozen.SuccessCount && run.Distance == frozen.Distance
                    && run.FocusStateRemainingSeconds == frozen.FocusStateRemainingSeconds
                    && Mathf.Abs(run.ElapsedSeconds - frozen.ElapsedSeconds) < 0.0001f
                    && Mathf.Abs(run.StartCountdownRemainingSeconds - frozen.StartCountdownRemainingSeconds) < 0.0001f
                    && Mathf.Abs(run.StaggerRemainingSeconds - frozen.StaggerRemainingSeconds) < 0.0001f,
                    $"Background must freeze the last published gameplay, including short unshown gaps: infinite={infinite}, stage={stage}, gap={gap}, "
                        + $"elapsed={run.ElapsedSeconds}/{frozen.ElapsedSeconds}, opening={run.StartCountdownRemainingSeconds}/{frozen.StartCountdownRemainingSeconds}, "
                        + $"stagger={run.StaggerRemainingSeconds}/{frozen.StaggerRemainingSeconds}.");
                core.Tick(clock += 25f);
                core.TogglePause(clock);
                core.Tick(clock += 1.5f);
                Require(!run.Paused && run.Distance == frozen.Distance && run.Health == frozen.Health
                    && run.SuccessCount == frozen.SuccessCount && run.MissCount == frozen.MissCount,
                    "Background recovery must not charge hidden time or repeat a published judgement.");
                if (frozen.ActivePattern)
                {
                    Near(run.ElapsedSeconds, frozen.ElapsedSeconds - 0.65f, "Background same-trap lead-in");
                    float target = clock + run.Pattern.CoreSeconds - run.ElapsedSeconds;
                    int recoveryTicks = 0;
                    while (clock < target - 0.0001f)
                    {
                        float next = Mathf.Min(target, clock + 0.01f);
                        Require(++recoveryTicks <= 2000 && next > clock,
                            "Background recovery fixture must make bounded clock progress, not wait indefinitely.");
                        core.Tick(clock = next);
                    }
                    core.HandleInput(run.Pattern.ResponseChannel, target);
                    Require(run.LastResult == GreedLastJudgementResult.Success
                        && run.SuccessCount == frozen.SuccessCount + 1 && run.MissCount == frozen.MissCount,
                        "A frozen trap must accept one fresh exact input after the ordinary resume buffer.");
                }
                else if (frozen.StartCountdownActive)
                    Near(run.StartCountdownRemainingSeconds, frozen.StartCountdownRemainingSeconds, "Background opening recovery");
                else
                    Near(run.StaggerRemainingSeconds, frozen.StaggerRemainingSeconds, "Background resolved stagger recovery");
                core.Exit();
                cases++;
            }
            Require(PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey) == hadCalibration
                && PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f).Equals(calibration),
                "Background presentation checks must not change personal calibration.");
            Debug.Log($"Greed background presentation clock passed: {cases} opening/live/late-trap/post-input/stagger/resume cases, "
                + "short callbacks and long post-input frames, 25-second suspension and fresh exact recovery. Public synthetic core progression; no personal writes or hardware claim.");
        }

        [MenuItem("Greed Last/Run Frame Interruption Check")]
        public static void VerifyFrameInterruption()
        {
            Require(CanRun(), "Frame interruption checks require Edit mode.");
            foreach (int mode in new[] { 0, 1, 2, 3 })
            foreach (float gap in new[] { 0.501f, 0.75f, 30f, 3600f })
            {
                var core = new GreedLastRunCore();
                GreedLastRunSnapshot run = default;
                core.SnapshotChanged += value => run = value;
                float clock = 16f;
                core.RestartPractice(clock);
                if (mode != 0)
                {
                    core.Tick(clock += 2f);
                    core.RequestNextPattern(clock += 1f);
                    core.FillFocusForTest();
                    core.Tick(clock += 0.125f);
                    if (mode == 2) core.HandleInput(run.Pattern.ResponseChannel,
                        clock += run.Pattern.CoreSeconds - run.ElapsedSeconds - core.InputTimingOffsetSeconds);
                }
                if (mode == 3)
                {
                    core.TogglePause(clock);
                    core.TogglePause(clock);
                    core.Tick(clock += 0.125f);
                }
                GreedLastRunSnapshot frozen = run;
                float lastElapsed = run.ElapsedSeconds;
                float lastOpening = run.StartCountdownRemainingSeconds;
                Require(core.PauseForInterruptedFrame(clock += gap) && run.Paused && !run.ResumeCountdownActive,
                    "A large interactive frame gap must pause an opening, live trap, inter-trap gap or resume.");
                Require(run.ActivePattern == frozen.ActivePattern && run.Pattern.PatternId == frozen.Pattern.PatternId
                    && run.ElapsedSeconds == lastElapsed && run.StartCountdownRemainingSeconds == lastOpening
                    && run.Health == frozen.Health && run.Score == frozen.Score && run.MissCount == frozen.MissCount
                    && run.Distance == frozen.Distance && run.FocusStateRemainingSeconds == frozen.FocusStateRemainingSeconds
                    && run.FocusStateActiveSeconds == frozen.FocusStateActiveSeconds,
                    "Interrupting an unseen frame must preserve the complete last presented gameplay state.");
                Require(!core.PauseForInterruptedFrame(clock += gap),
                    "An idle pause must not repeatedly publish interruption messages.");
                core.TogglePause(clock);
                Require(run.ResumeCountdownActive, "A frame interruption must use the normal explicit resume action.");
                core.Tick(clock += 1.5f);
                Require(!run.Paused && run.Health == frozen.Health && run.Score == frozen.Score
                    && run.Distance == frozen.Distance && run.MissCount == frozen.MissCount,
                    "Resuming after a frame gap must not charge suspended movement, focus or damage.");
                if (frozen.ActivePattern) Near(run.ElapsedSeconds, lastElapsed - 0.65f, "Interrupted trap lead-in");
            }

            var ordinary = new GreedLastRunCore();
            GreedLastRunSnapshot value = default;
            ordinary.SnapshotChanged += snapshot => value = snapshot;
            ordinary.RestartPractice(16f);
            ordinary.Tick(18f);
            ordinary.RequestNextPattern(19f);
            ordinary.Tick(19f);
            Require(!ordinary.PauseForInterruptedFrame(19.5f), "The exact half-second threshold must not pause a frame.");
            ordinary.Tick(19.5f);
            Require(!value.Paused && value.ElapsedSeconds == 0.5f, "An accepted frame must retain ordinary progression.");
            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 18f })
                Require(!ordinary.PauseForInterruptedFrame(invalid), "Invalid or reversed timestamps must not fabricate a gap.");
            ordinary.Enter();
            Require(value.ChoiceActive && !ordinary.PauseForInterruptedFrame(10000f),
                "A choice menu must remain a menu after a long idle interval.");
            Debug.Log("Greed frame interruption passed: 16 opening/live/gap/resume cases, 0.501-second to one-hour synthetic interruptions, frozen gameplay and ordinary lead-in, exact threshold, invalid time rejection and choice isolation. Tick remains independently controllable by fixtures.");
        }

        public static void VerifyCountdownOrigin()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Frame-clock checks require Edit mode.");
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            float clock = Time.realtimeSinceStartup + 3600f;
            core.RestartPractice(clock);
            Near(run.StartCountdownRemainingSeconds, 1.4f, "Opening countdown origin");
        }

        public static void VerifyJudgementOrigin()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Frame-clock checks require Edit mode.");
            for (int outcome = 0; outcome < 4; outcome++)
            {
                var core = new GreedLastRunCore();
                GreedLastRunSnapshot run = default;
                int publications = 0;
                core.SnapshotChanged += value => { run = value; publications++; };
                float clock = Time.realtimeSinceStartup + 3600f;
                core.RestartPractice(clock);
                core.HandleInput(GreedLastRunChannel.Center, clock += 0.2f);
                Near(run.StartCountdownRemainingSeconds, 1.2f, "Ignored opening input countdown");
                core.Tick(clock += 2f);
                core.Tick(clock += 0.3f);
                Require(run.ActivePattern, "Judgement clock fixture needs an active practice trap.");
                GreedLastPatternModel pattern = run.Pattern;
                float signedDelta = outcome == 1 ? -(pattern.SuccessWindowSeconds + pattern.GoodWindowSeconds) * 0.5f : 0f;
                float elapsed = outcome == 3 ? Mathf.Max(pattern.HitSeconds,
                    pattern.CoreSeconds + pattern.GoodWindowSeconds - core.InputTimingOffsetSeconds) + 0.05f
                    : pattern.CoreSeconds + signedDelta - core.InputTimingOffsetSeconds;
                clock += elapsed;
                int health = run.Health;
                int before = publications;
                if (outcome == 3) core.Tick(clock);
                else core.HandleInput(outcome == 2 ? GreedLastRunChannel.None : pattern.ResponseChannel, clock);
                GreedLastJudgementResult expected = outcome == 0 ? GreedLastJudgementResult.Success
                    : outcome == 1 ? GreedLastJudgementResult.Good : GreedLastJudgementResult.Miss;
                Require(!run.ActivePattern && run.LastResult == expected && publications == before + 1,
                    "Each input or timeout must resolve once and publish its final judgement once.");
                if (outcome >= 2)
                {
                    Require(run.Health == health - 1 && run.MissCount == 1, "A single miss must charge one health only.");
                    Near(run.StaggerRemainingSeconds, 0.55f, "Initial miss stagger");
                }
                core.Tick(clock += 0.1f);
                Require(!run.ActivePattern, "The next trap must respect its gap after the supplied judgement time.");
                if (outcome >= 2) Near(run.StaggerRemainingSeconds, 0.45f, "Miss stagger progress");
                core.TogglePause(clock);
                float stagger = run.StaggerRemainingSeconds;
                float distance = run.Distance;
                int score = run.Score;
                int resolvedHealth = run.Health;
                int resolvedCount = run.SuccessCount + run.GoodCount + run.MissCount;
                core.Tick(clock += 3600f);
                core.TogglePause(clock);
                core.HandleInput(pattern.ResponseChannel, clock += 0.2f);
                Near(run.ResumeCountdownRemainingSeconds, 1.2f, "Ignored resume input countdown");
                Require(run.Paused && !run.ActivePattern && run.Distance == distance && run.Score == score
                    && run.Health == resolvedHealth && run.SuccessCount + run.GoodCount + run.MissCount == resolvedCount,
                    "Ignored resume input must preserve the resolved trap and distance.");
                Near(run.StaggerRemainingSeconds, stagger, "Paused miss stagger");
                core.Tick(clock += 1.3f);
                Require(!run.Paused && !run.ActivePattern, "Resume should preserve the inter-trap gap.");
                Near(run.StaggerRemainingSeconds, stagger, "Restored miss stagger");
                core.Tick(clock += 0.1f);
                Require(!run.ActivePattern, "A resumed gap must include the pre-trap buffer.");
                core.Tick(clock += 2f);
                Require(run.ActivePattern && !run.Staggered, "The next trap should eventually start after the preserved gap and stagger.");
                Near(run.ElapsedSeconds, 0f, "Post-judgement trap origin");
            }
        }

        private static void VerifyFrames(float[] frameSteps)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            int publications = 0;
            core.SnapshotChanged += value => { run = value; publications++; };
            float clock = Time.realtimeSinceStartup + 3600f;
            core.RestartPractice(clock);
            core.Tick(clock += 2f);
            int beforeSpawn = publications;
            core.Tick(clock += 0.3f);
            Require(run.ActivePattern && publications == beforeSpawn + 1,
                "Creating the next auto-flow trap must publish once, not render the same frame twice.");
            float patternStart = clock;
            Require(Mathf.Abs(run.ElapsedSeconds) < 0.002f,
                "The first trap snapshot must use its supplied start time, not a fresh wall-clock read.");
            for (int step = 0; step < 9; step++)
            {
                clock += frameSteps[step % frameSteps.Length];
                int before = publications;
                core.Tick(clock);
                float elapsed = clock - patternStart;
                Require(run.ActivePattern && publications == before + 1, "An ordinary live tick must publish one current snapshot.");
                Near(run.ElapsedSeconds, elapsed, "Elapsed time");
                Near(run.BeatProgress, Mathf.Clamp01(elapsed / run.Pattern.HitSeconds), "Beat progress");
                Near(run.CoreDeltaSeconds, elapsed - run.Pattern.CoreSeconds, "Timing-guide delta");
            }
            core.TogglePause(clock);
            float pausedElapsed = run.ElapsedSeconds;
            float distance = run.Distance;
            int health = run.Health;
            int beforeWait = publications;
            core.Tick(clock += 3600f);
            Require(run.Paused && publications == beforeWait && run.Distance == distance && run.Health == health,
                "A long pause must preserve both gameplay and its last presentation.");
            core.TogglePause(clock);
            Near(run.ResumeCountdownRemainingSeconds, 1.4f, "Resume opening countdown");
            core.Tick(clock += 0.3f);
            Near(run.ResumeCountdownRemainingSeconds, 1.1f, "Resume countdown progress");
            core.Tick(clock += 1.2f);
            Require(!run.Paused && run.ActivePattern && run.Distance == distance,
                "Completing the resume countdown must not move or replace the paused trap.");
            Near(run.ElapsedSeconds, pausedElapsed - 0.65f, "Restored pre-trap lead-in");
            float resumedElapsed = run.ElapsedSeconds;
            float resumeAt = clock;
            core.Tick(clock += 0.05f);
            Near(run.ElapsedSeconds, resumedElapsed + clock - resumeAt, "First resumed frame");
            Require(run.Distance >= distance && run.Distance - distance < 1f && run.Health == health,
                "The resumed frame must charge only its own movement time and no idle damage.");

            core.RestartPractice(clock += 3f);
            Near(run.StartCountdownRemainingSeconds, 1.4f, "Practice opening countdown");
            core.Tick(clock += 0.3f);
            Near(run.StartCountdownRemainingSeconds, 1.1f, "Practice countdown progress");
            core.PauseForAppBackground(clock);
            core.Tick(clock += 3600f);
            Near(run.StartCountdownRemainingSeconds, 1.1f, "Suspended opening countdown");
            core.TogglePause(clock);
            core.Tick(clock += 1.5f);
            Require(!run.Paused && run.StartCountdownActive, "Resume must return to the unfinished opening countdown.");
            Near(run.StartCountdownRemainingSeconds, 1.1f, "Opening countdown after return");
            core.Tick(clock += 0.2f);
            Near(run.StartCountdownRemainingSeconds, 0.9f, "Opening countdown after first resumed tick");
            core.Enter();
            core.HandleInput(GreedLastRunChannel.Center, clock);
            Near(run.StartCountdownRemainingSeconds, 1.4f, "Normal start-choice countdown");
            core.Tick(clock += 0.2f);
            Near(run.StartCountdownRemainingSeconds, 1.2f, "Normal countdown progress");
        }

        private static void Near(float actual, float expected, string context)
            => Require(Mathf.Abs(actual - expected) < 0.003f, context + " must use the caller's frame time: " + actual + " vs " + expected);
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Greed frame clock: " + message);
        }
    }
}
