using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// Traffic lights: at each crossing, north–south and east–west take turns with green, amber, and a moment of red
    /// both ways so the crossing clears. Each crossing starts its cycle at its own point, so they do not all change at
    /// once. Crossings without cross traffic stay green.
    /// </summary>
    public sealed class SkylineSignals
    {
        private readonly SkylineStreets _streets;
        private readonly float[] _offsets;

        public SkylineSignals(SkylineStreets streets, int seed)
        {
            _streets = streets;
            _offsets = new float[streets.NodeCount];
            var random = new System.Random(seed);
            for (var node = 0; node < _offsets.Length; node++)
                _offsets[node] = (float)random.NextDouble();
        }

        public float GreenSeconds { get; set; } = 12f;
        public float AmberSeconds { get; set; } = 3f;
        public float AllRedSeconds { get; set; } = 1.5f;

        /// <summary>The light facing a car arriving at the crossing going this way.</summary>
        public SignalLight State(int node, int direction, float time)
        {
            if (!_streets.HasSignal(node)) return SignalLight.Green;

            var half = Mathf.Max(0.1f, GreenSeconds) + Mathf.Max(0f, AmberSeconds) + Mathf.Max(0f, AllRedSeconds);
            var phase = Mathf.Repeat(time + _offsets[node] * half * 2f + ((direction & 1) == 0 ? 0f : half), half * 2f);
            if (phase < GreenSeconds) return SignalLight.Green;
            if (phase < GreenSeconds + AmberSeconds) return SignalLight.Amber;

            return SignalLight.Red;
        }
    }

    public enum SignalLight
    {
        Green,
        Amber,
        Red
    }
}
