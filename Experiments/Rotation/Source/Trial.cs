using System;
using System.Reflection;
using UnityEngine;
using GreedLast;
using Key = GreedLast.GreedLastRunChannel;
using Move = GreedLast.GreedLastAvoidanceType;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    // Indices in a cross section viewed from the runner's rear, starting at the floor.
    internal enum Face { Floor, Right, Ceiling, Left }

    internal static class Trial
    {
        public const float Beat = 0.5f, Passage = 24 * Beat, Duration = Passage * 5;
        public const float ForkSight = 5.5f, ForkOpen = 7.75f, Commit = 11.5f;
        public const float Speed = GreedLastRunCore.RunSpeedMetersPerSecond;
        public static readonly string[] Names = { "바닥", "오른벽", "천장", "왼벽" };
        public static readonly string[] Actions = { "점프", "왼쪽 회피", "숙이기", "오른쪽 회피" };
        public static readonly string[] Keys = { "가운데", "왼쪽", "가운데", "오른쪽" };
        public static readonly float[] Centers = { 4 * Beat, 8.5f * Beat, 12 * Beat, 16 * Beat };
        public static Face Relative(Face source, Face footing) => (Face)(((int)source + 4 - (int)footing) % 4);
        public static Key Touch(float fraction) => fraction < 1f/3 ? Key.Left : fraction < 2f/3 ? Key.Center : Key.Right;
    }

    internal readonly struct Gate
    {
        public readonly Face Source, Side;
        public readonly GreedLastPatternModel Pattern;
        public readonly float Center;
        // The second blade is shown with the first, but never accepts the first tap.
        // The latest first deadline is +.44s. Both full Good windows still fit.
        public readonly bool SecondStrike;
        public float Warning=>Center-Trial.Beat;
        public float Start => Center - Mathf.Min(SecondStrike ? Trial.Beat : .85f, Pattern.CoreSeconds);
        public float Deadline => Center + Mathf.Max(Pattern.HitSeconds - Pattern.CoreSeconds, Pattern.GoodWindowSeconds);
        public Key Answer => Pattern.ResponseChannel;
        public Gate(GreedLastPatternModel original, Face footing, float center, bool secondStrike=false)
        {
            if (GreedLastRunCore.IsRotationPattern(original)) throw new ArgumentException("Legacy corner input");
            Source = original.AvoidanceType == Move.Jump ? Face.Floor : original.AvoidanceType == Move.Slide
                ? Face.Ceiling : original.Channel == Key.Left ? Face.Left : original.Channel == Key.Right
                ? Face.Right : throw new ArgumentException("Unspecified source");
            Side = Trial.Relative(Source, footing);
            Center = center;
            SecondStrike = secondStrike;
            Move pose = Side == Face.Floor ? Move.Jump : Side == Face.Ceiling ? Move.Slide : Move.Twist;
            var channel = Side == Face.Left ? Key.Left : Side == Face.Right ? Key.Right : Key.Center;
            Pattern = new GreedLastPatternModel(original.PatternId, channel, original.TimingType,
                Trial.Names[(int)Side], original.TelegraphSeconds, original.CoreSeconds, original.SuccessWindowSeconds,
                original.GoodWindowSeconds, original.HitSeconds, pose);
        }
    }

    // Only compiled inside the disposable standalone. Drive one real practice judgement per
    // gate. Never call the main bootstrap, an economy, persistent save or calibration setters.
    internal sealed class Judge
    {
        readonly GreedLastRunCore core = new GreedLastRunCore();
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo Current = typeof(GreedLastRunCore).GetField("currentPattern", Private);
        GreedLastRunSnapshot last;
        public readonly GreedLastPatternModel[] Sources;
        public Judge()
        {
            core.SnapshotChanged += snapshot => last = snapshot;
            var deck = (GreedLastPatternModel[])typeof(GreedLastRunCore).GetField("patternDeck", Private).GetValue(core);
            Sources = new[] { deck[0], deck[2], deck[1], deck[3] };
            if (GreedLastRunCore.LoadStoredInputTimingOffsetSeconds() != 0f)
                throw new InvalidOperationException("Lab requires an isolated neutral profile");
        }
        public Result Decide(Gate gate, Key tap, float delta)
        {
            core.RestartPractice(0f);
            core.Tick(2f);
            core.Tick(3f);
            if (!last.ActivePattern || last.CountdownActive) throw new InvalidOperationException("Practice not ready");
            Current.SetValue(core, gate.Pattern);
            if (tap == Key.None) core.Tick(3f + gate.Pattern.HitSeconds + 0.5f);
            else core.HandleInput(tap, 3f + (gate.Pattern.CoreSeconds + delta));
            if (last.LastResult == Result.None) throw new InvalidOperationException("No practice judgement");
            return last.LastResult;
        }
    }
}
