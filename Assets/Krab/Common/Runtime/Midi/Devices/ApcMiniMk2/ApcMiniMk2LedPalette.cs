using System.Collections.Generic;
using UnityEngine;

namespace Krab.Common.Midi.Devices.ApcMiniMk2
{
    /// <summary>
    /// The pad colors the APC mini mk2 is lit in: a few of its fixed palette (Note On velocities), each at a brightness
    /// chosen by the MIDI channel (channel 6, 0x96, is solid at 100%). Any color is lit as the nearest of these.
    /// </summary>
    public static class ApcMiniMk2LedPalette
    {
        public readonly struct Entry
        {
            public Entry(string name, int velocity, Color color)
            {
                Name = name;
                Velocity = velocity;
                Color = color;
            }

            public string Name { get; }
            /// <summary>The velocity that picks this color from the device's palette.</summary>
            public int Velocity { get; }
            public Color Color { get; }
        }

        /// <summary>Solid, by channel 0 to 6 (0x90 to 0x96).</summary>
        private static readonly float[] Brightness = { 0.10f, 0.25f, 0.50f, 0.65f, 0.75f, 0.90f, 1f };

        public static IReadOnlyList<Entry> Entries { get; } = new[]
        {
            new Entry("白", 3, Hex(0xFFFFFF)),
            new Entry("赤", 5, Hex(0xFF0000)),
            new Entry("オレンジ", 9, Hex(0xFF5400)),
            new Entry("黄", 13, Hex(0xFFFF00)),
            new Entry("黄緑", 17, Hex(0x54FF00)),
            new Entry("緑", 21, Hex(0x00FF00)),
            new Entry("水色", 37, Hex(0x00A9FF)),
            new Entry("青", 45, Hex(0x0000FF)),
            new Entry("紫", 49, Hex(0x5400FF)),
            new Entry("ピンク", 53, Hex(0xFF00FF))
        };

        /// <summary>The channel (brightness) and velocity (palette color) that light a pad nearest to color; off is 0.</summary>
        public static (int Channel, int Velocity) ToNote(Color color)
        {
            var level = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (level < 0.02f) return (Brightness.Length - 1, 0);

            var hue = new Color(color.r / level, color.g / level, color.b / level);
            return (NearestBrightness(level), Entries[Nearest(hue)].Velocity);
        }

        /// <summary>The color a pad shows when asked for color (see ToNote): a palette color at a brightness, or black.</summary>
        public static Color ToLitColor(Color color)
        {
            var level = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (level < 0.02f) return Color.black;

            var entry = Entries[Nearest(new Color(color.r / level, color.g / level, color.b / level))].Color;
            var brightness = Brightness[NearestBrightness(level)];
            return new Color(entry.r * brightness, entry.g * brightness, entry.b * brightness);
        }

        /// <summary>The entry nearest to color (by its hue, not its brightness).</summary>
        public static int Nearest(Color color)
        {
            var best = 0;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < Entries.Count; i++)
            {
                var entry = Entries[i].Color;
                var distance = Sq(entry.r - color.r) + Sq(entry.g - color.g) + Sq(entry.b - color.b);
                if (distance >= bestDistance) continue;

                best = i;
                bestDistance = distance;
            }

            return best;
        }

        // The channel whose brightness is nearest to level.
        private static int NearestBrightness(float level)
        {
            var channel = 0;
            for (var i = 1; i < Brightness.Length; i++)
            {
                if (Mathf.Abs(Brightness[i] - level) < Mathf.Abs(Brightness[channel] - level)) channel = i;
            }

            return channel;
        }

        private static float Sq(float value) => value * value;

        private static Color Hex(int rgb) =>
            new((rgb >> 16 & 0xff) / 255f, (rgb >> 8 & 0xff) / 255f, (rgb & 0xff) / 255f);
    }
}
