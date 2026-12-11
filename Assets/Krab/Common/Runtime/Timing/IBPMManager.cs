using System;

namespace Krab.Common.Timing
{
    public interface IBPMManager
    {
        public event Action OnBeat;
        public double Beat { get; }
        public float CurrentBpm { get; }
        public void SetBpm(float bpm);

        /// <summary>
        /// Sets bpm at once and takes this moment as a beat's head (a tap): the beat runs a little faster or slower
        /// for one beat and lands on the next head on time, never going back.
        /// </summary>
        public void AlignBpm(float bpm);
    }
}
