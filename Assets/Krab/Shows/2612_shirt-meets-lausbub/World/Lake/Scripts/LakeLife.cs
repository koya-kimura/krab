using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Lake
{
    /// <summary>
    /// The lake in the middle of the city, as primitives: a round bowl of a lakebed (wedges, deepest in the middle and
    /// up to the ground at the shore), a rim of stones on the shore, rocks and water weed on the bed, carp-like fish
    /// swimming circles in schools, and bubbles rising to the surface. Everything moves in the shader from the time
    /// alone, so this only places them once. Meters, around the origin.
    /// </summary>
    public static class LakeLife
    {
        /// <summary>The lake's radius at the shore.</summary>
        public const float Radius = 40f;

        /// <summary>How deep the bed is in the middle.</summary>
        public const float Depth = 12f;

        /// <summary>The water's height, just over the ground.</summary>
        public const float Surface = 0.05f;

        private const int Wedges = 64;

        private static readonly Color Mud = new(0.56f, 0.5f, 0.4f);
        private static readonly Color Stone = new(0.62f, 0.6f, 0.57f);
        private static readonly Color Weed = new(0.32f, 0.5f, 0.32f);
        private static readonly Color BubbleColor = new(0.85f, 0.93f, 1f);

        private static readonly Color[] Fish =
        {
            new(0.97f, 0.52f, 0.2f), new(0.95f, 0.93f, 0.88f), new(0.92f, 0.76f, 0.3f), new(0.46f, 0.52f, 0.44f),
            new(0.85f, 0.3f, 0.22f)
        };

        /// <summary>The fish's colors.</summary>
        public static IReadOnlyList<Color> FishColors => Fish;

        /// <summary>The bed's height at this distance from the middle (0 at the shore and beyond).</summary>
        public static float Bed(float distance)
        {
            var t = Mathf.Clamp01(distance / Radius);
            return -Depth * (1f - t * t);
        }

        public static List<Life> Build(int seed)
        {
            var random = new System.Random(seed);
            var life = new List<Life>();

            // The bowl, as wedges around the middle: size x = the wedge's angle, y = depth, z = radius.
            var wedge = Mathf.PI * 2f / Wedges;
            for (var i = 0; i < Wedges; i++)
            {
                life.Add(new Life(Vector3.zero, (i + 0.5f) * wedge, new Vector3(wedge, Depth, Radius), LifeShape.Bed,
                    Mud * Range(random, 0.95f, 1.05f), Vector4.zero));
            }

            // Stones along the shore, two rows, half sunk in the ground.
            for (var i = 0; i < 150; i++)
            {
                var angle = Range(random, 0f, Mathf.PI * 2f);
                var distance = Radius + Range(random, -0.6f, 1.4f);
                var size = Range(random, 1.1f, 2.3f);
                var position = new Vector3(Mathf.Sin(angle) * distance, -size * 0.18f, Mathf.Cos(angle) * distance);
                life.Add(new Life(position, Range(random, 0f, 6.28f),
                    new Vector3(size, size * Range(random, 0.45f, 0.75f), size * Range(random, 0.8f, 1.2f)),
                    LifeShape.Rock, Stone * Range(random, 0.8f, 1.1f), Vector4.zero));
            }

            for (var i = 0; i < 80; i++)
            {
                var size = Range(random, 0.5f, 2f);
                life.Add(new Life(OnBed(random, Radius * 0.9f, -size * 0.15f), Range(random, 0f, 6.28f),
                    new Vector3(size, size * Range(random, 0.5f, 0.9f), size * Range(random, 0.8f, 1.2f)),
                    LifeShape.Rock, Stone * Range(random, 0.75f, 1f), Vector4.zero));
            }

            // Water weed in clumps.
            for (var clump = 0; clump < 70; clump++)
            {
                var center = OnBed(random, Radius * 0.88f, 0f);
                for (var i = 0; i < 7; i++)
                {
                    var x = center.x + Range(random, -1.2f, 1.2f);
                    var z = center.z + Range(random, -1.2f, 1.2f);
                    var bed = Bed(new Vector2(x, z).magnitude);
                    life.Add(new Life(new Vector3(x, bed, z), Range(random, 0f, 6.28f),
                        new Vector3(Range(random, 0.14f, 0.26f), Range(random, 1f, Mathf.Max(1.2f, -bed * 0.8f)), 0f),
                        LifeShape.Seaweed, Weed * Range(random, 0.8f, 1.2f),
                        new Vector4(0.35f, 0f, (float)random.NextDouble(), 0f)));
                }
            }

            AddSchools(life, random);

            // Bubbles rise from the bed to the surface.
            for (var i = 0; i < 80; i++)
            {
                var size = Range(random, 0.04f, 0.12f);
                var start = OnBed(random, Radius * 0.6f, 0f);
                life.Add(new Life(start, 0f, Vector3.one * size, LifeShape.Bubble, BubbleColor,
                    new Vector4(Surface - start.y, Range(random, 0.4f, 0.9f), (float)random.NextDouble(), 0.05f)));
            }

            return life;
        }

        // Schools of fish going round together, and a few big ones alone, all kept inside the lake and above its bed.
        private static void AddSchools(List<Life> life, System.Random random)
        {
            for (var school = 0; school < 28; school++)
            {
                var radius = Range(random, 1.5f, 7f);
                var center = OnBed(random, Radius * 0.8f - radius, 0f);
                var top = -0.6f;
                var bottom = Bed(new Vector2(center.x, center.z).magnitude + radius) + 0.6f;
                center.y = Range(random, Mathf.Min(bottom, top), top);
                var speed = Range(random, 0.15f, 0.4f) * (random.NextDouble() < 0.5 ? -1f : 1f);
                var phase = (float)random.NextDouble();
                var color = Fish[random.Next(Fish.Length)];
                var length = Range(random, 0.25f, 0.5f);
                for (var i = 0; i < 9; i++)
                {
                    var offset = new Vector3(Range(random, -0.4f, 0.4f), Range(random, -0.25f, 0.25f), 0f);
                    life.Add(new Life(center + new Vector3(0f, offset.y, 0f), 0f,
                        new Vector3(length * 0.25f, length * 0.45f, length), LifeShape.Fish, color,
                        new Vector4(radius + offset.x, speed, phase + Range(random, 0f, 0.05f), 0.1f)));
                }
            }

            for (var i = 0; i < 12; i++)
            {
                var length = Range(random, 0.8f, 1.4f);
                var radius = Range(random, 3f, 10f);
                var center = OnBed(random, Radius * 0.7f - radius, 0f);
                center.y = Range(random, -2.5f, -1f);
                life.Add(new Life(center, 0f, new Vector3(length * 0.28f, length * 0.4f, length), LifeShape.Fish,
                    Fish[random.Next(Fish.Length)] * 0.95f,
                    new Vector4(radius, Range(random, 0.06f, 0.14f) * (i % 2 == 0 ? 1f : -1f),
                        (float)random.NextDouble(), 0.3f)));
            }
        }

        // Anywhere on the bed within the distance from the middle, evenly over the area.
        private static Vector3 OnBed(System.Random random, float within, float lift)
        {
            var distance = Mathf.Max(0f, within) * Mathf.Sqrt((float)random.NextDouble());
            var angle = Range(random, 0f, Mathf.PI * 2f);
            var x = Mathf.Sin(angle) * distance;
            var z = Mathf.Cos(angle) * distance;
            return new Vector3(x, Bed(distance) + lift, z);
        }

        private static float Range(System.Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        /// <summary>One thing in the lake for the GPU, laid out like the shader's struct.</summary>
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
            Bed = 0,
            Rock = 1,
            CoralTube = 2,
            Seaweed = 3,
            Fish = 4,
            Bubble = 5
        }
    }
}
