using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // Moves on top of the layout's own: rising up from below on the beat (all at once or in a wave), flapping down
    // and back one after another, and the whole arrangement turning upside down.
    public sealed partial class WorldArrangement
    {
        public static readonly string[] MotionNames = { "なし", "せり上がり（一斉）", "せり上がり（波）", "波打ち" };

        // A rise or a flap comes round every this many beats.
        private const float MotionBeats = 2f;
        // In a wave, the last one is this many beats after the first.
        private const float WaveBeats = 1f;
        private const float FlapDegrees = 80f;
        // Turning upside down (or back) takes this many beats.
        private const float FlipBeats = 4f;

        private readonly PrefsInt _motion = new(Key + "Motion", 0);

        private float _flipAngle;
        private float _flipTarget;

        // Upside down, or back up, over a few beats.
        private void Flip() => _flipTarget = _flipTarget > 90f ? 0f : 180f;

        private void UpdateFlip(double beatDelta)
        {
            _flipAngle = Mathf.MoveTowards(_flipAngle, _flipTarget, (float)beatDelta * 180f / FlipBeats);
        }

        // The whole arrangement turned about the screen's level axis, eased.
        private Quaternion FlipTurn() =>
            Quaternion.AngleAxis(Mathf.SmoothStep(0f, 180f, _flipAngle / 180f), Vector3.right);

        private int Motion => Mathf.Clamp(_motion.Get(), 0, MotionNames.Length - 1);

        // How far below its place the i-th is now (screen up), rising out of it with a little overshoot.
        private float Sink(int i, int count, float beats, float depth)
        {
            if (Motion is not (1 or 2)) return 0f;

            var delay = Motion == 2 && count > 1 ? i / (count - 1f) * WaveBeats : 0f;
            var p = Mathf.Repeat((beats - delay) / MotionBeats, 1f);
            float up;
            if (p < 0.2f) up = BackOut(p / 0.2f);
            else if (p < 0.8f) up = 1f;
            else up = 1f - Mathf.SmoothStep(0f, 1f, (p - 0.8f) / 0.2f);
            return (1f - up) * depth;
        }

        // Falling over and standing up again about its own crosswise axis, one after another.
        private Quaternion Flap(int i, int count, float beats)
        {
            if (Motion != 3) return Quaternion.identity;

            var order = count > 1 ? i / (float)count : 0f;
            var swing = Mathf.Sin(Mathf.PI * 2f * (beats / MotionBeats - order));
            return Quaternion.AngleAxis(FlapDegrees * Mathf.Max(0f, swing), Vector3.right);
        }

        private static float BackOut(float t)
        {
            const float overshoot = 1.7f;
            t -= 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }
    }
}
