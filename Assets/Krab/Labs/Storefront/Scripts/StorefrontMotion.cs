using Unite.Canvas;
using UnityEngine;

namespace Krab.Labs.Storefront
{
    /// <summary>Small p5.Unite motions drawn inside a card's image box, driven by the beat.</summary>
    public static class StorefrontMotion
    {
        public const int Count = 4;

        /// <param name="amount">0..1; scales the motion in and out.</param>
        public static void Draw(UCanvas canvas, int kind, Rect box, double beat, float amount, Color color, int seed)
        {
            if (amount <= 0f) return;

            canvas.Push();
            canvas.Translate(box.center.x, box.center.y);
            var size = Mathf.Min(box.width, box.height) * 0.5f * amount;
            var phase = (float)(beat % 1.0);
            var kick = 1f - EaseOut(phase);
            switch (kind)
            {
                case 0:
                    Orbit(canvas, size, beat, kick, color, seed);
                    break;
                case 1:
                    Equalizer(canvas, size, beat, color, seed);
                    break;
                case 2:
                    PulseGrid(canvas, size, beat, color);
                    break;
                default:
                    Rings(canvas, size, beat, color);
                    break;
            }

            canvas.Pop();
        }

        private static void Orbit(UCanvas canvas, float size, double beat, float kick, Color color, int seed)
        {
            canvas.NoStroke();
            canvas.Fill(color);
            canvas.Circle(0f, 0f, size * (0.35f + 0.2f * kick));
            const int dots = 6;
            var turn = (float)(beat * 0.25 + (seed & 7) * 0.1);
            for (var i = 0; i < dots; i++)
            {
                var angle = (turn + i / (float)dots) * Mathf.PI * 2f;
                var radius = size * 0.75f;
                canvas.Circle(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, size * 0.14f);
            }
        }

        private static void Equalizer(UCanvas canvas, float size, double beat, Color color, int seed)
        {
            canvas.NoStroke();
            canvas.Fill(color);
            const int bars = 7;
            var width = size * 2f / bars;
            var step = Mathf.FloorToInt((float)(beat * 2.0));
            for (var i = 0; i < bars; i++)
            {
                var noise = Mathf.PerlinNoise(i * 0.7f + seed % 97, step * 0.37f);
                var height = size * 1.6f * Mathf.Lerp(0.1f, 1f, noise);
                canvas.Rect(-size + i * width + width * 0.15f, size * 0.8f - height, width * 0.7f, height);
            }
        }

        private static void PulseGrid(UCanvas canvas, float size, double beat, Color color)
        {
            canvas.NoStroke();
            canvas.Fill(color);
            const int cells = 4;
            var cell = size * 2f / cells;
            for (var y = 0; y < cells; y++)
            {
                for (var x = 0; x < cells; x++)
                {
                    // A wave runs diagonally across the grid once per beat.
                    var wave = Mathf.Repeat((float)beat - (x + y) * 0.125f, 1f);
                    var scale = Mathf.Lerp(0.15f, 0.9f, 1f - EaseOut(wave));
                    var s = cell * scale;
                    canvas.Rect(-size + (x + 0.5f) * cell - s * 0.5f, -size + (y + 0.5f) * cell - s * 0.5f, s, s);
                }
            }
        }

        private static void Rings(UCanvas canvas, float size, double beat, Color color)
        {
            canvas.NoFill();
            canvas.Stroke(color);
            canvas.StrokeWeight(Mathf.Max(size * 0.05f, 1.5f));
            const int rings = 4;
            for (var i = 0; i < rings; i++)
            {
                var t = Mathf.Repeat((float)beat * 0.5f + i / (float)rings, 1f);
                canvas.Circle(0f, 0f, size * 2f * t);
            }
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
    }
}
