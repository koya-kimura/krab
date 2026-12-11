using System;

namespace Krab.Common.Timing
{
    /// <summary>
    /// Bringing the beat onto a tap without a jump: the tap is a beat's head, so the beat runs a little faster or
    /// slower for one beat and lands on the next head one period after the tap. It never runs backward.
    /// </summary>
    public static class BeatAlignment
    {
        /// <summary>
        /// The beat to reach (the next head after the one nearest the tap) and the speed (beats per second) that
        /// reaches it one period of bpm from now, from beat at the tap. Half to one and a half times bpm's speed.
        /// </summary>
        public static double Rate(double beat, float bpm, out double target)
        {
            target = Math.Round(beat) + 1.0;
            return (target - beat) * bpm / 60.0;
        }
    }
}
