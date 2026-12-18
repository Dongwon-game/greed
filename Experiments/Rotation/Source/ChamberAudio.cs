using System;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed class ChamberAudio : IDisposable
    {
        readonly AudioSource music, effects, stroke, drum, reward;
        readonly AudioClip left, right, center, exact, good, hit;
        bool playing, paused, scheduled;
        float clock, target = -1f;
        int lastEighth = -1;
        bool Live => playing && !paused && music != null;

        public ChamberAudio(Transform parent)
        {
            if (Application.isBatchMode || Array.Exists(Environment.GetCommandLineArgs(), arg =>
                arg.Equals("-chamberCheck", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("-disableaudio", StringComparison.OrdinalIgnoreCase))) return;

            var host = new GameObject("Chamber instruments");
            host.transform.SetParent(parent, false);
            AudioSource Voice(float gain)
            {
                var voice = host.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.volume = gain;
                return voice;
            }
            AudioClip Load(string name) => Resources.Load<AudioClip>("GreedLast/RunAudio/" + name);
            music = Voice(.39f);
            music.clip = Load("PyramidRunLoop");
            music.loop = true;
            effects = Voice(.36f);
            stroke = Voice(.31f);
            stroke.clip = Load("TimingTap");
            drum = Voice(.11f);
            drum.pitch = .65f;
            reward = Voice(.33f);
            left = Load("TrapLeft");
            right = Load("TrapRight");
            center = Load("TrapCenter");
            exact = Load("EscapeExact");
            good = Load("EscapeGood");
            hit = Load("TrapHit");
        }

        public void Play()
        {
            if (!music) return;
            Stop();
            playing = true;
            if (music.clip) music.Play();
        }

        public void Sync(float time, int risk)
        {
            if (!Live) return;
            clock = Mathf.Max(0f, time);
            var loop = music.clip;
            if (loop && loop.samples > 0)
            {
                // Recover after a stall without seeking over a normal loop seam.
                int sample = (int)((double)clock * loop.frequency % loop.samples);
                int delta = Mathf.Abs(music.timeSamples - sample);
                if (Mathf.Min(delta, loop.samples - delta) > .085f * loop.frequency)
                    music.timeSamples = sample;
            }

            // Add quiet syncopation as risk rises. Never retime the main 120 BPM loop.
            int eighth = Mathf.FloorToInt(clock * 4f);
            if (eighth != lastEighth)
            {
                lastEighth = eighth;
                int step = eighth % 8;
                if (clock - eighth * .25f < .06f && stroke.clip &&
                    ((risk >= 2 && step == 3) || (risk >= 4 && step == 7)))
                    drum.PlayOneShot(stroke.clip);
            }
            if (target >= 0f && !scheduled && stroke.clip)
            {
                float lead = target - clock;
                if (lead > .02f) stroke.PlayScheduled(AudioSettings.dspTime + lead);
                else if (lead >= -.045f) stroke.Play();
                scheduled = true;
            }
        }

        public void Warn(Key key, float secondsUntilCenter = -1f)
        {
            if (!Live || key == Key.None) return;
            // Key is the dodge direction. The sistrum comes from the incoming wall.
            AudioClip cue = key == Key.Left ? right : key == Key.Right ? left : center;
            if (cue) effects.PlayOneShot(cue, .75f);
            stroke.Stop();
            target = secondsUntilCenter >= 0f ? clock + secondsUntilCenter : -1f;
            scheduled = false;
        }

        public void Judge(Result result)
        {
            if (!Live || result == Result.None) return;
            AudioClip cue = result == Result.Success ? exact : result == Result.Good ? good : hit;
            if (cue) effects.PlayOneShot(cue);
        }

        public void Choice(int path)
        {
            if (!Live || !exact) return;
            reward.pitch = path == 0 ? .75f : path == 1 ? 1f : 1.5f;
            reward.PlayOneShot(exact);
        }

        public void Pause(bool value)
        {
            if (!playing || !music || paused == value) return;
            paused = value;
            if (!paused) { music.UnPause(); return; }
            music.Pause();
            StopAccents();
            // Restore a pending cue against game time, not the elapsed pause.
            if (target <= clock) target = -1f;
        }

        void StopAccents()
        {
            stroke.Stop();
            effects.Stop();
            drum.Stop();
            reward.Stop();
            scheduled = false;
        }

        public void Stop()
        {
            if (!music) return;
            music.Stop();
            StopAccents();
            playing = paused = false;
            clock = 0f;
            lastEighth = -1;
            target = -1f;
        }

        public void Dispose()
        {
            if (!music) return;
            Stop();
            UnityEngine.Object.Destroy(music.gameObject);
        }
    }
}
