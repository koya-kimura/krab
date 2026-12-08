using Krab.Common.Timing;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// The world's own time, which stops while the world is frozen (静) and goes on from the same moment after.
    /// World components read it instead of Time and the BPM's beat; the BPM, the text layers and the console keep
    /// Unity's time and go on. Shaders read the time as <c>_WorldTime</c>.
    /// </summary>
    public static class WorldClock
    {
        private static readonly int WorldTimeId = Shader.PropertyToID("_WorldTime");

        private static float _frozenAt;
        private static float _pausedSeconds;
        private static double _frozenBeat;
        private static double _pausedBeats;

        /// <summary>Beats per second without a BPM manager (120 BPM).</summary>
        public const float FallbackBeatsPerSecond = 2f;

        public static bool Frozen { get; private set; }

        /// <summary>Seconds of world time; stays put while frozen.</summary>
        public static float Time => (Frozen ? _frozenAt : UnityEngine.Time.time) - _pausedSeconds;

        /// <summary>This frame's step of world time: 0 while frozen.</summary>
        public static float DeltaTime => Frozen ? 0f : UnityEngine.Time.deltaTime;

        /// <summary>The world's beat from the BPM's (real) beat: it stays put while frozen.</summary>
        public static double Beat(double realBeat) => (Frozen ? _frozenBeat : realBeat) - _pausedBeats;

        /// <summary>
        /// The world's beat from <paramref name="bpm"/>, or from world time at <see cref="FallbackBeatsPerSecond"/>
        /// without one; it stays put while frozen.
        /// </summary>
        public static double Beat(IBPMManager bpm) => bpm != null ? Beat(bpm.Beat) : Time * FallbackBeatsPerSecond;

        /// <summary>Stops or restarts the world; realBeat is the BPM's beat now (0 without a BPM).</summary>
        public static void SetFrozen(bool frozen, double realBeat)
        {
            if (frozen == Frozen) return;

            if (frozen)
            {
                _frozenAt = UnityEngine.Time.time;
                _frozenBeat = realBeat;
            }
            else
            {
                _pausedSeconds += UnityEngine.Time.time - _frozenAt;
                _pausedBeats += realBeat - _frozenBeat;
            }

            Frozen = frozen;
        }

        /// <summary>Publishes the world time to shaders; once a frame, from whoever owns the freeze.</summary>
        public static void PublishToShaders() => Shader.SetGlobalFloat(WorldTimeId, Time);

        // Static state outlives Play sessions when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Frozen = false;
            _frozenAt = 0f;
            _pausedSeconds = 0f;
            _frozenBeat = 0d;
            _pausedBeats = 0d;
            Shader.SetGlobalFloat(WorldTimeId, 0f);
        }
    }
}
