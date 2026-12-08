using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// One way of placing objects: a pose (position around the middle, turn) for each of them, in an order a camera
    /// can follow. Forward (+Z) is an object's length.
    /// </summary>
    public interface IArrangementSampler
    {
        string Name { get; }

        void Sample(in ArrangementShape shape, List<Pose> poses);
    }

    /// <summary>How many, how far out, how far apart neighbors stand (about one object's length), and the seed.</summary>
    public readonly struct ArrangementShape
    {
        public ArrangementShape(int count, float radius, float spacing, int seed)
        {
            Count = count;
            Radius = radius;
            Spacing = spacing;
            Seed = seed;
        }

        public int Count { get; }
        public float Radius { get; }
        public float Spacing { get; }
        public int Seed { get; }
    }

    public static class ArrangementSamplers
    {
        public static readonly IArrangementSampler[] All =
        {
            new Ring(), new Wave(), new Spiral(), new Line(), new Grid(), new Sphere(), new Tower(), new Scatter()
        };

        // Facing along a curve, upright; straight up or down keeps the last sideways look.
        private static Quaternion Along(Vector3 tangent)
        {
            return tangent.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.LookRotation(tangent, Vector3.up);
        }

        /// <summary>A circle, each object driving round it.</summary>
        private sealed class Ring : IArrangementSampler
        {
            public string Name => "円";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                for (var i = 0; i < shape.Count; i++)
                {
                    var angle = i * Mathf.PI * 2f / shape.Count;
                    var position = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * shape.Radius;
                    poses.Add(new Pose(position, Along(new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)))));
                }
            }
        }

        /// <summary>A circle rising and falling three times round.</summary>
        private sealed class Wave : IArrangementSampler
        {
            private const float Waves = 3f;

            public string Name => "波";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var height = shape.Radius * 0.3f;
                for (var i = 0; i < shape.Count; i++)
                {
                    var angle = i * Mathf.PI * 2f / shape.Count;
                    var position = new Vector3(Mathf.Sin(angle) * shape.Radius, Mathf.Sin(angle * Waves) * height,
                        Mathf.Cos(angle) * shape.Radius);
                    var tangent = new Vector3(Mathf.Cos(angle) * shape.Radius,
                        Mathf.Cos(angle * Waves) * Waves * height, -Mathf.Sin(angle) * shape.Radius);
                    poses.Add(new Pose(position, Along(tangent)));
                }
            }
        }

        /// <summary>A helix, three turns from below the middle to above it.</summary>
        private sealed class Spiral : IArrangementSampler
        {
            private const float Turns = 3f;

            public string Name => "らせん";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var height = shape.Radius * 1.6f;
                for (var i = 0; i < shape.Count; i++)
                {
                    var t = shape.Count > 1 ? i / (shape.Count - 1f) : 0.5f;
                    var angle = t * Turns * Mathf.PI * 2f;
                    var position = new Vector3(Mathf.Sin(angle) * shape.Radius, (t - 0.5f) * height,
                        Mathf.Cos(angle) * shape.Radius);
                    var tangent = new Vector3(Mathf.Cos(angle) * shape.Radius * Turns * Mathf.PI * 2f, height,
                        -Mathf.Sin(angle) * shape.Radius * Turns * Mathf.PI * 2f);
                    poses.Add(new Pose(position, Along(tangent)));
                }
            }
        }

        /// <summary>A straight row, side by side, all facing the same way.</summary>
        private sealed class Line : IArrangementSampler
        {
            public string Name => "一列";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var step = shape.Spacing * 0.8f;
                for (var i = 0; i < shape.Count; i++)
                    poses.Add(new Pose(new Vector3((i - (shape.Count - 1) * 0.5f) * step, 0f, 0f), Quaternion.identity));
            }
        }

        /// <summary>A square grid on the level, row after row.</summary>
        private sealed class Grid : IArrangementSampler
        {
            public string Name => "格子";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var side = Mathf.CeilToInt(Mathf.Sqrt(shape.Count));
                var step = shape.Spacing * 1.5f;
                var half = (side - 1) * 0.5f;
                for (var i = 0; i < shape.Count; i++)
                {
                    var position = new Vector3((i % side - half) * step, 0f, (i / side - half) * step);
                    poses.Add(new Pose(position, Quaternion.identity));
                }
            }
        }

        /// <summary>Over a ball, standing on it with their feet inward, like a little planet.</summary>
        private sealed class Sphere : IArrangementSampler
        {
            private static readonly float GoldenAngle = Mathf.PI * (3f - Mathf.Sqrt(5f));

            public string Name => "球";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                for (var i = 0; i < shape.Count; i++)
                {
                    var y = shape.Count > 1 ? 1f - 2f * (i + 0.5f) / shape.Count : 0f;
                    var ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                    var angle = i * GoldenAngle;
                    var normal = new Vector3(Mathf.Sin(angle) * ring, y, Mathf.Cos(angle) * ring);
                    var east = Vector3.Cross(Vector3.up, normal);
                    if (east.sqrMagnitude < 1e-6f) east = Vector3.right;
                    poses.Add(new Pose(normal * shape.Radius, Quaternion.LookRotation(east.normalized, normal)));
                }
            }
        }

        /// <summary>A stack, one above another, each turned a little further.</summary>
        private sealed class Tower : IArrangementSampler
        {
            private const float TurnDegrees = 137.5f;

            public string Name => "塔";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var step = shape.Spacing * 0.45f;
                for (var i = 0; i < shape.Count; i++)
                {
                    var position = new Vector3(0f, (i - (shape.Count - 1) * 0.5f) * step, 0f);
                    poses.Add(new Pose(position, Quaternion.Euler(0f, i * TurnDegrees, 0f)));
                }
            }
        }

        /// <summary>Anywhere in a ball, turned any way.</summary>
        private sealed class Scatter : IArrangementSampler
        {
            public string Name => "散らばり";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var random = new System.Random(shape.Seed);
                for (var i = 0; i < shape.Count; i++)
                {
                    Vector3 point;
                    do
                    {
                        point = new Vector3(Next(random), Next(random), Next(random));
                    } while (point.sqrMagnitude > 1f);

                    var turn = Quaternion.Euler(Next(random) * 180f, Next(random) * 180f, Next(random) * 180f);
                    poses.Add(new Pose(point * shape.Radius, turn));
                }
            }

            private static float Next(System.Random random) => (float)random.NextDouble() * 2f - 1f;
        }
    }
}
