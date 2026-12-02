using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GreedLast.Editor
{
    internal static class GreedLastPrototypeRecoveryCheck
    {
        internal readonly struct Sample
        {
            internal readonly GreedLastRunSnapshot Before, After, Anticipation, AnticipationBefore;
            internal Sample(GreedLastRunSnapshot before, GreedLastRunSnapshot after, GreedLastRunSnapshot anticipation = default,
                GreedLastRunSnapshot anticipationBefore = default)
            {
                Before = before;
                After = after;
                Anticipation = anticipation;
                AnticipationBefore = anticipationBefore;
            }
        }

        [MenuItem("Greed Last/Run Recovery Preview Check")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Recovery checks require Edit mode.");
            int cases = 0, inputs = 0, routeMismatches = 0, objectiveMismatches = 0;
            bool sawFullGaugeRecovery = false, sawCappedRecovery = false, sawStackedRecovery = false;
            bool sawRecoveryTrap = false, sawBothRecoverySources = false, sawGiftUsedLastRoom = false;
            string[] routes = { string.Empty, "안정 루트", "변주 루트", "압박 루트",
                "안정 루트 / 압박 루트", "안정 루트 / 안정 루트 / 압박 루트" };
            foreach (int growth in new[] { 0, 3 })
                for (int gifts = 0; gifts <= 3; gifts++)
                    foreach (string route in routes)
                        foreach (bool damaged in new[] { false, true })
                        {
                            cases++;
                            foreach (Sample sample in CreateSamples(growth, gifts, route, damaged))
                            {
                                var before = sample.Before;
                                var after = sample.After;
                                int gain = after.Health - before.Health;
                                Require(gain == after.LastJudgementHealthChange && gain >= 0,
                                    "Recovery comparisons must use actual Good health changes, not seeded fields.");
                                Require(before.GoodHealthGainPreview == gain,
                                    "The published Good recovery preview must match the next real judgement.");
                                if (before.JudgementText.Contains("루트 예고: 안정 -", StringComparison.Ordinal))
                                    Require(before.JudgementText.Contains(gain > 0 ? "Good 체력 +" + gain : "회복 상한", StringComparison.Ordinal),
                                        "The live stable route cue must not promise recovery after its cap.");
                                string tag = Label("BuildActiveRouteActionCuePayoffTag", before);
                                if (before.ActiveRouteProfile == "안정 루트")
                                {
                                    string expected = gain > 0 ? "보정회복+" + gain : string.Empty;
                                    string recovery = gain > 0 ? "보정 체력 +" + gain : "회복 상한";
                                    Require(Label("BuildActiveRoutePayoffCoach", before).Contains(recovery, StringComparison.Ordinal)
                                        && Label("BuildRoutePatternObjectiveSuffix", before).Contains(recovery, StringComparison.Ordinal),
                                        "The stable coach and objective must show actual recovery, including post-Miss traps and caps.");
                                    if (tag != expected)
                                    {
                                        routeMismatches++;
                                        Debug.Log($"Greed recovery route mismatch: growth={growth}, gifts={gifts}, damaged={damaged},"
                                            + $" health={before.Health}/{before.MaxHealth}, expected={expected}, actual={tag}.");
                                    }
                                }
                                if (before.ActiveChoiceProfile == "안정형")
                                {
                                    string expected = gain > 0 ? " / 안정 회복" : " / 안전 돌파";
                                    string objective = Label("BuildChoiceProfileObjectiveSuffix", before);
                                    if (objective != expected)
                                    {
                                        objectiveMismatches++;
                                        Debug.Log($"Greed recovery objective mismatch: health={before.Health}/{before.MaxHealth},"
                                            + $" gain={gain}, expected={expected}, actual={objective}.");
                                    }
                                }
                                sawFullGaugeRecovery |= before.Health == before.MaxHealth && gain > 0;
                                sawCappedRecovery |= gain == 0 && (gifts > 0 || before.ActiveRouteProfile == "안정 루트");
                                sawStackedRecovery |= gain >= 2 && gifts >= 2;
                                sawRecoveryTrap |= before.Pattern.Prompt.Contains("[복구]", StringComparison.Ordinal);
                                bool giftApplied = after.JudgementText.Contains("생존 축", StringComparison.Ordinal);
                                bool routeApplied = after.JudgementText.Contains("안정 루트 - 보정 회복", StringComparison.Ordinal);
                                sawBothRecoverySources |= giftApplied && routeApplied;
                                sawGiftUsedLastRoom |= giftApplied && !routeApplied && before.ActiveRouteProfile == "안정 루트";
                                inputs++;
                            }
                        }
            Require(sawFullGaugeRecovery && sawCappedRecovery && sawStackedRecovery && sawRecoveryTrap
                && sawBothRecoverySources && sawGiftUsedLastRoom, "Recovery checks must cover real caps, expanded gauges,"
                    + " stacked healing, post-Miss traps and survival-before-stable recovery ordering.");
            Require(routeMismatches == 0 && objectiveMismatches == 0,
                $"Recovery hints must match actual Good gains. Route={routeMismatches}, objective={objectiveMismatches}.");
            VerifyGoldenRecovery();
            RunBundlePreviews();
            RunChoiceHealthPreviews();
            RunChoiceFocusPreviews();
            RunLiveFocusFeedback();
            RunFocusDamageRules();
            Debug.Log($"Greed recovery previews passed: {cases} transient cores, {inputs} real Good judgements, growth 0/3,"
                + " survival stacks 0-3, six route histories, healthy/two-natural-Miss entry, actual recovery cap/gauge expansion"
                + " and survival/stable source ordering. Public core timing/input only; no private gameplay state edits, persistence, physical input or device-performance claim.");
        }

        [MenuItem("Greed Last/Run Route Finisher Preview Check")]
        public static void RunBundlePreviews()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Finisher checks require Edit mode.");
            int runs = 0, bundles = 0, mismatches = 0, recovery = 0, focus = 0, broken = 0, controls = 0;
            foreach (int growth in new[] { 0, 3 })
            {
                for (int start = 0; start < 3; start++)
                {
                    for (int gift = 0; gift < 3; gift++) Check(growth, start, gift, 0, false);
                    Check(growth, start, 0, 0, true);
                }
                Check(growth, 0, 0, 1, false);
                Check(growth, 0, 0, 2, false);
            }
            Require(runs == 28 && bundles == 112 && recovery > 0 && focus > 0 && broken == 24 && controls == 16,
                "Finisher checks must cover real healthy/capped stable rewards, broken bundles and unchanged variation/pressure controls.");
            Require(mismatches == 0, $"Finisher hints must name the actual reward, not capped recovery. Mismatches={mismatches}.");
            Debug.Log($"Greed route finisher previews passed: {runs} complete transient normal runs/420 actual judgements,"
                + $" {bundles} route bundles, recovery={recovery}, focus={focus}, broken={broken}, other-route controls={controls}."
                + " Public core timing/choice/input APIs only, neutral fixture calibration, no private gameplay state/clock edits, invincibility or personal saves. Not physical/device testing.");

            void Check(int growth, int start, int gift, int route, bool breakBundles)
            {
                runs++;
                foreach (Sample sample in CreateBundleSamples(growth, start, gift, route, breakBundles))
                {
                    bundles++;
                    var before = sample.Before;
                    var after = sample.After;
                    string objective = Label("BuildStageTransitionObjectiveSuffix", before);
                    string step = Label("BuildRouteStepFeedback", sample.Anticipation);
                    bool valid;
                    if (breakBundles)
                    {
                        broken++;
                        valid = !objective.Contains("안정 완주", StringComparison.Ordinal)
                            && !step.Contains("대기", StringComparison.Ordinal)
                            && !after.JudgementText.Contains("패턴 묶음 완벽 -", StringComparison.Ordinal);
                    }
                    else if (route == 0)
                    {
                        bool healed = after.LastJudgementHealthChange > 0;
                        if (healed) recovery++; else focus++;
                        Require(after.JudgementText.Contains("패턴 묶음 완벽 - 안정 완주 / "
                            + (healed ? "체력 +1" : "집중"), StringComparison.Ordinal),
                            "Stable finishers must actually heal once or retain their existing capped focus fallback.");
                        valid = objective.Contains(healed ? "안정 완주 회복" : "안정 완주 집중", StringComparison.Ordinal)
                            && step.Contains(healed ? "회복 대기" : "집중 보상 대기", StringComparison.Ordinal);
                    }
                    else
                    {
                        controls++;
                        string token = route == 1 ? "변주 완주 집중 보상" : "압박 완주 +";
                        valid = objective.Contains(token, StringComparison.Ordinal)
                            && after.JudgementText.Contains(route == 1 ? "변주 완주 / 집중" : "압박 완주 / 점수 +", StringComparison.Ordinal);
                    }
                    if (!valid)
                    {
                        mismatches++;
                        Debug.Log($"Greed finisher mismatch: growth={growth}, start={start}, gift={gift}, route={route},"
                            + $" broken={breakBundles}, chapter={before.ChapterIndex}/{before.Phase}, health={before.Health}/{before.MaxHealth},"
                            + $" actualHealth={after.LastJudgementHealthChange}, objective={objective}, step={step}.");
                    }
                }
            }
        }

        [MenuItem("Greed Last/Run Choice Health Reward Check")]
        public static void RunChoiceHealthPreviews()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Choice health checks require Edit mode.");
            int choices = 0, healthChoices = 0, capped = 0, recovered = 0, mismatches = 0, previewMismatches = 0;
            var types = new HashSet<string>();
            var cappedTypes = new HashSet<string>();
            foreach (int growth in new[] { 0, 3 })
                for (int start = 0; start < 3; start++)
                    for (int gift = 0; gift < 3; gift++)
                        CreateBundleSamples(growth, start, gift, 0, observeChoice: (kind, selected, sample) =>
                        {
                            choices++;
                            if (selected != "안정 호흡" && selected != "안정 루트" && selected != "생존 축" && selected != "사막의 잔상") return;
                            healthChoices++;
                            types.Add(selected);
                            int gain = sample.After.Health - sample.Before.Health;
                            Require(sample.Before.ChoiceHealthGainPreview == gain,
                                "Published choice recovery must match actual healing rather than the historical maximum gauge.");
                            Require(gain == 0 || gain == 1, "Real choice healing must preserve its existing one-point reward and cap.");
                            Require(sample.After.MaxHealth == Mathf.Max(sample.Before.MaxHealth, sample.After.Health),
                                "Choice health feedback must not change the historical maximum gauge.");
                            if (gain == 0) { capped++; cappedTypes.Add(selected); } else recovered++;
                            string expected = gain == 0 ? "효과: 체력 상한 유지" : "효과: 체력 +1";
                            CheckChoicePreview(sample.Before, selected, expected.Substring("효과: ".Length), ref previewMismatches);
                            string effect = Array.Find(sample.After.JudgementText.Split('\n'), line => line.StartsWith("효과: ", StringComparison.Ordinal));
                            if (effect == null || !effect.StartsWith(expected, StringComparison.Ordinal))
                            {
                                mismatches++;
                                Debug.Log($"Greed choice health mismatch: growth={growth}, kind={kind}, selected={selected},"
                                    + $" before={sample.Before.Health}/{sample.Before.MaxHealth}, after={sample.After.Health}/{sample.After.MaxHealth}, effect={effect}.");
                            }
                        });
            Require(choices == 144 && healthChoices == 84 && types.Count == 4 && capped > 0 && recovered > 0
                && cappedTypes.Contains("안정 루트") && cappedTypes.Contains("생존 축") && cappedTypes.Contains("사막의 잔상"),
                "Choice controls must cover 18 complete runs, eight real choices each, four healing sources and three capped choice types.");
            Require(mismatches == 0, $"Choice health notices must show actual gains or caps. Mismatches={mismatches}.");
            Require(previewMismatches == 0, $"Choice health previews must match actual selection effects. Mismatches={previewMismatches}.");
            int relicControls = 0;
            foreach (int growth in new[] { 0, 3 })
                CreateBundleSamples(growth, 0, 0, 1, observeChoice: (kind, selected, sample) =>
                {
                    if (selected != "사막의 잔상") return;
                    Require(kind == GreedLastChoiceKind.Relic && sample.After.Health - sample.Before.Health == 1
                        && sample.After.JudgementText.Contains("효과: 체력 +1 / ", StringComparison.Ordinal),
                        "Separate non-stable route controls must retain an actual positive Sand Afterimage health reward.");
                    relicControls++;
                }, relic: 1);
            Require(relicControls == 2, "Both growth levels need a separate positive relic health control.");
            Debug.Log($"Greed choice health rewards passed: 18 matrix runs/270 actual judgements plus two complete relic controls/30 judgements,"
                + $" {choices} choices/{healthChoices} healing choices, recovered={recovered}, capped={capped}."
                + " Existing health rewards/caps/gauges unchanged, public choice/input/timing only; neutral fixture calibration, no personal data or private gameplay-state edits, not physical/device testing.");
        }

        [MenuItem("Greed Last/Run Choice Focus Reward Check")]
        public static void RunChoiceFocusPreviews()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Focus choice checks require Edit mode.");
            bool hadCalibration = PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey);
            float storedCalibration = PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f);
            int runs = 0, choices = 0, charges = 0, activations = 0, extensions = 0, capped = 0, mismatches = 0, previewMismatches = 0;
            float maxBeforeSeconds = 0f;
            var sources = new HashSet<string>();
            foreach (int growth in new[] { 0, 3 })
                for (int start = 0; start < 3; start++)
                    for (int gift = 0; gift < 3; gift++)
                        for (int route = 0; route < 3; route++)
                            Check(growth, start, gift, route);
            foreach (int growth in new[] { 0, 3 })
                for (int start = 0; start < 3; start++)
                    for (int relic = 1; relic <= 2; relic++) Check(growth, start, 0, 1, relic);
            Check(0, 2, 0, 1, 2, true);
            Debug.Log($"Greed choice focus audit: {runs} complete normal runs/{runs * GreedLastRunCore.NormalCoursePatternCount} actual judgements, {choices} focus choices,"
                + $" charges={charges}, activations={activations}, extensions={extensions}, capped={capped},"
                + $" maximum before={maxBeforeSeconds:0.000}s, sources={string.Join(",", sources)}, mismatches={mismatches}, previewMismatches={previewMismatches}."
                + " Public choice/input/timing only, neutral fixture calibration, no private gameplay state, shortcuts, persistence or physical/device claim.");
            Require(runs == 67 && choices == 257 && sources.Count == 5 && charges > 0 && activations > 0 && extensions > 0 && capped > 0,
                "Real focus choices must cover all five sources and charge/activation/extension/cap paths, not privately seeded states.");
            Require(mismatches == 0, $"Focus choice notices must match actual gauge/state changes. Mismatches={mismatches}.");
            Require(previewMismatches == 0, $"Focus choice previews must match actual selection effects. Mismatches={previewMismatches}.");
            CreateChoicePreviewSamples();
            Require(PlayerPrefs.HasKey(GreedLastRunCore.InputTimingOffsetPrefsKey) == hadCalibration
                && PlayerPrefs.GetFloat(GreedLastRunCore.InputTimingOffsetPrefsKey, 0f).Equals(storedCalibration),
                "Reward-fixture calibration isolation must not rewrite the player's device correction.");
            Debug.Log($"Greed reward calibration isolation passed: neutral transient cores; personal correction {storedCalibration * 1000f:0}ms unchanged.");

            void Check(int growth, int start, int gift, int route, int relic = -1, bool allGood = false)
            {
                runs++;
                CreateBundleSamples(growth, start, gift, route, observeChoice: (kind, selected, sample) =>
                            {
                                int amount = selected == "집중 축" ? 2 : selected == "파라오의 각인" ? 3
                                    : selected == "박자 감각" || selected == "변주 루트" || selected == "사막의 잔상" ? 1 : 0;
                                if (amount == 0) return;
                                choices++;
                                sources.Add(selected);
                                var before = sample.Before;
                                var after = sample.After;
                                maxBeforeSeconds = Mathf.Max(maxBeforeSeconds, before.FocusStateRemainingSeconds);
                                string expected;
                                if (before.FocusStateActive)
                                {
                                    Require(after.Focus == before.Focus && after.FocusStateActive,
                                        "An active-state choice must not also charge a second focus gauge.");
                                    float gain = after.FocusStateRemainingSeconds - before.FocusStateRemainingSeconds;
                                    float expectedRemaining = Mathf.Min(7f, before.FocusStateRemainingSeconds + 0.35f);
                                    Require(gain >= -0.0001f && gain <= 0.3501f
                                        && after.FocusStateRemainingSeconds <= 7f
                                        && Mathf.Abs(after.FocusStateRemainingSeconds - expectedRemaining) < 0.0001f,
                                        "Every active-state choice must apply exactly one 0.35-second extension capped at seven seconds.");
                                    if (after.FocusStateRemainingSeconds >= 6.999f) capped++;
                                    if (gain > 0.001f) { extensions++; expected = "집중 상태 연장"; }
                                    else expected = "집중 상태 상한 유지";
                                }
                                else if (after.FocusStateActive)
                                {
                                    activations++;
                                    expected = "집중 상태 발동";
                                    Require(after.Focus == 0 && after.FocusStateActivationCount == before.FocusStateActivationCount + 1,
                                        "A real choice activation must consume the charge and register exactly one state.");
                                }
                                else
                                {
                                    charges++;
                                    Require(after.Focus - before.Focus == amount, "Inactive choices must retain their authored charge.");
                                    expected = "집중 +" + amount;
                                }
                                CheckChoicePreview(before, selected, expected, ref previewMismatches);
                                string effect = Array.Find(after.JudgementText.Split('\n'), line => line.StartsWith("효과: ", StringComparison.Ordinal));
                                if (effect == null || !effect.Contains(expected, StringComparison.Ordinal))
                                {
                                    mismatches++;
                                    Debug.Log($"Greed choice focus mismatch: growth={growth}, kind={kind}, selected={selected},"
                                        + $" before={before.Focus}/{before.FocusStateRemainingSeconds:0.000}s,"
                                        + $" after={after.Focus}/{after.FocusStateRemainingSeconds:0.000}s, expected={expected}, effect={effect}.");
                                }
                }, relic: relic, allGood: allGood);
            }
        }

        [MenuItem("Greed Last/Run Live Focus Feedback Check")]
        public static void RunLiveFocusFeedback()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Live focus checks require Edit mode.");
            int inputs = 0, active = 0, inactive = 0, activations = 0, perfect = 0, variation = 0;
            int compactCases = 0, compactMismatches = 0;
            foreach (int growth in new[] { 0, 3 })
                for (int route = 0; route < 3; route++)
                    foreach (bool peripheral in new[] { false, true })
                        CreateBundleSamples(growth, 0, 0, route, relic: 2, peripheral: peripheral, observeJudgement: sample =>
                        {
                            inputs++;
                            var before = sample.Before;
                            var after = sample.After;
                            Require(after.LastJudgementStartedInFocusState == before.FocusStateActive,
                                "Judgement focus provenance must distinguish existing focus from this hit's activation.");
                            float gained = before.FocusStateActive ? Mathf.Max(0f, after.FocusStateRemainingSeconds - before.FocusStateRemainingSeconds) : 0f;
                            Require(Mathf.Abs(after.LastJudgementFocusStateExtensionSeconds - gained) < 0.0002f,
                                "Published focus time gain must include actual capped judgement and bundle gains without counting activation as extension.");
                            if (after.LastCenterHit && before.Pattern.TimingType == GreedLastTimingType.Perfect
                                && !before.Pattern.Prompt.Contains("[복구]", StringComparison.Ordinal))
                            {
                                compactCases++;
                                string compact = (string)typeof(GreedLastRuntimeUi).GetMethod("BuildCompactJudgementFeedbackText",
                                    BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { after, false, false });
                                string expectedCompact = before.FocusStateActive ? "집중 유지"
                                    : after.FocusStateActive ? "집중 발동" : "집중+1";
                                if (!compact.Contains(expectedCompact, StringComparison.Ordinal)) compactMismatches++;
                            }
                            if (!before.FocusStateActive)
                            {
                                inactive++;
                                if (after.FocusStateActive) activations++;
                                return;
                            }
                            active++;
                            string effect = Label("BuildSuccessEffectLine", after);
                            Require(!Label("BuildComboBadgeRewardSuffix", after).Contains("집중 +", StringComparison.Ordinal)
                                && !Label("BuildPrecisionRewardStatus", after).Contains("+집중", StringComparison.Ordinal),
                                "Active focus badges must not revive the discarded precision charge reward.");
                            Require(!effect.Contains("정박 충전 +", StringComparison.Ordinal) && !effect.Contains("루트 집중 +", StringComparison.Ordinal)
                                && !after.JudgementText.Contains(" / 집중 +", StringComparison.Ordinal),
                                "Existing focus must not be presented as another charge reward. Effect: " + effect + "; core: " + after.JudgementText);
                            string expected = gained > 0.001f ? "집중 연장 +" + gained.ToString("0.00") + "s" : "집중 상한 유지";
                            Require(effect.Contains(expected, StringComparison.Ordinal), "Resolved focus must name the actual accumulated extension. Actual: " + effect);
                            if (before.Pattern.TimingType == GreedLastTimingType.Perfect)
                            {
                                perfect++;
                                Require(!Label("BuildActiveTimingActionCuePayoffTag", before).Contains("집중+", StringComparison.Ordinal)
                                    && !Label("BuildLaneResponseHint", before).Contains("충전+", StringComparison.Ordinal),
                                    "An active-focus Perfect preview must promise maintenance, not another gauge charge.");
                            }
                            if (before.ActiveRouteProfile == "변주 루트" && before.Pattern.TimingType == GreedLastTimingType.Offbeat)
                            {
                                variation++;
                                Require(!Label("BuildActiveRouteActionCuePayoffTag", before).Contains("변주집중+", StringComparison.Ordinal),
                                    "An active variation cue must not promise an ignored extra focus charge.");
                            }
                        });
            Require(inputs == 12 * GreedLastRunCore.NormalCoursePatternCount
                && active > 0 && inactive > 0 && activations > 0 && perfect > 0 && variation > 0,
                "Focus feedback controls need twelve complete runs, center/outer Success, activation and active Perfect/variation rewards.");
            Debug.Log($"Greed compact focus audit: {compactCases} real center Perfect results, mismatches={compactMismatches}.");
            Require(compactCases > 0 && compactMismatches == 0,
                "Basic Perfect feedback must distinguish actual charge, new activation and existing focus maintenance.");
            RunGoodFocusFeedback();
            Debug.Log($"Greed live focus feedback passed: 12 complete normal runs/{inputs} actual judgements, active={active}, inactive={inactive},"
                + $" activations={activations}, active Perfect={perfect}, active variation={variation}. Existing scoring, focus and counters preserved;"
                + " public monotonic timing/input only, neutral fixture calibration, no invincibility, private gameplay state or personal data, not physical/device testing.");
        }

        [MenuItem("Greed Last/Run Good Focus Feedback Check")]
        public static void RunGoodFocusFeedback()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Good focus checks require Edit mode.");
            var samples = CreateGoodFocusSamples();
            int good = 0, active = 0, sand = 0, activations = 0, retained = 0, mismatches = 0;
            foreach (var sample in samples)
            {
                var before = sample.Before;
                var after = sample.After;
                if (after.LastResult != GreedLastJudgementResult.Good) continue;
                good++;
                Require(after.LastJudgementStartedInFocusState == before.FocusStateActive,
                    "A Good must retain whether focus existed before the judgement.");
                int expectedCombo = before.FocusStateActive && before.Combo > 0 ? Mathf.Max(0, before.Combo - 1) : 0;
                Require(after.Combo == expectedCombo, "Existing Good combo softening/reset must remain unchanged.");
                if (before.FocusStateActive)
                {
                    active++;
                    Require(after.LastJudgementFocusStateExtensionSeconds == 0f
                        && Mathf.Abs(after.FocusStateRemainingSeconds - before.FocusStateRemainingSeconds) < 0.0002f
                        && !after.JudgementText.Contains("보정 집중 +", StringComparison.Ordinal),
                        "An active-state Good must neither extend focus nor claim a discarded charge.");
                    if (before.ActiveRelic == "사막의 잔상") sand++;
                }
                bool activates = !before.FocusStateActive && after.FocusStateActive;
                bool retains = before.FocusStateActive && expectedCombo > 0;
                if (activates) activations++;
                if (retains) retained++;
                string effect = Label("BuildGoodEffectLine", after);
                if (effect.Contains("집중 연쇄 완충", StringComparison.Ordinal) != retains
                    || (activates && !effect.Contains("집중 발동", StringComparison.Ordinal)))
                {
                    mismatches++;
                    if (mismatches <= 8) Debug.Log($"Greed Good focus mismatch: before={before.FocusStateActive}/{before.Combo},"
                        + $" after={after.FocusStateActive}/{after.Combo}, activation={activates}, retained={retains}, effect={effect}.");
                }
            }
            Debug.Log($"Greed Good focus audit: three complete transient normal runs/{samples.Count} actual judgements, Good={good},"
                + $" active={active}, active Sand={sand}, activations={activations}, retained chains={retained}, mismatches={mismatches}."
                + " Public monotonic timing/input only, neutral fixture calibration, no private gameplay state, invincibility, shortcuts or personal data; not physical/device testing.");
            Require(samples.Count == 3 * GreedLastRunCore.NormalCoursePatternCount
                && good == 2 * GreedLastRunCore.NormalCoursePatternCount + 4
                && active > 0 && sand > 0 && activations > 0 && retained > 0,
                "Good controls must naturally cover new activation, active empty chains and actual retained combos.");
            Require(mismatches == 0, $"Good focus feedback must describe the actual activation/retained combo. Mismatches={mismatches}.");
        }

        [MenuItem("Greed Last/Run Focus Damage Rule Check")]
        public static void RunFocusDamageRules()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Focus damage checks require Edit mode.");
            int cases = 0, active = 0;
            foreach (int growth in new[] { 0, 2, 3 })
                foreach (bool noInput in new[] { false, true })
                {
                    var core = CreateNeutralCalibrationCore();
                    GreedLastRunSnapshot run = default;
                    core.SnapshotChanged += value => run = value;
                    core.ConfigureGrowth(0, growth, 0);
                    float clock = Time.realtimeSinceStartup;
                    core.EnterInfiniteRun();
                    for (int wait = 0; !run.ActivePattern && wait < 500; wait++) core.Tick(clock += 0.01f);
                    Require(run.ActivePattern && !run.DevInvincible && run.Health == 3,
                        "Focus damage controls require an actual first trap with no invincibility or health edits.");
                    GreedLastRunSnapshot before = run;
                    if (noInput)
                    {
                        for (int wait = 0; run.LastResult != GreedLastJudgementResult.Miss && wait < 500; wait++)
                        {
                            before = run;
                            core.Tick(clock += 0.01f);
                        }
                    }
                    else
                    {
                        while (run.ElapsedSeconds < run.Pattern.CoreSeconds - 0.01f) core.Tick(clock += 0.01f);
                        before = run;
                        core.HandleInput(run.Pattern.ResponseChannel == GreedLastRunChannel.Left
                            ? GreedLastRunChannel.Right : GreedLastRunChannel.Left, clock);
                    }
                    if (before.FocusStateActive) active++;
                    Require(run.LastResult == GreedLastJudgementResult.Miss && run.Health == 2
                        && run.LastJudgementHealthChange == -1 && !run.FocusStateActive
                        && run.LastJudgementStartedInFocusState == before.FocusStateActive
                        && run.MissReason == (noInput ? "no_input" : "wrong_channel"),
                        "Inactive, charged and active focus must retain normal Miss damage, not a one-hit insurance reward.");
                    cases++;
                    core.Exit();
                }
            Require(cases == 6 && active == 2, "Damage controls need wrong-lane and omission while focus is actually active.");
            Debug.Log("Greed focus damage rules passed: six public-input/monotonic-time cores, focus growth 0/2/3 x wrong-lane/omission;"
                + " all actual health 3-to-2, active focus cleared and original Miss reasons retained. Neutral fixture calibration only; no gameplay changes or private gameplay state,"
                + " invincibility, saves or personal data; original plan 24 insurance exclusion verified for these cases only.");
        }

        internal static List<Sample> CreateGoodFocusSamples()
        {
            var samples = new List<Sample>();
            foreach (int growth in new[] { 0, 3 })
                CreateBundleSamples(growth, 0, 0, 1, relic: 1, allGood: true, observeJudgement: samples.Add);
            CreateBundleSamples(3, 0, 0, 1, broken: true, relic: 1, observeJudgement: samples.Add);
            return samples;
        }

        internal static Dictionary<string, Sample> CreateLiveFocusSamples()
        {
            var samples = new Dictionary<string, Sample>();
            CreateBundleSamples(3, 0, 0, 1, relic: 2, observeJudgement: sample =>
            {
                if (!sample.Before.FocusStateActive || sample.After.ChoiceActive || sample.After.Stopped) return;
                if (sample.Before.Pattern.TimingType == GreedLastTimingType.Perfect) samples.TryAdd("perfect", sample);
                if (sample.Before.ActiveRouteProfile == "변주 루트" && sample.Before.Pattern.TimingType == GreedLastTimingType.Offbeat)
                    samples.TryAdd("variation", sample);
            });
            Require(samples.Count == 2, "Focus captures need naturally occurring active-state Perfect and variation judgements.");
            return samples;
        }

        internal static Dictionary<string, GreedLastRunSnapshot> CreateChoicePreviewSamples()
        {
            var samples = new Dictionary<string, GreedLastRunSnapshot>();
            CreateBundleSamples(0, 1, 1, 0, observeChoice: Collect);
            for (int start = 0; start < 3 && !samples.ContainsKey("focus-active"); start++)
                CreateBundleSamples(0, start, 0, 1, observeChoice: Collect, relic: 1);
            // Choose a real active-focus relic screen from the same public-play matrix as reward checks.
            foreach (int growth in new[] { 0, 3 })
                for (int start = 0; start < 3 && !samples.ContainsKey("focus-active"); start++)
                    for (int gift = 0; gift < 3 && !samples.ContainsKey("focus-active"); gift++)
                        for (int route = 0; route < 3 && !samples.ContainsKey("focus-active"); route++)
                        {
                            CreateBundleSamples(growth, start, gift, route, observeChoice: Collect);
                            if (samples.ContainsKey("focus-active"))
                                Debug.Log($"Greed active-focus relic capture source: growth={growth}, start={start}, gift={gift}, route={route}."
                                    + " Actual public-play snapshot; no seeded focus or personal calibration change.");
                        }
            CreateBundleSamples(0, 2, 0, 1, observeChoice: Collect, relic: 2, allGood: true);
            Require(samples.Count == 5, "Choice captures require actual start, health-cap, route-cap, active focus and activation screens. Found: "
                + string.Join(", ", samples.Keys));
            Debug.Log("Greed choice capture samples passed: actual start, health-cap, route-cap, active focus and activation screens.");
            return samples;

            void Collect(GreedLastChoiceKind kind, string selected, Sample sample)
            {
                var before = sample.Before;
                if (kind == GreedLastChoiceKind.StartGift) samples.TryAdd("start", before);
                if (kind == GreedLastChoiceKind.Node && before.ChoiceHealthGainPreview == 0) samples.TryAdd("route-cap", before);
                if (kind == GreedLastChoiceKind.Gift && before.ChoiceHealthGainPreview == 0) samples.TryAdd("health-cap", before);
                if (kind == GreedLastChoiceKind.Relic && before.FocusStateActive)
                    samples.TryAdd("focus-active", before);
                if (kind == GreedLastChoiceKind.Gift && !before.FocusStateActive && sample.After.FocusStateActive)
                    samples.TryAdd("activation", before);
            }
        }

        internal static void CheckChoicePreview(GreedLastRunSnapshot before, string selected, string expected, ref int mismatches)
        {
            string lane = (string)typeof(GreedLastRuntimeUi).GetMethod("BuildChoiceLaneLabel", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { before, selected });
            string header = Label("BuildChoiceHeaderPreview", before);
            string recommendation = GreedLastRuntimeUi.BuildChoiceRecommendationLine(before);
            bool valid = lane.Contains(expected, StringComparison.Ordinal)
                && (!before.FocusStateActive || !recommendation.Contains("집중 회복", StringComparison.Ordinal))
                && (before.ChoiceKind == GreedLastChoiceKind.Node || header.Contains(expected, StringComparison.Ordinal))
                && (!recommendation.StartsWith("추천: " + selected + " / ", StringComparison.Ordinal)
                    || recommendation.Contains(expected, StringComparison.Ordinal));
            if (valid) return;
            mismatches++;
            if (mismatches <= 8) Debug.Log($"Greed choice preview mismatch: kind={before.ChoiceKind}, selected={selected},"
                + $" expected={expected}, lane={lane.Replace('\n', '|')}, header={header}, recommendation={recommendation}.");
        }

        internal static List<Sample> CreateBundleSamples(int growth, int start, int gift, int route, bool broken = false,
            Action<GreedLastChoiceKind, string, Sample> observeChoice = null, int relic = -1, bool allGood = false,
            bool peripheral = false, Action<Sample> observeJudgement = null)
        {
            var samples = new List<Sample>();
            var core = CreateNeutralCalibrationCore();
            GreedLastRunSnapshot run = default, anticipation = default, anticipationBefore = default;
            core.SnapshotChanged += value => run = value;
            core.ConfigureGrowth(growth, growth, 0);
            core.Enter();
            // Public synthetic time has a declared origin; coverage counts must not depend on editor uptime.
            float clock = 16f;
            int inputs = 0;
            while (!run.Stopped && inputs < GreedLastRunCore.NormalCoursePatternCount)
            {
                if (run.ChoiceActive)
                {
                    int lane = run.ChoiceKind == GreedLastChoiceKind.StartGift ? start
                        : run.ChoiceKind == GreedLastChoiceKind.Node ? route
                        : run.ChoiceKind == GreedLastChoiceKind.Relic && relic >= 0 ? relic : gift;
                    var previous = run;
                    string selected = lane == 0 ? run.ChoiceLeft : lane == 1 ? run.ChoiceCenter : run.ChoiceRight;
                    core.HandleInput((GreedLastRunChannel)(lane + 1), clock);
                    observeChoice?.Invoke(previous.ChoiceKind, selected, new Sample(previous, run));
                    continue;
                }
                for (int wait = 0; !run.ActivePattern && !run.Stopped && wait < 500; wait++) Advance(0.01f);
                Require(run.ActivePattern && !run.CountdownActive && !run.DevInvincible,
                    "Finisher samples need naturally arriving normal/escape traps without shortcut or invincibility.");
                bool good = allGood || (broken && run.ChapterProgress == 0 && !string.IsNullOrEmpty(run.ActiveRouteProfile));
                float delta = good ? (run.Pattern.SuccessWindowSeconds + run.Pattern.GoodWindowSeconds) * 0.5f
                    : peripheral ? run.Pattern.SuccessWindowSeconds * 0.75f : 0f;
                Advance(run.Pattern.CoreSeconds - core.InputTimingOffsetSeconds + delta - run.ElapsedSeconds);
                var before = run;
                core.HandleInput(run.Pattern.ResponseChannel, clock);
                Require(run.LastResult == (good ? GreedLastJudgementResult.Good : GreedLastJudgementResult.Success),
                    "Finisher samples must use actual declared exact/Good judgements.");
                Require(good || run.LastCenterHit != peripheral, "Focus controls must distinguish center and peripheral Success without widening judgement windows.");
                observeJudgement?.Invoke(new Sample(before, run));
                if (before.ChapterProgress == before.ChapterTarget - 1 && before.ActiveRouteProfile.EndsWith(" 루트", StringComparison.Ordinal))
                    samples.Add(new Sample(before, run, anticipation, anticipationBefore));
                if (before.ChapterProgress == before.ChapterTarget - 2)
                {
                    anticipationBefore = before;
                    anticipation = run;
                }
                inputs++;
            }
            Require(run.EscapeSucceeded && inputs == GreedLastRunCore.NormalCoursePatternCount && samples.Count == 4,
                "Every finisher sample must naturally clear all traps, choices, core recovery and escape with four route bundles.");
            core.Exit();
            return samples;

            void Advance(float seconds)
            {
                Require(seconds >= -0.0002f, "Finisher checks must not rewind a core clock.");
                while (seconds > 0.0001f)
                {
                    float step = Mathf.Min(seconds, 0.01f);
                    core.Tick(clock += step);
                    seconds -= step;
                }
            }
        }

        private static void VerifyGoldenRecovery()
        {
            var stable = CreateSamples(0, 0, "안정 루트", false);
            Require(stable[0].Before.Health == 4 && stable[0].Before.MaxHealth == 4
                && stable[0].After.Health == 5 && stable[0].After.LastJudgementHealthChange == 1
                && stable[0].After.StableRouteRecoveryCount == 1
                && stable[1].After.Health == 5 && stable[1].After.LastJudgementHealthChange == 0
                && stable[1].After.StableRouteRecoveryCount == 1,
                "Stable-only recovery must expand 4/4 to 5/5 once, then stay capped without another recovery count.");
            var both = CreateSamples(0, 1, "안정 루트", true)[0];
            var giftFirst = CreateSamples(0, 2, "안정 루트", true)[0];
            var grown = CreateSamples(3, 2, "안정 루트", true)[0];
            var empty = CreateSamples(0, 0, string.Empty, true)[0];
            Require(both.Before.Health == 3 && both.After.Health == 5 && both.After.StableRouteRecoveryCount == 1
                && giftFirst.Before.Health == 3 && giftFirst.After.Health == 5 && giftFirst.After.StableRouteRecoveryCount == 0
                && grown.Before.Health == 6 && grown.After.Health == 8 && grown.After.StableRouteRecoveryCount == 0
                && empty.Before.Health == 1 && empty.After.Health == 1 && empty.After.LastJudgementHealthChange == 0,
                "Golden controls must retain survival-before-stable order, 5/8 caps, actual damage and no unsupported healing.");
            Debug.Log("Greed golden recovery passed: five separate transient core controls, fixed 4-to-5/3-to-5/6-to-8/1-to-1 health,"
                + " stable recovery counters, source ordering and no-heal controls. Existing recovery rules unchanged.");
        }

        internal static List<Sample> CreateSamples(int growth, int gifts, string route, bool damaged)
        {
            var samples = new List<Sample>();
            var core = CreateNeutralCalibrationCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            core.ConfigureGrowth(growth, 0, 0);
            string summary = route;
            for (int i = 0; i < gifts; i++) summary += (summary.Length > 0 ? " / " : string.Empty) + "생존 축";
            core.EnterInfiniteRun(summary.Length == 0 ? GreedLastRunRecord.Empty : new GreedLastRunRecord(
                true, 0, 3, 0, 0, 0, 0, 0, 0, 20f, "recovery-preview", string.Empty,
                gifts > 0 ? "생존 축" : string.Empty, string.Empty, summary, string.Empty));
            float clock = Time.realtimeSinceStartup;
            for (int input = 0; input < (damaged ? 8 : 6); input++)
            {
                for (int wait = 0; !run.ActivePattern && !run.Stopped && wait < 500; wait++) Advance(0.01f);
                Require(run.ActivePattern && !run.CountdownActive && !run.DevInvincible,
                    "Recovery checks need a naturally arriving trap with actual damage rules.");
                bool miss = damaged && input < 2;
                float delta = miss ? 0f : (run.Pattern.SuccessWindowSeconds + run.Pattern.GoodWindowSeconds) * 0.5f;
                Advance(run.Pattern.CoreSeconds - core.InputTimingOffsetSeconds + delta - run.ElapsedSeconds);
                var before = run;
                core.HandleInput(miss ? (run.Pattern.ResponseChannel == GreedLastRunChannel.Left
                    ? GreedLastRunChannel.Right : GreedLastRunChannel.Left) : run.Pattern.ResponseChannel, clock);
                Require(run.LastResult == (miss ? GreedLastJudgementResult.Miss : GreedLastJudgementResult.Good)
                    && !run.Stopped, "Recovery samples must survive the declared two misses and use actual Good judgements.");
                if (!miss) samples.Add(new Sample(before, run));
            }
            core.Exit();
            return samples;

            void Advance(float seconds)
            {
                Require(seconds >= -0.0002f, "Recovery checks must not rewind a core clock.");
                while (seconds > 0.0001f)
                {
                    float step = Mathf.Min(seconds, 0.01f);
                    core.Tick(clock += step);
                    seconds -= step;
                }
            }
        }

        private static GreedLastRunCore CreateNeutralCalibrationCore()
        {
            var core = new GreedLastRunCore();
            // Reward matrices declare neutral calibration; never reset the player's stored device correction.
            typeof(GreedLastRunCore).GetField("inputTimingOffsetSeconds", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(core, 0f);
            return core;
        }

        private static string Label(string name, GreedLastRunSnapshot run)
            => (string)typeof(GreedLastRuntimeUi).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { run });

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
