using System;
using UnityEngine;

namespace GreedLast
{
    internal sealed class GreedLastRunMusic : IDisposable
    {
        internal const float ReferenceBeatSeconds = 0.5f;
        internal const string ResourcePath = "GreedLast/RunAudio/";
        private const float MixGain = 0.43f;
        private const float SeekToleranceSeconds = 0.085f;
        private const float LateAccentToleranceSeconds = 0.045f;
        private const float MinimumScheduleLeadSeconds = 0.018f;
        private readonly AudioSource source;
        private AudioSource accent;
        private AudioSource previousAccent;
        private readonly GreedLastRunMusicClock clock = new GreedLastRunMusicClock();
        private double pendingAccentAt = -1d;
        private bool playing;

        internal GreedLastRunMusic(Transform host, AudioClip clip)
        {
            var player = new GameObject("Greed run music");
            player.transform.SetParent(host, false);
            source = player.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = clip;
            source.spatialBlend = 0f;
            accent = CreateAccent(player);
            previousAccent = CreateAccent(player);
        }

        private static AudioSource CreateAccent(GameObject player)
        {
            AudioSource voice = player.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            return voice;
        }

        internal bool Update(float distance, float beatSeconds, bool live, float volume, out int beat)
        {
            bool pulse = clock.Advance(distance, beatSeconds, live, out beat);
            if (!live || volume <= 0f || AudioListener.volume <= 0f)
            {
                Stop();
                return pulse;
            }

            AudioClip clip = source.clip;
            int targetSample = (int)(clock.ReferenceSeconds * clip.frequency % clip.samples);
            source.pitch = ReferenceBeatSeconds / beatSeconds;
            source.volume = volume * MixGain;
            if (!playing)
            {
                source.timeSamples = targetSample;
                source.Play();
                playing = true;
            }
            else
            {
                int difference = Mathf.Abs(targetSample - source.timeSamples);
                if (Mathf.Min(difference, clip.samples - difference) > SeekToleranceSeconds * clip.frequency)
                    source.timeSamples = targetSample;
            }
            return pulse;
        }

        internal void Stop()
        {
            if (!playing) return;
            source.Stop();
            playing = false;
        }

        internal void CueTrapBeat(AudioClip clip, float secondsFromCenter, float volume)
        {
            if (volume <= 0f || AudioListener.volume <= 0f || secondsFromCenter > LateAccentToleranceSeconds) return;

            ClearVoice(accent);
            pendingAccentAt = -1d;
            accent.clip = clip;
            accent.volume = volume;
            if (secondsFromCenter > -MinimumScheduleLeadSeconds)
            {
                accent.Play();
                return;
            }

            pendingAccentAt = AudioSettings.dspTime - secondsFromCenter;
            accent.PlayScheduled(pendingAccentAt);
        }

        internal void BeginTrap(bool previousJudged)
        {
            if (!previousJudged)
            {
                StopTrapBeat();
                return;
            }
            // A calibrated early dodge can open the next trap before the previous target.
            // Rotate the sources without stopping or rescheduling the earned accent.
            if (accent.clip != null && (pendingAccentAt > AudioSettings.dspTime || accent.isPlaying))
            {
                ClearVoice(previousAccent);
                (previousAccent, accent) = (accent, previousAccent);
            }
            else
            {
                ClearVoice(accent);
            }
            pendingAccentAt = -1d;
        }

        internal void StopTrapBeat()
        {
            ClearVoice(accent);
            ClearVoice(previousAccent);
            pendingAccentAt = -1d;
        }

        private static void ClearVoice(AudioSource voice)
        {
            if (voice.clip == null) return;
            voice.Stop();
            voice.clip = null;
        }

        internal void Reset()
        {
            Stop();
            StopTrapBeat();
            clock.Reset();
        }

        public void Dispose()
        {
            Stop();
            StopTrapBeat();
            if (Application.isPlaying) UnityEngine.Object.Destroy(source.gameObject);
            else UnityEngine.Object.DestroyImmediate(source.gameObject);
        }
    }

    // Distance accumulates only as the run advances. Pattern-local elapsed time starts over at each trap.
    internal sealed class GreedLastRunMusicClock
    {
        private float previousDistance;
        private double beats;
        private int lastBeat = -1;

        internal double ReferenceSeconds => beats * GreedLastRunMusic.ReferenceBeatSeconds;

        internal bool Advance(float distance, float beatSeconds, bool live, out int beat)
        {
            if (distance < previousDistance) Reset();
            if (live)
                beats += ((double)distance - previousDistance) / GreedLastRunCore.RunSpeedMetersPerSecond / beatSeconds;
            previousDistance = distance;
            beat = (int)Math.Floor(beats + 0.00001);
            if (!live || beat == lastBeat) return false;
            lastBeat = beat;
            return true;
        }

        internal void Reset()
        {
            previousDistance = 0f;
            beats = 0d;
            lastBeat = -1;
        }
    }
}
