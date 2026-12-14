using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GreedLast.Editor
{
    internal static class GreedLastPrototypeAudioCheck
    {
        [MenuItem("Greed Last/Run Audio Configuration Recovery Check")]
        public static void VerifyAudioConfigurationRecovery()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Audio reset checks require Edit mode.");
            var host = new GameObject("GreedLastAudioConfigurationCheck");
            AudioClip shared = AudioClip.Create("external_audio_reset_control", 64, 1, 44100, false);
            GreedLastRuntimeUi ui = null;
            string volumeKey = "GreedLast.RuntimeUi.SfxVolume";
            bool hadVolume = PlayerPrefs.HasKey(volumeKey);
            float savedVolume = PlayerPrefs.GetFloat(volumeKey);
            try
            {
                ui = host.AddComponent<GreedLastRuntimeUi>();
                Call(ui, "CreateAudio");
                var samples = new Dictionary<string, float[]>(StringComparer.Ordinal);
                var originalClips = Read<List<AudioClip>>(ui, "ownedAudioClips").ToArray();
                Require(originalClips.Length == 30 && Read<bool>(ui, "audioConfigurationSubscribed"),
                    "Audio creation must subscribe exactly one recovery owner with 30 generated tones.");
                foreach (AudioClip clip in originalClips)
                {
                    var pcm = new float[clip.samples * clip.channels];
                    Require(clip.GetData(pcm, 0), "Original generated PCM must be readable.");
                    samples.Add(clip.name, pcm);
                }
                AudioSource source = Read<AudioSource>(ui, "rhythmAudio");
                source.clip = shared;
                AudioSource external = host.AddComponent<AudioSource>();
                external.playOnAwake = false;
                external.clip = shared;
                external.volume = 0.37f;
                int interruptions = 0;
                ui.PresentationSuspended += () => interruptions++;

                for (int cycle = 0; cycle < 6; cycle++)
                {
                    float volume = cycle == 1 ? 0f : 0.13f + cycle * 0.1f;
                    Write(ui, "sfxVolume", volume);
                    Write(ui, "hapticsEnabled", cycle % 2 == 0);
                    Write(ui, "rotationTiltEnabled", cycle % 2 != 0);
                    Write(ui, "motionComfortEnabled", cycle % 2 == 0);
                    var oldClips = Read<List<AudioClip>>(ui, "ownedAudioClips").ToArray();
                    bool disabled = cycle % 2 == 1;
                    if (disabled)
                    {
                        ui.enabled = false;
                        Call(ui, "OnDisable");
                    }
                    Write(ui, "rhythmBeatIndex", 7);
                    Write(ui, "nextBeatSoundAt", 123f);
                    int before = interruptions;
                    Call(ui, "HandleAudioConfigurationChanged", cycle % 2 == 0);
                    Require(interruptions == before + 1 && Read<int>(ui, "rhythmBeatIndex") == 0
                        && Read<float>(ui, "nextBeatSoundAt") == 0f,
                        "Every reset must cancel pending presentation and old beat scheduling once.");
                    if (disabled)
                    {
                        Require(Read<bool>(ui, "audioConfigurationPending") && source.mute && !CanPlay(ui),
                            "A disabled UI must defer tone rebuilding and keep feedback blocked.");
                        foreach (AudioClip clip in oldClips) Require(clip != null, "Deferred recovery must not partially replace tones.");
                        Call(ui, "HandleAudioConfigurationChanged", true);
                        Require(Read<List<AudioClip>>(ui, "ownedAudioClips").Count == 30,
                            "Repeated disabled resets must coalesce without accumulating tones.");
                        ui.enabled = true;
                        Call(ui, "OnEnable");
                    }
                    Require(!Read<bool>(ui, "audioConfigurationPending")
                        && Read<AudioSource>(ui, "rhythmAudio") == source && host.GetComponents<AudioSource>().Length == 2
                        && Mathf.Approximately(source.volume, volume) && source.mute == (volume == 0f),
                        "Recovery must reuse its source and retain the selected gain, including mute.");
                    Require(Read<bool>(ui, "hapticsEnabled") == (cycle % 2 == 0)
                        && Read<bool>(ui, "rotationTiltEnabled") == (cycle % 2 != 0)
                        && Read<bool>(ui, "motionComfortEnabled") == (cycle % 2 == 0),
                        "Audio recovery must not reload or reset unrelated transient preferences.");
                    foreach (AudioClip clip in oldClips) Require(clip == null, "Replaced generated tones must be released.");
                    List<AudioClip> rebuilt = Read<List<AudioClip>>(ui, "ownedAudioClips");
                    Require(rebuilt.Count == 30, "Recovery must recreate all prototype cues exactly once.");
                    foreach (AudioClip clip in rebuilt)
                    {
                        Require(clip != null && samples.TryGetValue(clip.name, out float[] expected)
                            && clip.samples * clip.channels == expected.Length, "Every regenerated tone must retain its identity and length.");
                        var actual = new float[clip.samples * clip.channels];
                        Require(clip.GetData(actual, 0), "Rebuilt generated PCM must be readable.");
                        float[] original = samples[clip.name];
                        for (int sample = 0; sample < actual.Length; sample++)
                            Require(actual[sample] == original[sample], "Recovery must reproduce the authored PCM, not blank tones.");
                    }
                    Require(shared != null && source.clip == shared && external.clip == shared
                        && Mathf.Approximately(external.volume, 0.37f),
                        "Audio recovery must leave shared clips and unrelated sources untouched.");
                }
                ReleaseEditorAudio(host);
                Require(!Read<bool>(ui, "audioConfigurationSubscribed")
                    && !Read<bool>(ui, "audioConfigurationPending") && Read<List<AudioClip>>(ui, "ownedAudioClips").Count == 0,
                    "Teardown must unsubscribe and clear every generated tone.");
                Call(ui, "HandleAudioConfigurationChanged", true);
                Require(Read<List<AudioClip>>(ui, "ownedAudioClips").Count == 0,
                    "A stale reset callback must not resurrect disposed audio.");
                Require(PlayerPrefs.HasKey(volumeKey) == hadVolume && PlayerPrefs.GetFloat(volumeKey).Equals(savedVolume),
                    "Transient recovery tests must not change the personal volume preference.");
                Debug.Log("Greed audio configuration recovery passed: six rebuild cycles and nine simulated callbacks, disabled reset coalescing, all 30 PCM waveforms identical, source/gain/settings/shared clips preserved, teardown unsubscription and no stale resurrection. No OS audio reset or hardware capture.");
            }
            finally
            {
                if (ui != null) ReleaseEditorAudio(host);
                UnityEngine.Object.DestroyImmediate(host);
                if (shared != null) UnityEngine.Object.DestroyImmediate(shared);
            }
        }

        internal static void ReleaseEditorAudio(GameObject host)
        {
            if (host == null) return;
            Require(!Application.isPlaying, "Explicit audio cleanup is for isolated Edit-mode fixtures only.");
            GreedLastRuntimeUi ui = host.GetComponent<GreedLastRuntimeUi>();
            if (ui != null) Call(ui, "OnDestroy");
        }

        public static void VerifyOwnedClipLifecycle()
        {
            Require(!Application.isPlaying, "Clip ownership checks require Edit mode.");
            AudioClip shared = AudioClip.Create("shared_audio_ownership_control", 64, 1, 44100, false);
            var allocated = new List<AudioClip>();
            GameObject host = null;
            try
            {
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    host = new GameObject("GreedLastAudioOwnershipCheck");
                    GreedLastRuntimeUi ui = host.AddComponent<GreedLastRuntimeUi>();
                    Call(ui, "CreateAudio");
                    var clips = new HashSet<AudioClip>();
                    foreach (FieldInfo field in typeof(GreedLastRuntimeUi).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                    {
                        if (field.FieldType == typeof(AudioClip) && field.GetValue(ui) is AudioClip clip) clips.Add(clip);
                        if (field.FieldType == typeof(AudioClip[]) && field.GetValue(ui) is AudioClip[] array)
                            foreach (AudioClip item in array) if (item != null) clips.Add(item);
                    }
                    Require(clips.Count == 30, "Every audio-only UI instance must create its 30 prototype tones.");
                    allocated.AddRange(clips);
                    AudioSource ownedSource = Read<AudioSource>(ui, "rhythmAudio");
                    ownedSource.clip = shared;
                    AudioSource externalSource = host.AddComponent<AudioSource>();
                    externalSource.playOnAwake = false;
                    externalSource.clip = shared;
                    externalSource.volume = 0.37f;
                    Call(ui, "OnDisable");
                    foreach (AudioClip clip in clips)
                        Require(clip != null, "A temporary UI disable must preserve its sounds for re-enable.");
                    Call(ui, "OnEnable");
                    ReleaseEditorAudio(host);
                    ReleaseEditorAudio(host);
                    Require(ownedSource == null && host.GetComponents<AudioSource>().Length == 1,
                        "UI-only teardown must release its generated source without requiring host destruction.");
                    Require(externalSource != null && externalSource.clip == shared
                        && Mathf.Approximately(externalSource.volume, 0.37f),
                        "UI-only teardown must leave an unrelated host source, clip and volume unchanged.");
                    UnityEngine.Object.DestroyImmediate(host);
                    host = null;
                    foreach (AudioClip clip in clips)
                        Require(clip == null, "Destroying the owning UI must release every generated audio clip.");
                    Require(shared != null, "Destroying one UI must not release an externally supplied clip.");
                }
                Debug.Log("Greed Last audio ownership passed: three explicit Edit-mode teardown cycles released 90 owned tones and three generated sources, preserved unrelated sources/clips/volume and tolerated duplicate cleanup before host destruction.");
            }
            finally
            {
                if (host != null)
                {
                    ReleaseEditorAudio(host);
                    UnityEngine.Object.DestroyImmediate(host);
                }
                foreach (AudioClip clip in allocated) if (clip != null) UnityEngine.Object.DestroyImmediate(clip);
                if (shared != null) UnityEngine.Object.DestroyImmediate(shared);
            }
        }

        public static void Run(GreedLastRuntimeUi ui)
        {
            Require(!Application.isPlaying, "Audio state checks require an isolated Edit-mode UI.");
            AudioSource source = Read<AudioSource>(ui, "rhythmAudio");
            Require(source != null, "The prototype must create its real audio source.");
            float originalVolume = Read<float>(ui, "sfxVolume");
            bool originalFocus = Read<bool>(ui, "sensoryHasFocus");
            bool originalPause = Read<bool>(ui, "sensoryAppPaused");
            bool originalEnabled = Read<bool>(ui, "sensoryComponentEnabled");
            bool originalHaptics = Read<bool>(ui, "hapticsEnabled");
            float originalHapticTime = Read<float>(ui, "lastHapticAt");
            try
            {
                // Change only transient state, never the user's sound or vibration preferences.
                Write(ui, "hapticsEnabled", true);
                Call(ui, "OnApplicationFocus", true);
                Call(ui, "OnApplicationPause", false);
                Call(ui, "OnEnable");
                SetTransientVolume(ui, 0.5f);
                Require(CanPlay(ui) && !source.mute && Mathf.Approximately(source.volume, 0.5f),
                    "The source must own the master gain once, including for already-playing voices.");
                Require(Mathf.Approximately(source.volume * 0.4f, 0.2f), "Authored 40% at master 50% must remain 20%, not double-scaled.");
                SetTransientVolume(ui, 0f);
                Require(source.mute && Mathf.Approximately(source.volume, 0f), "Zero volume must immediately mute the source.");
                Require(CanPlay(ui), "Sound mute must not disable the separate vibration preference.");
                Write(ui, "lastHapticAt", -10f);
                Call(ui, "PlayHaptic", 0.03f);
                Require(Read<float>(ui, "lastHapticAt") >= 0f, "Muted sound must still allow enabled foreground vibration.");
                Write(ui, "hapticsEnabled", false);
                Write(ui, "lastHapticAt", -10f);
                Call(ui, "PlayHaptic", 0.03f);
                Require(Read<float>(ui, "lastHapticAt") == -10f, "Vibration OFF must block feedback even in the foreground.");
                Write(ui, "hapticsEnabled", true);
                SetTransientVolume(ui, 0.65f);
                Require(!source.mute && Mathf.Approximately(source.volume, 0.65f), "Restoring sound must use the selected master value.");

                Call(ui, "OnApplicationFocus", false);
                RequireBlocked(ui, source, "Focus loss");
                Call(ui, "OnApplicationPause", true);
                Call(ui, "OnApplicationFocus", true);
                RequireBlocked(ui, source, "Focus returning before app resume");
                Call(ui, "OnApplicationPause", false);
                Require(CanPlay(ui) && !source.mute, "Audio may reopen only after both focus and app resume.");

                Call(ui, "OnApplicationFocus", false);
                Call(ui, "OnApplicationPause", true);
                Call(ui, "OnApplicationPause", false);
                RequireBlocked(ui, source, "App resume before focus returning");
                Call(ui, "OnApplicationFocus", true);
                Require(CanPlay(ui) && !source.mute, "The reverse callback order must also restore audio.");

                Call(ui, "OnDisable");
                SetTransientVolume(ui, 0.25f);
                RequireBlocked(ui, source, "Disabled UI with changed sound setting");
                Call(ui, "OnEnable");
                Require(CanPlay(ui) && !source.mute && Mathf.Approximately(source.volume, 0.25f),
                    "Re-enabling the UI must restore the selected volume, not a hardcoded maximum.");
                Call(ui, "OnApplicationPause", true);
                Call(ui, "OnDisable");
                Call(ui, "OnEnable");
                RequireBlocked(ui, source, "Re-enabling while the app remains paused");
                Call(ui, "OnApplicationPause", false);

                Write(ui, "lastHapticAt", -10f);
                Call(ui, "PlayHaptic", 0.03f);
                Require(Read<float>(ui, "lastHapticAt") >= 0f, "Foreground feedback must still pass its haptic gate.");
                VerifyBeatLifecycle(ui);
                VerifyOpeningCountdown(ui);
                VerifySynchronizedPulseCurve();
                VerifyInfiniteBeatTempos(ui);
                VerifyTrapCuePublications(ui);
                VerifyAudioConfigurationRecovery();
                Debug.Log("Greed Last audio state checks passed: master gain once, immediate mute, independent haptics, focus/pause callback order, disable/re-enable and blocked background feedback. No device audio capture was performed.");
            }
            finally
            {
                Write(ui, "sfxVolume", originalVolume);
                Write(ui, "sensoryHasFocus", originalFocus);
                Write(ui, "sensoryAppPaused", originalPause);
                Write(ui, "sensoryComponentEnabled", originalEnabled);
                Write(ui, "hapticsEnabled", originalHaptics);
                Write(ui, "lastHapticAt", originalHapticTime);
                Call(ui, "RefreshAudioPlaybackState");
            }
        }

        private static void VerifyBeatLifecycle(GreedLastRuntimeUi ui)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            core.Enter();
            float clock = Time.realtimeSinceStartup;
            core.RestartPractice(clock);
            core.Tick(clock += 2f);
            core.Tick(clock += 1f);
            Require(run.ActivePattern, "Beat checks need an active practice trap.");
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.RunCoreTest, "Audio check", string.Empty, 0));
            ui.RenderRun(run);
            Write(ui, "lastCountdownBeatActive", false);
            Write(ui, "nextBeatSoundAt", Time.unscaledTime - 1f);
            int before = Read<int>(ui, "rhythmBeatIndex");
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before + 1, "A live UI update must emit one due beat, not a catch-up burst.");
            Require(Mathf.Approximately(Pulse(ui), 1f), "The visual pulse must peak on the same UI frame as its beat event.");
            Write(ui, "beatPhase", 100.75f);
            Require(Mathf.Approximately(Pulse(ui), 1f), "Ambient movement phase must not shift a gameplay beat.");
            Write(ui, "rhythmPulseStartedAt", Time.unscaledTime - 1f);
            Write(ui, "nextBeatSoundAt", Time.unscaledTime + 100f);
            Write(ui, "downbeatPulseUntil", 0f);
            Call(ui, "Update");
            float restingScale = Read<UnityEngine.UI.Image>(ui, "beatMarker").rectTransform.localScale.x;
            Require(Pulse(ui) == 0f, "An expired beat must not generate a periodic phantom flash.");
            float volume = Read<float>(ui, "sfxVolume");
            SetTransientVolume(ui, 0f);
            Write(ui, "nextBeatSoundAt", Time.unscaledTime - 1f);
            Call(ui, "Update");
            Require(Mathf.Approximately(Pulse(ui), 1f)
                && Read<UnityEngine.UI.Image>(ui, "beatMarker").rectTransform.localScale.x > restingScale,
                "Muted sound must preserve the rendered beat pulse in the very same frame.");
            SetTransientVolume(ui, volume);

            core.TogglePause(clock += 0.1f);
            ui.RenderRun(run);
            Require(Pulse(ui) == 0f, "Opening a pause menu must immediately clear its visible beat pulse.");
            before = Read<int>(ui, "rhythmBeatIndex");
            Write(ui, "nextBeatSoundAt", Time.unscaledTime - 10f);
            Call(ui, "Update");
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before, "Paused UI updates must not emit gameplay beats.");
            core.TogglePause(clock += 0.1f);
            ui.RenderRun(run);
            Write(ui, "choiceConfirmationCountdownBeatNotBefore", 0f);
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == 1, "A resume countdown must start at its first beat.");
            Require(Mathf.Approximately(Pulse(ui), 1f), "Resume sound and visual pulse must restart together.");

            // Backgrounding can prevent any UI Update between interrupting and restarting a countdown.
            Write(ui, "rhythmBeatIndex", 3);
            Write(ui, "nextBeatSoundAt", Time.unscaledTime + 100f);
            core.PauseForAppBackground(clock += 0.1f);
            ui.RenderRun(run);
            Require(run.Paused && !run.ResumeCountdownActive, "The interrupted countdown must be a stable pause.");
            core.TogglePause(clock += 0.1f);
            ui.RenderRun(run);
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == 1,
                "A restarted countdown must discard the previous beat schedule even without an intervening UI frame.");

            core.Tick(clock += 2f);
            ui.RenderRun(run);
            Require(!run.Paused && !run.CountdownActive && run.ActivePattern, "GO must restore the active trap.");
            before = Read<int>(ui, "rhythmBeatIndex");
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before + 1, "GO must emit its release beat exactly once.");
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before + 1, "The next frame must wait for the following beat interval.");

            core.TogglePause(clock += 0.1f);
            ui.RenderRun(run);
            core.TogglePause(clock += 0.1f);
            ui.RenderRun(run);
            Call(ui, "Update");
            Require(Read<bool>(ui, "lastCountdownBeatActive"), "A second resume must establish its countdown state.");
            Write(ui, "nextBeatSoundAt", Time.unscaledTime + 100f);
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.LobbyReady, "Lobby", string.Empty, 0));
            // A new screen can replace the countdown before the old screen gets another Update.
            core.RestartPractice(clock += 0.1f);
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.RunCoreTest, "Practice", string.Empty, 0));
            ui.RenderRun(run);
            Write(ui, "choiceConfirmationCountdownBeatNotBefore", 0f);
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == 1 && !Read<bool>(ui, "lastCountdownWasResume"),
                "A fresh run reached without an intervening lobby Update must begin its own first beat.");

            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.LobbyReady, "Lobby", string.Empty, 0));
            before = Read<int>(ui, "rhythmBeatIndex");
            Write(ui, "nextBeatSoundAt", Time.unscaledTime - 10f);
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before, "Lobby updates must not replay a due gameplay beat.");
            Require(Pulse(ui) == 0f, "The lobby must not retain a gameplay pulse.");
            Debug.Log("Greed Last beat lifecycle passed: live tick -> silent pause -> resume -> interrupted countdown without UI frames -> fresh first beat -> single GO -> immediate new run -> lobby isolation.");
        }

        private static void VerifyOpeningCountdown(GreedLastRuntimeUi ui)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            float clock = Time.realtimeSinceStartup;
            core.RestartPractice(clock);
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.RunCoreTest, "Practice", string.Empty, 0));
            ui.RenderRun(run);
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == 1, "Opening countdown must begin with one beat.");

            core.PauseForAppBackground(clock += 0.2f);
            ui.RenderRun(run);
            Call(ui, "OnApplicationFocus", false);
            Call(ui, "OnApplicationPause", true);
            float remaining = run.StartCountdownRemainingSeconds;
            float distance = run.Distance;
            core.Tick(clock += 3600f);
            ui.RenderRun(run);
            Call(ui, "Update");
            Require(run.Paused && Mathf.Approximately(run.StartCountdownRemainingSeconds, remaining)
                && Mathf.Approximately(run.Distance, distance) && !run.ActivePattern,
                "Long background time must not consume the opening countdown or spawn a trap.");
            Require(Read<int>(ui, "rhythmBeatIndex") == 0, "The backgrounded opening must remain silent without accumulating beats.");

            Call(ui, "OnApplicationFocus", true);
            Require(!CanPlay(ui), "Focus alone must not reopen sensory feedback while the app is paused.");
            Call(ui, "OnApplicationPause", false);
            core.TogglePause(clock += 0.1f);
            ui.RenderRun(run);
            Call(ui, "Update");
            Require(run.ResumeCountdownActive && Read<int>(ui, "rhythmBeatIndex") == 1,
                "Returning to the opening must start a fresh resume beat without catch-up audio.");
            core.Tick(clock += 1.5f);
            ui.RenderRun(run);
            Require(!run.Paused && run.StartCountdownActive && !run.ActivePattern,
                "Completing resume must preserve the unfinished opening, not release a trap early.");
            int before = Read<int>(ui, "rhythmBeatIndex");
            Write(ui, "nextBeatSoundAt", Time.unscaledTime + 100f);
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before, "The unfinished opening must not emit a premature GO cue.");
            core.Tick(clock += 2f);
            ui.RenderRun(run);
            Require(!run.CountdownActive && !run.ActivePattern && run.AutoFlow,
                "Opening completion must leave the pre-trap buffer intact.");
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before + 1, "Actual opening completion must emit one GO cue.");
            Call(ui, "Update");
            Require(Read<int>(ui, "rhythmBeatIndex") == before + 1, "GO must not burst through missed background beats.");
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.LobbyReady, "Lobby", string.Empty, 0));
            Debug.Log("Greed Last opening audio lifecycle passed: first count -> simulated hour in background -> fresh resume -> preserved opening -> single GO and pre-trap buffer. No real waiting or device audio capture.");
        }

        private static float Pulse(GreedLastRuntimeUi ui) => (float)typeof(GreedLastRuntimeUi)
            .GetMethod("GetGameplayBeatPulse", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);

        private static void VerifyInfiniteBeatTempos(GreedLastRuntimeUi ui)
        {
            var core = new GreedLastRunCore();
            GreedLastRunSnapshot run = default;
            core.SnapshotChanged += value => run = value;
            float clock = Time.realtimeSinceStartup;
            core.EnterInfiniteRun();
            core.Tick(clock + 3f);
            core.Tick(clock + 4f);
            Require(run.InfiniteMode && run.ActivePattern && !run.CountdownActive && !run.Stopped,
                "Tempo checks must enter a live infinite run through the real core.");
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.InfiniteRun, "Tempo check", string.Empty, 0));
            for (int threat = 1; threat <= 5; threat++)
            {
                if (threat > 1) core.RaiseInfiniteThreatForTest();
                Require(run.InfiniteThreatLevel == threat, "The tempo fixture must visit every threat exactly once.");
                ui.RenderRun(run);
                Write(ui, "lastCountdownBeatActive", false);
                Write(ui, "nextBeatSoundAt", Time.unscaledTime - 10f);
                int before = Read<int>(ui, "rhythmBeatIndex");
                Call(ui, "Update");
                float expectedInterval = Mathf.Lerp(0.5f, 0.36f, (threat - 1) / 4f);
                Require(Read<int>(ui, "rhythmBeatIndex") == before + 1 && Pulse(ui) == 1f,
                    "Each threat must issue one sound event and one simultaneous visual peak.");
                Require(Mathf.Approximately(Read<float>(ui, "rhythmPulseInterval"), expectedInterval)
                    && Mathf.Abs(Read<float>(ui, "nextBeatSoundAt") - Time.unscaledTime - expectedInterval) < 0.002f,
                    "The visual envelope and next sound must use the same actual threat tempo.");
                Call(ui, "Update");
                Require(Read<int>(ui, "rhythmBeatIndex") == before + 1,
                    "A slow frame must not replay the skipped beats after changing threat.");
            }
            core.ForceStopInfiniteRunForTest();
            ui.RenderRun(run);
            Require(Pulse(ui) == 0f, "An infinite result must hide its last running beat immediately.");
            ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.LobbyReady, "Lobby", string.Empty, 0));
            Debug.Log("Greed Last infinite tempo checks passed: five real-core threat levels, shared sound/visual intervals, one event after a late frame and stopped-result isolation.");
        }

        private static void VerifySynchronizedPulseCurve()
        {
            MethodInfo curve = typeof(GreedLastRuntimeUi).GetMethod("BuildSynchronizedBeatPulse", BindingFlags.Static | BindingFlags.NonPublic);
            float At(float elapsed, float interval) => (float)curve.Invoke(null, new object[] { elapsed, interval });
            foreach (float interval in new[] { 0.5f, 0.465f, 0.43f, 0.395f, 0.36f })
            {
                Require(At(0f, interval) == 1f && At(0.08f, interval) > 0f && At(0.08f, interval) < 1f,
                    "Every normal/infinite tempo must peak on the event and decay smoothly.");
                Require(At(interval, interval) == 0f && At(interval * 4f, interval) == 0f,
                    "Visual beats must not repeat without a new audio-schedule event.");
            }
            Require(At(-0.1f, 0.5f) == 0f && At(0f, 0f) == 0f, "Future or missing beats must not light the HUD.");
            Debug.Log("Greed Last synchronized beat visuals passed: shared event peak, same-frame marker update, independent ambient motion, muted visuals, no phantom pulses, pause/resume reset and five tempos.");
        }

        [MenuItem("Greed Last/Run Trap Cue Publication Check")]
        public static void RunTrapCuePublications()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Trap cue checks require an idle Edit-mode editor.");
            var host = new GameObject("GreedLastTrapCuePublicationCheck");
            GreedLastRuntimeUi ui = null;
            GameObject canvas = null, camera = null;
            try
            {
                ui = host.AddComponent<GreedLastRuntimeUi>();
                GreedLastPrototypeSmokeCheck.InitializeRuntimeUiSmoke(ui, playerControls: true);
                canvas = Read<GameObject>(ui, "ownedCanvas");
                camera = Read<GameObject>(ui, "ownedCamera");
                VerifyTrapCuePublications(ui);
            }
            finally
            {
                if (ui != null) ReleaseEditorAudio(host);
                UnityEngine.Object.DestroyImmediate(host);
                if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas);
                if (camera != null) UnityEngine.Object.DestroyImmediate(camera);
            }
        }

        private static void VerifyTrapCuePublications(GreedLastRuntimeUi ui)
        {
            float volume = Read<float>(ui, "sfxVolume");
            bool playerControls = ui.UsePlayerRunControls;
            FieldInfo musicField = Field("runMusic");
            object originalMusic = musicField.GetValue(ui);
            AudioClip silentClip = AudioClip.Create("isolated_trap_beat", 64, 1, 44100, false);
            var music = (IDisposable)Activator.CreateInstance(musicField.FieldType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { ui.transform, silentClip }, null);
            var pendingBeat = musicField.FieldType.GetField("pendingAccentAt", BindingFlags.Instance | BindingFlags.NonPublic);
            AudioSource Voice(string name) => (AudioSource)musicField.FieldType
                .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(music);
            try
            {
                musicField.SetValue(ui, music);
                SetTransientVolume(ui, 0f);
                for (int mode = 0; mode < 2; mode++)
                {
                    if (ui.UsePlayerRunControls != (mode == 0)) ui.ToggleDevCleanView();
                    var core = new GreedLastRunCore();
                    typeof(GreedLastRunCore).GetField("inputTimingOffsetSeconds", BindingFlags.Instance | BindingFlags.NonPublic)
                        .SetValue(core, 0f);
                    GreedLastRunSnapshot run = default;
                    core.SnapshotChanged += value => run = value;
                    float clock = 20f;
                    core.RestartPractice(clock);
                    core.Tick(clock += 2f);
                    core.RequestNextPattern(clock += 1f);
                    ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.RunCoreTest, "Cue fixture", string.Empty, 0));
                    ui.RenderRun(run);
                    Call(ui, "UpdateRunTimingVisuals");
                    Require(Read<bool>(ui, "lastActivePatternVisual") && !Read<bool>(ui, "targetCuePlayed"),
                        "A fresh first trap must present its entry before its timing cue.");
                    core.Tick(clock += run.Pattern.CoreSeconds - 0.06f);
                    ui.RenderRun(run);
                    Call(ui, "UpdateRunTimingVisuals");
                    Require(Read<bool>(ui, "targetCuePlayed"), "The first timing cue must reach its played state.");
                    // Represent a scheduled beat without submitting an audible clip to the device.
                    double beatTime = AudioSettings.dspTime + 10d;
                    AudioSource earned = Voice("accent");
                    earned.clip = silentClip;
                    pendingBeat.SetValue(music, beatTime);
                    core.HandleInput(run.Pattern.ResponseChannel, clock);
                    ui.RenderRun(run);
                    Require(!run.ActivePattern && run.SuccessCount == 1,
                        "The publication fixture must resolve an early exact core judgement.");
                    Require((double)pendingBeat.GetValue(music) == beatTime,
                        "An early exact input must preserve its upcoming beat during live follow-through.");
                    Require(!Read<bool>(ui, "lastActivePatternVisual") && !Read<bool>(ui, "targetCuePlayed"),
                        "An inactive trap publication must rearm entry and target cues before another UI Update.");
                    core.RequestNextPattern(clock += 0.21f);
                    ui.RenderRun(run);
                    Require(run.ActivePattern && !Read<bool>(ui, "lastActivePatternVisual") && !Read<bool>(ui, "targetCuePlayed"),
                        "The next trap must not inherit already-played cues when no UI Update occurred in the gap.");
                    AudioSource next = Voice("accent");
                    Require((double)pendingBeat.GetValue(music) < 0d && next != earned && next.clip == null
                        && Voice("previousAccent") == earned && earned.clip == silentClip,
                        "The next trap must have a clean voice without canceling the judged trap's pending beat.");
                    Call(ui, "UpdateRunTimingVisuals");
                    Require(Read<bool>(ui, "lastActivePatternVisual") && !Read<bool>(ui, "targetCuePlayed"),
                        "The next displayed trap must recover its entry cue.");
                    core.Tick(clock += run.Pattern.CoreSeconds);
                    ui.RenderRun(run);
                    Call(ui, "UpdateRunTimingVisuals");
                    Require(Read<bool>(ui, "targetCuePlayed"), "The next trap must recover its target cue.");
                    for (int repeat = 0; repeat < 3; repeat++) ui.RenderRun(run);
                    Require(Read<bool>(ui, "lastActivePatternVisual") && Read<bool>(ui, "targetCuePlayed"),
                        "An unchanged active snapshot must not rearm and replay either cue.");
                    next.clip = silentClip;
                    pendingBeat.SetValue(music, AudioSettings.dspTime + 10d);
                    core.TogglePause(clock);
                    ui.RenderRun(run);
                    Require(!Read<bool>(ui, "lastActivePatternVisual") && !Read<bool>(ui, "targetCuePlayed"),
                        "Pause publication must rearm cues even without a paused UI Update.");
                    Require((double)pendingBeat.GetValue(music) < 0d && earned.clip == null && next.clip == null,
                        "Pause must clear both the earned accent and the next cue before another UI Update.");
                }
                Debug.Log("Greed trap cue publications passed: clean/detailed real-core exact judgement, inactive-to-next-trap without UI Update, recovered entry/target states, unchanged redraw deduplication and pause publication. Synthetic ticks and private in-memory calibration only; no preferences, audible output, engine FPS or hardware testing.");
            }
            finally
            {
                musicField.SetValue(ui, originalMusic);
                music.Dispose();
                UnityEngine.Object.DestroyImmediate(silentClip);
                if (ui.UsePlayerRunControls != playerControls) ui.ToggleDevCleanView();
                SetTransientVolume(ui, volume);
                ui.Render(GreedLastPrototypeSmokeCheck.BuildUiScreenSnapshot(GreedLastScreenState.LobbyReady, "Lobby", string.Empty, 0));
            }
        }

        private static void RequireBlocked(GreedLastRuntimeUi ui, AudioSource source, string context)
        {
            Require(!CanPlay(ui) && source.mute, context + " must keep sound and vibration blocked.");
            Write(ui, "lastHapticAt", -10f);
            Call(ui, "PlayHaptic", 0.03f);
            Require(Read<float>(ui, "lastHapticAt") == -10f, context + " must not enqueue a haptic.");
        }

        private static void SetTransientVolume(GreedLastRuntimeUi ui, float value)
        {
            Write(ui, "sfxVolume", value);
            Call(ui, "RefreshAudioPlaybackState");
        }

        private static bool CanPlay(GreedLastRuntimeUi ui) => (bool)typeof(GreedLastRuntimeUi)
            .GetProperty("CanPlaySensoryFeedback", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
        private static FieldInfo Field(string name) => typeof(GreedLastRuntimeUi).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        private static T Read<T>(GreedLastRuntimeUi ui, string name) => (T)Field(name).GetValue(ui);
        private static void Write(GreedLastRuntimeUi ui, string name, object value) => Field(name).SetValue(ui, value);
        private static void Call(GreedLastRuntimeUi ui, string name, params object[] args)
            => typeof(GreedLastRuntimeUi).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, args);
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
