using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    // The time of day: the world's own look is day, then dusk, night and fog in turn. Set by hand, or run round in a
    // few beats like a time-lapse while everything else moves at its own speed. Only what is sent to the shaders
    // changes; the saved look stays.
    public sealed partial class WorldAtmosphere
    {
        public static readonly string[] TimeCycleNames = { "オフ", "2拍", "4拍", "8拍", "16拍", "32拍" };
        private static readonly int[] TimeCycleBeats = { 0, 2, 4, 8, 16, 32 };

        private static readonly Sky Dusk = new(new Color(0.22f, 0.18f, 0.32f), new Color(1f, 0.52f, 0.28f),
            new Color(0.3f, 0.2f, 0.16f), new Color(1f, 0.72f, 0.5f), 0.9f, 6f, 1f);
        private static readonly Sky Night = new(new Color(0.01f, 0.015f, 0.045f), new Color(0.07f, 0.09f, 0.18f),
            new Color(0.03f, 0.03f, 0.05f), new Color(0.55f, 0.65f, 1f), 0.15f, 30f, 0.8f);
        private static readonly Sky Mist = new(new Color(0.72f, 0.73f, 0.74f), new Color(0.86f, 0.86f, 0.85f),
            new Color(0.6f, 0.6f, 0.6f), Color.white, 0.25f, 45f, 3f);

        // 0 is the world's own look (day); 0.25 dusk, 0.5 night, 0.75 fog, and round.
        private readonly PrefsFloat _timeOfDay = new("Arbor Time Of Day", 0f);
        private readonly PrefsInt _timeCycle = new("Arbor Time Cycle", 0);

        /// <summary>The keys of the show console's lights panel for the time of day.</summary>
        public static (string Group, string[] Keys)[] TimeLive => new[]
        {
            ("時刻", new[] { "Arbor Time Of Day|時刻", "Arbor Time Cycle|周回" })
        };

        // Where in the day it is now: the set time, moved on by the beats when it runs round.
        private float TimeOfDay(double beat)
        {
            var beats = TimeCycleBeats[Mathf.Clamp(_timeCycle.Get(), 0, TimeCycleBeats.Length - 1)];
            var time = _timeOfDay.Get() + (beats > 0 ? (float)(beat / beats % 1.0) : 0f);
            return Mathf.Repeat(time, 1f);
        }

        // The world's own look turned to the time: between day, dusk, night and fog, smoothly, the sun turning a whole
        // way round the sky (yaw) once a day.
        private static Sky AtTime(Sky day, float time, out float yawTurn)
        {
            yawTurn = time * 360f;
            var phases = new[] { day, Dusk, Night, Mist };
            var at = time * phases.Length;
            var index = Mathf.FloorToInt(at) % phases.Length;
            var t = Mathf.SmoothStep(0f, 1f, at - Mathf.Floor(at));
            return Sky.Lerp(phases[index], phases[(index + 1) % phases.Length], t);
        }

        private readonly struct Sky
        {
            public Sky(Color zenith, Color horizon, Color ground, Color ambient, float key, float pitch, float fog)
            {
                Zenith = zenith;
                Horizon = horizon;
                Ground = ground;
                Ambient = ambient;
                Key = key;
                Pitch = pitch;
                Fog = fog;
            }

            public Color Zenith { get; }
            public Color Horizon { get; }
            public Color Ground { get; }
            public Color Ambient { get; }

            // Key light against the world's own, the sun's height (degrees) and the fog against the world's own.
            public float Key { get; }
            public float Pitch { get; }
            public float Fog { get; }

            public static Sky Lerp(Sky a, Sky b, float t) => new(Color.Lerp(a.Zenith, b.Zenith, t),
                Color.Lerp(a.Horizon, b.Horizon, t), Color.Lerp(a.Ground, b.Ground, t),
                Color.Lerp(a.Ambient, b.Ambient, t), Mathf.Lerp(a.Key, b.Key, t), Mathf.Lerp(a.Pitch, b.Pitch, t),
                Mathf.Lerp(a.Fog, b.Fog, t));
        }
    }
}
