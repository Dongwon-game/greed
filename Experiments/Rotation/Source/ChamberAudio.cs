using System;
using System.Collections.Generic;
using UnityEngine;
using Key = GreedLast.GreedLastRunChannel;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    internal sealed partial class ChamberAudio : IDisposable
    {
        readonly AudioSource music, effects, stroke, warning, reward, strings, pulse, flight, grid, pickup;
        readonly AudioSource[] loops;
        readonly AudioClip left, right, center, exact, good, hit;
        readonly AudioClip[] giftCues;
        readonly AudioClip resonance, core, clear, fall;
        readonly Dictionary<string,AudioClip> generated;
        bool playing, paused, scheduled, escaping;
        float clock, target = -1f;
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
            effects = Voice(.26f);
            warning = Voice(.36f);
            stroke = Voice(.40f);
            stroke.clip = Load("TimingTap");
            reward = Voice(RewardGain);
            powerVoice = Voice(RewardGain);
            // Preserve the clock and direction when the device has a low
            // voice limit. A flourish can briefly involve several one-shots.
            warning.priority=stroke.priority=48;
            powerVoice.priority=160;
            left = Load("TrapLeft");
            right = Load("TrapRight");
            center = Load("TrapCenter");
            exact = Load("EscapeExact");
            good = Load("EscapeGood");
            hit = Load("TrapHit");

            // Only the backing and short cues are permanent. Render just the
            // relevant gift phrases as their room comes into view.
            generated = new Dictionary<string,AudioClip>();
            Compose((name,part)=>generated.Add(name,Render(name,part)),false);
            ComposePowers((slot,part)=>{
                string name="Ability "+slot;
                generated.Add(name,powerSounds[slot]=Render(name,part));
            });
            strings = Voice(0f);
            strings.clip = generated["Low strings"];
            pulse = Voice(0f);
            pulse.clip = generated["Frame drum"];
            flight = Voice(0f);
            flight.clip = generated["Escape"];
            var voices = new List<AudioSource> { music, strings, pulse, flight };
            for(int i=0;i<2;i++)
            {
                var voice=Voice(0f);
                voice.clip=generated[Parts[i]];
                voices.Add(voice);
            }
            for(int i=0;i<SlotCount;i++)voices.Add(Voice(0f));
            // Last lane is always a reference beat, even in practice or at risk zero.
            grid=Voice(0f);
            grid.clip=generated[GridName];
            voices.Add(grid);
            pickup=Voice(PickupGain);
            grid.priority=pickup.priority=48;
            loops = voices.ToArray();
            foreach (var part in loops) part.loop = true;
            giftCues = new AudioClip[GiftCount];
            for(int gift=0;gift<GiftCount;gift++)giftCues[gift]=generated[GiftCue(gift)];
            resonance = generated["Resonance"];
            core = generated["Core"];
            clear = generated["Sunrise"];
            fall = generated["Sealed"];
        }

        // The original harp repeats a four-bar D / D / C / D bass figure.
        static readonly int[] Roots={50,50,48,50};

        static void Compose(Action<string,Phrase> emit,bool includeGiftLoops=true)
        {
            var bass = new Phrase(16);
            var roots = Roots;
            for (int bar = 0; bar < roots.Length; bar++)
            {
                bass.Pluck(bar * 4 + .5f, roots[bar], .78f);
                bass.Pluck(bar * 4 + 1.5f, roots[bar] + 7, .52f);
                bass.Pluck(bar * 4 + 3, roots[bar] - 12, .68f);
            }
            emit("Low strings",bass);

            var drum = new Phrase(8);
            drum.Strike(0, .84f);
            drum.Strike(.75f, .38f);
            drum.Strike(2.5f, .58f);
            drum.Strike(4, .84f);
            drum.Strike(4.75f, .38f);
            drum.Strike(6.5f, .48f);
            drum.Strike(7.5f, .64f);
            emit("Frame drum",drum);

            // The last passage starts at 48s, on the downbeat of both the
            // original loop and this six-bar part. Gradually split the beat.
            var chase = new Phrase(24);
            for (int bar = 0; bar < 6; bar++)
            {
                int root = roots[bar % 4];
                for (int beat = 0; beat < 4; beat++)
                {
                    int at = bar * 4 + beat;
                    chase.Pluck(at, root + (beat % 2 == 0 ? 12 : 7), .64f, .5f);
                    if (bar >= 2) chase.Pluck(at + .5f, root, .42f);
                    if (bar >= 4) chase.Strike(at + .75f, .46f);
                }
            }
            emit("Escape",chase);

            // A rest leaves the exact-hit harp's two attacks in the clear.
            emit("Resonance",Call(.25f, .8f, 0, 77, 81, 86));
            emit("Core",Call(.25f, .9f, 57, 58, 61, 64, 69));
            emit("Sunrise",Call(.375f, .65f, 50, 57, 62, 65, 69, 74));
            emit("Sealed",Call(.5f, .05f, 50, 49, 45));
            ComposeGroove(emit);
            ComposeBand(emit,roots,includeGiftLoops);
        }

        // Exercise the exact playable synthesis without allocating a clip or an audio device.
        internal static int CheckInstruments(string folder)
        {
            var lengths = new Dictionary<string,int>();
            var audio = new Dictionary<string,float[]>();
            Compose((name,part)=>{
                var samples=part.Samples;
                audio.Add(name,samples);
                float peak=0;
                foreach(float value in samples)
                {
                    if(!(Mathf.Abs(value)<1))throw new InvalidOperationException("Invalid sample "+name);
                    peak=Mathf.Max(peak,Mathf.Abs(value));
                }
                if(peak<.05f || samples[0]!=0 || samples[samples.Length-1]!=0)
                    throw new InvalidOperationException("Silent or abrupt part "+name);
                lengths.Add(name,samples.Length);
            });
            for(int gift=0;gift<GiftCount;gift++)
            {
                var cue=audio[GiftCue(gift)];
                if(cue.Length!=Mathf.RoundToInt(Phrase.Rate*(Trial.Passage-Trial.Commit)))
                    throw new InvalidOperationException("Choice spills into next room "+gift);
                Phrase.CheckAttack(cue,0);
                Phrase.CheckAttack(cue,.5f);
            }
            if(lengths.Count!=9+GiftCount+Parts.Length || lengths["Low strings"]!=Phrase.Rate*8 ||
                lengths["Frame drum"]!=Phrase.Rate*4 || lengths["Escape"]!=Phrase.Rate*Trial.Passage)
                throw new InvalidOperationException("Instrument timing");
            CheckBand(folder,audio);
            CheckGroove(folder,audio);
            CheckPowerSound(folder,audio);
            return audio.Count;
        }

        public void Play(Expedition expedition,bool infinite,bool practice)
        {
            if (!music) return;
            Stop();
            arrangement=expedition;
            heardBank=expedition.BankedStake;
            heardLoss=expedition.LostStake;
            night=infinite;
            training=practice;
            // A saved ensemble enters on the very first beat. Finish rendering
            // every slot before starting any voice, including the backing.
            if(night && !training)
                for(int slot=0;slot<SlotCount;slot++)
                    loops[LaneStart+slot].clip=GetPhrase(expedition.Gifts[slot],slot);
            playing = true;
            Mix(expedition.Risk);
            foreach(var part in loops)
                if(part.clip)part.Play();
        }

        public void Sync(float time, int risk)
        {
            if (!Live) return;
            clock = Mathf.Max(0f, time);
            int change=StakeSound(arrangement.BankedStake,arrangement.LostStake,ref heardBank,ref heardLoss);
            if(change>=0)powerStack.Enter(clock,PowerFX.Gold,false);
            MixAccents();
            if(change>=0)powerVoice.PlayOneShot(powerSounds[change],.90f);
            PrepareOffer();
            foreach (var part in loops)
            {
                var loop = part.clip;
                if (!loop || loop.samples == 0) continue;
                // Recover after a stall without seeking over a normal loop seam.
                int sample = (int)((double)clock * loop.frequency % loop.samples);
                int delta = Mathf.Abs(part.timeSamples - sample);
                if (Mathf.Min(delta, loop.samples - delta) > .085f * loop.frequency)
                {
                    part.timeSamples = sample;
                    // Realign an upcoming scheduled cue when a stall has moved
                    // game time away from the audio clock. Do not replay old notes.
                    if(part==grid && scheduled && target>clock)
                    {
                        stroke.Stop();
                        if(warnedAt>clock){warning.Stop();pickup.Stop();}
                        else {warning.clip=null;pickup.clip=null;}
                        scheduled=false;
                    }
                }
            }

            Mix(risk);

            if(target>=0 && !scheduled)SchedulePair();
        }

        internal static float CueLead(float secondsUntilCenter)=>secondsUntilCenter-Trial.Beat;
        void SchedulePair()
        {
            // A single audio clock for both starts. Never replay a warning
            // from before a pause, or a late one after a stalled frame.
            double now=AudioSettings.dspTime;
            void At(AudioSource voice,float lead)
            {
                if(!voice.clip)return;
                if(lead>.02f)voice.PlayScheduled(now+lead);
                else if(lead>=-.045f)voice.Play();
            }
            At(warning,CueLead(target-clock));
            At(pickup,CueLead(target-clock));
            At(stroke,target-clock);
            scheduled=true;
        }

        public void Warn(Key key, float secondsUntilCenter,bool offbeat)
        {
            if (!Live || key == Key.None || secondsUntilCenter<=0) return;
            // Key is the dodge direction. The sistrum comes from the incoming wall.
            warning.Stop();
            warning.clip = key == Key.Left ? right : key == Key.Right ? left : center;
            pickup.Stop();
            pickup.clip=offbeat?generated[PickupName]:null;
            stroke.Stop();
            target=clock+secondsUntilCenter;
            warnedAt=target-Trial.Beat;
            MixAccents();
            Mix(arrangement.Risk);
            SchedulePair();
        }

        public void CancelDevice()
        {
            if(!Live)return;
            stroke.Stop();
            warning.Stop();
            pickup.Stop();
            target=warnedAt=-1;
            scheduled=false;
            MixAccents();
        }

        public void Judge(Result result)
        {
            if (!Live || result == Result.None) return;
            if(result==Result.Miss && target>clock)CancelDevice();
            AudioClip cue = result == Result.Success ? exact : result == Result.Good ? good : hit;
            if (cue) effects.PlayOneShot(cue);
        }

        public void Choice(int gift)
        {
            if (!Live || (uint)gift >= giftCues.Length) return;
            reward.PlayOneShot(giftCues[gift]);
            Mix(arrangement.Risk);
        }

        public void Resonance()
        {
            if (Live) reward.PlayOneShot(resonance, .56f);
        }

        float soloAt=-10;
        public void Solo(int gift)
        {
            if(!Live || (uint)gift>=GiftCount)return;
            soloAt=clock;
            reward.PlayOneShot(giftCues[gift],.56f);
        }

        public void Core()
        {
            if (!Live || escaping) return;
            escaping = true;
            reward.PlayOneShot(core);
        }

        public void EndRun(bool won)
        {
            bool audible = Live;
            int change=audible?StakeSound(arrangement.BankedStake,arrangement.LostStake,ref heardBank,ref heardLoss):-1;
            Stop();
            if(!audible)return;
            if(change>=0)powerVoice.PlayOneShot(powerSounds[change],.76f);
            reward.PlayOneShot(won ? clear : fall, change>=0?.56f:.82f);
        }

        public void Pause(bool value)
        {
            if (!playing || !music || paused == value) return;
            paused = value;
            foreach (var part in loops)
                if (part.clip) { if (paused) part.Pause(); else part.UnPause(); }
            if (!paused) return;
            StopAccents();
            // Restore a pending cue against game time, not the elapsed pause.
            if(warnedAt<=clock){warning.clip=null;pickup.clip=null;}
            if (target <= clock) target = -1f;
        }

        void StopAccents()
        {
            warning.Stop();
            pickup.Stop();
            stroke.Stop();
            effects.Stop();
            reward.Stop();
            powerVoice.Stop();
            powerStack=default;
            reward.volume=powerVoice.volume=RewardGain;
            scheduled = false;
        }

        public void Stop()
        {
            if (!music) return;
            foreach (var part in loops){part.Stop();part.volume=0;}
            for(int i=LaneStart;i<LaneStart+SlotCount;i++)loops[i].clip=null;
            foreach(var clip in phrases.Values)UnityEngine.Object.Destroy(clip);
            phrases.Clear();
            arrangement=null;
            soloAt=-10;
            warnedAt=-1;
            StopAccents();
            playing = paused = escaping = false;
            clock = 0f;
            target = -1f;
        }

        public void Dispose()
        {
            Stop();
            if (music) UnityEngine.Object.Destroy(music.gameObject);
            if (generated == null) return;
            foreach (var clip in generated.Values) UnityEngine.Object.Destroy(clip);
            generated.Clear();
        }

        static Phrase Call(float spacing, float brightness, params int[] notes)
        {
            var phrase = new Phrase((notes.Length - 1) * spacing + 1.5f);
            for (int i = 0; i < notes.Length; i++)
                if (notes[i] != 0) phrase.Pluck(i * spacing, notes[i], .76f, brightness);
            return phrase;
        }

        static AudioClip Render(string name, Phrase phrase)
        {
            var clip = AudioClip.Create(name, phrase.Samples.Length, 1, Phrase.Rate, false);
            clip.SetData(phrase.Samples, 0);
            return clip;
        }

        // All offsets are in beats, including the sixteenths in the escape.
        // Mono keeps the sides free for the existing stereo wall warnings.
        sealed partial class Phrase
        {
            public const int Rate = 24000;
            public readonly float[] Samples;
            static int Index(float beat) => Mathf.RoundToInt(beat * Trial.Beat * Rate);

            public Phrase(float beats) => Samples = new float[Index(beats)];

            public static void CheckAttack(float[] samples,float beat)
            {
                int start = Index(beat);
                int end = Mathf.Min(samples.Length, start + Index(.08f));
                for (int i = start; i < end; i++)
                    if (Mathf.Abs(samples[i]) > .14f) return;
                throw new InvalidOperationException("Missing path accent at beat " + beat);
            }

            public void Ring(float beat, int midi, float gain)
            {
                int first = Index(beat);
                float pitch = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
                for (int i = first; i < Samples.Length; i++)
                {
                    float t = (i - first) / (float)Rate;
                    float phase = 2 * Mathf.PI * pitch * t;
                    float edge = Mathf.Clamp01(t * 540f) * Mathf.Clamp01((Samples.Length - i - 1) / (Rate * .025f));
                    float decay = Mathf.Exp(-9f * t);
                    float bronze = .27f * Mathf.Sin(2.76f * phase) + .16f * Mathf.Sin(5.41f * phase);
                    Samples[i] += gain * edge * decay * (.57f * Mathf.Sin(phase) + decay * bronze);
                }
            }

            public void Pluck(float beat, int midi, float gain, float brightness = 0f)
            {
                int first = Index(beat);
                int end = Mathf.Min(Samples.Length, first + Index(1.5f));
                float pitch = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
                for (int i = first; i < end; i++)
                {
                    float t = (i - first) / (float)Rate;
                    float phase = 2 * Mathf.PI * pitch * t;
                    float decay = Mathf.Exp(-6f * t);
                    float edge = Mathf.Clamp01(t * 220f) * Mathf.Clamp01((end - i - 1) / (Rate * .02f));
                    float ring = .19f * Mathf.Sin(2.003f * phase) + brightness *
                        (.13f * Mathf.Sin(3.01f * phase) + .08f * Mathf.Sin(4.16f * phase));
                    Samples[i] += gain * edge * decay * (.67f * Mathf.Sin(phase) + decay * ring);
                }
            }

            public void Strike(float beat, float gain,float hz=73.4f)
            {
                int first = Index(beat);
                int end = Mathf.Min(Samples.Length, first + Index(.5f));
                for (int i = first; i < end; i++)
                {
                    float t = (i - first) / (float)Rate;
                    float phase = 2 * Mathf.PI * (hz * t + 1.25f * (1f - Mathf.Exp(-32f * t)));
                    float edge = Mathf.Clamp01(t * 650f) * Mathf.Clamp01((end - i - 1) / (Rate * .01f));
                    Samples[i] += gain * edge * Mathf.Exp(-16f * t) *
                        (.78f * Mathf.Sin(phase) + .18f * Mathf.Sin(1.55f * phase));
                }
            }
        }
    }
}
