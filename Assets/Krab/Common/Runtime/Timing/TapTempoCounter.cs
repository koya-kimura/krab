using System;
using System.Collections.Generic;

namespace Krab.Common.Timing
{
    /// <summary>
    /// Taps in, a tempo out: the BPM of the last taps' average interval. A pause longer than the timeout starts over,
    /// and a tap hard on the last one (one press read twice) is ignored.
    /// </summary>
    public sealed class TapTempoCounter
    {
        /// <summary>A pause this long (seconds) starts a new count.</summary>
        public const double TimeoutSeconds = 2.0;

        /// <summary>Taps closer than this (seconds) are one tap: 1200 BPM, faster than any hand.</summary>
        public const double MinIntervalSeconds = 0.05;

        private readonly List<double> _times = new();

        /// <summary>The taps counted so far (at most the last tap count's worth).</summary>
        public int Count => _times.Count;

        /// <summary>Forgets the taps once the last is longer ago than the timeout.</summary>
        public void Expire(double now)
        {
            if (_times.Count > 0 && now - _times[^1] > TimeoutSeconds) _times.Clear();
        }

        public void Clear() => _times.Clear();

        /// <summary>
        /// One tap at time (seconds), averaging the last tapCount taps (2 or more). True with the BPM from the second
        /// tap on; false for the first tap, or a tap ignored.
        /// </summary>
        public bool Tap(double time, int tapCount, out float bpm)
        {
            bpm = 0f;
            Expire(time);
            if (_times.Count > 0 && time - _times[^1] < MinIntervalSeconds) return false;

            _times.Add(time);
            var count = Math.Max(2, tapCount);
            while (_times.Count > count) _times.RemoveAt(0);
            if (_times.Count < 2) return false;

            var duration = _times[^1] - _times[0];
            if (duration <= 0) return false;

            bpm = (float)(60.0 * (_times.Count - 1) / duration);
            return true;
        }
    }
}
