using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // Dropping and coming back by itself, on the beat: in the last few beats of every cycle the things held fall (the
    // Drop pad's own fall), and a few beats after they began to fall they are cleared and the arrangement is back in
    // its layout, growing in from small.
    public sealed partial class WorldArrangement
    {
        private const int MaxCycleBeats = 32;
        // Coming back grows from small to whole over this many beats, easing out.
        private const float AppearBeats = 1f;
        // A cycle's drop is let go within this many beats of its time (a frame lands in it, whatever the frame rate).
        private const float DropWindowBeats = 1f;

        // The cycle in beats (0 is off), the last beats of it in which they fall, and the beats from the start of the
        // fall to the return.
        private readonly PrefsInt _cycleBeats = new(Key + "Cycle Beats", 0);
        private readonly PrefsInt _cycleFallBeats = new(Key + "Cycle Fall Beats", 2);
        private readonly PrefsInt _cycleBackBeats = new(Key + "Cycle Back Beats", 4);

        private bool _cycleWaiting;
        private double _cycleDropBeat;
        private int _cycleLayout;
        private long _cycleDoneStep = long.MinValue;
        private double _appearBeat = double.NegativeInfinity;

        // From the cycle's clock (counted from beat 0, so it lands on the grid).
        private void UpdateCycle(double beat)
        {
            var cycle = Mathf.Clamp(_cycleBeats.Get(), 0, MaxCycleBeats);
            if (cycle <= 0)
            {
                _cycleWaiting = false;
                _cycleDoneStep = long.MinValue;
                return;
            }

            if (_cycleWaiting)
            {
                // Also back at once if the clock jumped back past the fall.
                if (beat >= _cycleDropBeat + Mathf.Max(1, _cycleBackBeats.Get()) || beat < _cycleDropBeat)
                    ComeBack(beat);
                return;
            }

            if (!IsOn) return;

            var step = (long)System.Math.Floor(beat / cycle);
            var fall = Mathf.Clamp(_cycleFallBeats.Get(), 1, cycle);
            var into = beat - step * cycle - (cycle - fall);
            if (step == _cycleDoneStep || into < 0.0 || into >= DropWindowBeats) return;

            Drop();
            // Held not drawn yet, or nothing to drop: try again on the next frame.
            if (IsOn) return;

            _cycleDoneStep = step;
            _cycleWaiting = true;
            _cycleDropBeat = beat;
            _cycleLayout = _lastLayout;
        }

        private void ComeBack(double beat)
        {
            _cycleWaiting = false;
            ClearDropped();
            _layout.Set(Mathf.Clamp(_cycleLayout, 1, ArrangementSamplers.All.Length));
            _appearBeat = beat;
        }

        // How whole the things are now: small to full, easing out, after coming back.
        private float AppearScale(double beat)
        {
            var t = Mathf.Clamp01((float)((beat - _appearBeat) / AppearBeats));
            if (t >= 1f) return 1f;

            var rest = 1f - t;
            return Mathf.Max(0.02f, 1f - rest * rest * rest);
        }
    }
}
