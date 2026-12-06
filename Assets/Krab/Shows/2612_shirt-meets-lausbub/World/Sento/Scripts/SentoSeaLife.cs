using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Sento
{
    /// <summary>
    /// The sea under the bath, as primitives: a sandy seabed, rocks, coral tubes in clusters and seaweed on it, fish
    /// swimming circles in schools, and bubbles rising to the surface. Everything moves in the shader from the
    /// time alone, so this only places them once. Meters, around the bath at the origin.
    /// </summary>
    public static class SentoSeaLife
    {
        public const float Surface = 0.45f;
        public const float SeabedDepth = -4f;

        // Only under the room: outside it, the ground is the sky's.
        private const float SeabedSize = SentoLayout.Size - 1f;
        private const float Spread = 5.4f;

        private static readonly Color Sand = new(0.86f, 0.8f, 0.68f);
        private static readonly Color Stone = new(0.6f, 0.58f, 0.55f);
        private static readonly Color Weed = new(0.36f, 0.58f, 0.42f);
        private static readonly Color BubbleColor = new(0.85f, 0.93f, 1f);

        private static readonly Color[] Corals =
        {
            new(0.96f, 0.55f, 0.47f), new(0.97f, 0.74f, 0.5f), new(0.86f, 0.5f, 0.62f), new(0.95f, 0.88f, 0.8f)
        };

        private static readonly Color[] Fish =
        {
            new(0.97f, 0.8f, 0.32f), new(0.38f, 0.58f, 0.86f), new(0.96f, 0.52f, 0.28f), new(0.82f, 0.84f, 0.88f)
        };

        public static List<Life> Build(int seed)
        {
            var random = new System.Random(seed);
            var life = new List<Life>
            {
                new(new Vector3(0f, SeabedDepth, 0f), 0f, new Vector3(SeabedSize, 0f, SeabedSize), LifeShape.Seabed,
                    Sand, Vector4.zero)
            };

            for (var i = 0; i < 30; i++)
            {
                var size = Range(random, 0.4f, 1.6f);
                life.Add(new Life(Ground(random, Spread, -size * 0.15f), Range(random, 0f, 6.28f),
                    new Vector3(size, size * Range(random, 0.5f, 0.9f), size * Range(random, 0.8f, 1.2f)),
                    LifeShape.Rock, Stone * Range(random, 0.85f, 1.1f), Vector4.zero));
            }

            // Coral in clusters of tubes, each cluster one color.
            for (var i = 0; i < 26; i++)
            {
                var center = Ground(random, Spread, 0f);
                var color = Corals[random.Next(Corals.Length)];
                var tubes = random.Next(3, 8);
                for (var j = 0; j < tubes; j++)
                {
                    var width = Range(random, 0.1f, 0.22f);
                    var position = center + new Vector3(Range(random, -0.35f, 0.35f), 0f, Range(random, -0.35f, 0.35f));
                    life.Add(new Life(position, 0f, new Vector3(width, Range(random, 0.3f, 0.9f), width),
                        LifeShape.CoralTube, color * Range(random, 0.9f, 1.05f),
                        new Vector4(0.04f, 0f, (float)random.NextDouble(), 0f)));
                }
            }

            for (var i = 0; i < 50; i++)
            {
                life.Add(new Life(Ground(random, Spread, 0f), Range(random, 0f, 6.28f),
                    new Vector3(Range(random, 0.12f, 0.22f), Range(random, 1f, 2.8f), 0f), LifeShape.Seaweed,
                    Weed * Range(random, 0.85f, 1.15f), new Vector4(0.35f, 0f, (float)random.NextDouble(), 0f)));
            }

            AddSchools(life, random);

            // Bubbles rise from the seabed under the bath to its surface.
            for (var i = 0; i < 40; i++)
            {
                var size = Range(random, 0.04f, 0.12f);
                var start = new Vector3(Range(random, -2.2f, 2.2f), SeabedDepth, Range(random, -2.2f, 2.2f));
                life.Add(new Life(start, 0f, Vector3.one * size, LifeShape.Bubble, BubbleColor,
                    new Vector4(Surface - SeabedDepth, Range(random, 0.4f, 0.9f), (float)random.NextDouble(), 0.05f)));
            }

            return life;
        }

        // Schools of small fish going round together, and a few big ones alone.
        private static void AddSchools(List<Life> life, System.Random random)
        {
            for (var school = 0; school < 7; school++)
            {
                var center = new Vector3(Range(random, -2f, 2f), Range(random, -3.2f, -0.8f), Range(random, -2f, 2f));
                var radius = Range(random, 1.2f, 4f);
                var speed = Range(random, 0.25f, 0.5f) * (random.NextDouble() < 0.5 ? -1f : 1f);
                var phase = (float)random.NextDouble();
                var color = Fish[random.Next(Fish.Length)];
                var length = Range(random, 0.18f, 0.3f);
                for (var i = 0; i < 9; i++)
                {
                    var offset = new Vector3(Range(random, -0.3f, 0.3f), Range(random, -0.25f, 0.25f), 0f);
                    life.Add(new Life(center + new Vector3(0f, offset.y, 0f), 0f,
                        new Vector3(length * 0.25f, length * 0.45f, length), LifeShape.Fish, color,
                        new Vector4(radius + offset.x, speed, phase + Range(random, 0f, 0.05f), 0.1f)));
                }
            }

            for (var i = 0; i < 5; i++)
            {
                var length = Range(random, 0.6f, 1.1f);
                life.Add(new Life(new Vector3(Range(random, -1f, 1f), Range(random, -3.3f, -1.5f), Range(random, -1f, 1f)),
                    0f, new Vector3(length * 0.28f, length * 0.4f, length), LifeShape.Fish,
                    Fish[random.Next(Fish.Length)] * 0.9f,
                    new Vector4(Range(random, 2f, 5f), Range(random, 0.08f, 0.18f) * (i % 2 == 0 ? 1f : -1f),
                        (float)random.NextDouble(), 0.3f)));
            }
        }

        // Anywhere under the room, denser toward the middle, under the bath.
        private static Vector3 Ground(System.Random random, float spread, float lift)
        {
            var x = spread * Mathf.Sign(Range(random, -1f, 1f)) * Mathf.Pow((float)random.NextDouble(), 1.3f);
            var z = spread * Mathf.Sign(Range(random, -1f, 1f)) * Mathf.Pow((float)random.NextDouble(), 1.3f);
            return new Vector3(x, SeabedDepth + lift, z);
        }

        private static float Range(System.Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        /// <summary>One thing in the sea for the GPU, laid out like the shader's struct.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct Life
        {
            public const int Stride = 64;
            public const int VerticesPerLife = 36;

            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly Vector3 Size;
            public readonly float Shape;
            public readonly Vector4 Color;
            public readonly Vector4 Motion;

            public Life(Vector3 position, float yaw, Vector3 size, LifeShape shape, Color color, Vector4 motion)
            {
                Position = position;
                Yaw = yaw;
                Size = size;
                Shape = (float)shape;
                Color = new Vector4(color.r, color.g, color.b, shape == LifeShape.Bubble ? 1f : 0f);
                Motion = motion;
            }
        }

        public enum LifeShape
        {
            Seabed = 0,
            Rock = 1,
            CoralTube = 2,
            Seaweed = 3,
            Fish = 4,
            Bubble = 5
        }
    }
}
