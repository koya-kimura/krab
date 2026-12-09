using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// One way of placing objects: a pose (position around the middle, turn) for each of them, in an order a camera
    /// can follow. Forward (+Z) is an object's length. Each moves its objects its own way as the shape's flow goes
    /// on (along the path, round, drifting); one flow is once through the layout.
    /// </summary>
    public interface IArrangementSampler
    {
        string Name { get; }

        void Sample(in ArrangementShape shape, List<Pose> poses);
    }

    /// <summary>
    /// How many, how far out, how far apart neighbors stand (about one object's length), the seed, and how far the
    /// flow has gone (in times through the layout; any value, it wraps).
    /// </summary>
    public readonly struct ArrangementShape
    {
        public ArrangementShape(int count, float radius, float spacing, int seed, float flow)
        {
            Count = count;
            Radius = radius;
            Spacing = spacing;
            Seed = seed;
            Flow = flow;
        }

        public int Count { get; }
        public float Radius { get; }
        public float Spacing { get; }
        public int Seed { get; }
        public float Flow { get; }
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

        // Where the i-th of count is along a loop, moved on by the flow: 0 to 1.
        private static float Slot(int i, int count, float flow) => Mathf.Repeat(i / (float)count + flow, 1f);

        // A hash of the seed and an index, 0 to 1.
        private static float Hash(int seed, int i, int salt)
        {
            var x = (uint)(seed * 73856093) ^ (uint)(i * 19349663) ^ (uint)(salt * 83492791);
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return (x & 0xFFFFFF) / 16777216f;
        }

        /// <summary>A circle, each object driving round it; the flow takes them all round.</summary>
        private sealed class Ring : IArrangementSampler
        {
            public string Name => "円";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                for (var i = 0; i < shape.Count; i++)
                {
                    var angle = Slot(i, shape.Count, shape.Flow) * Mathf.PI * 2f;
                    var position = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * shape.Radius;
                    poses.Add(new Pose(position, Along(new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)))));
                }
            }
        }

        /// <summary>A circle rising and falling three times round; the flow takes them along it, over the waves.</summary>
        private sealed class Wave : IArrangementSampler
        {
            private const float Waves = 3f;

            public string Name => "波";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var height = shape.Radius * 0.3f;
                for (var i = 0; i < shape.Count; i++)
                {
                    var angle = Slot(i, shape.Count, shape.Flow) * Mathf.PI * 2f;
                    var position = new Vector3(Mathf.Sin(angle) * shape.Radius, Mathf.Sin(angle * Waves) * height,
                        Mathf.Cos(angle) * shape.Radius);
                    var tangent = new Vector3(Mathf.Cos(angle) * shape.Radius,
                        Mathf.Cos(angle * Waves) * Waves * height, -Mathf.Sin(angle) * shape.Radius);
                    poses.Add(new Pose(position, Along(tangent)));
                }
            }
        }

        /// <summary>
        /// A helix, three turns from below the middle to above it; the flow climbs it, and the top one comes in at
        /// the bottom again.
        /// </summary>
        private sealed class Spiral : IArrangementSampler
        {
            private const float Turns = 3f;

            public string Name => "らせん";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var height = shape.Radius * 1.6f;
                for (var i = 0; i < shape.Count; i++)
                {
                    var t = Slot(i, shape.Count, shape.Flow);
                    var angle = t * Turns * Mathf.PI * 2f;
                    var position = new Vector3(Mathf.Sin(angle) * shape.Radius, (t - 0.5f) * height,
                        Mathf.Cos(angle) * shape.Radius);
                    var tangent = new Vector3(Mathf.Cos(angle) * shape.Radius * Turns * Mathf.PI * 2f, height,
                        -Mathf.Sin(angle) * shape.Radius * Turns * Mathf.PI * 2f);
                    poses.Add(new Pose(position, Along(tangent)));
                }
            }
        }

        /// <summary>
        /// A straight row, side by side, all facing the same way; the flow carries it sideways like a belt, the last
        /// one coming in at the other end. A row longer than the frame runs in and out of it.
        /// </summary>
        private sealed class Line : IArrangementSampler
        {
            public string Name => "一列";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var length = shape.Spacing * 0.8f * shape.Count;
                for (var i = 0; i < shape.Count; i++)
                {
                    var x = (Slot(i, shape.Count, shape.Flow) - 0.5f) * length;
                    poses.Add(new Pose(new Vector3(x, 0f, 0f), Quaternion.identity));
                }
            }
        }

        /// <summary>A square grid on the level, row after row; the flow slides the rows, every other one back.</summary>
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
                    var row = i / side;
                    var flow = row % 2 == 0 ? shape.Flow : -shape.Flow;
                    var x = (Slot(i % side, side, flow) - 0.5f) * side * step;
                    poses.Add(new Pose(new Vector3(x, 0f, (row - half) * step), Quaternion.identity));
                }
            }
        }

        /// <summary>
        /// Over a ball, standing on it with their feet inward, like a little planet; the flow takes each round the
        /// ball about an axis of its own.
        /// </summary>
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
                    var stand = Quaternion.LookRotation(east.normalized, normal);

                    // Round an axis across its own place, so it goes over the ball, faster or slower than others.
                    var axis = Vector3.Cross(normal, stand * Vector3.forward);
                    var axisTurn = Hash(shape.Seed, i, 1) * 360f;
                    axis = Quaternion.AngleAxis(axisTurn, normal) * (axis.sqrMagnitude < 1e-6f ? Vector3.right : axis);
                    var speed = 0.6f + Hash(shape.Seed, i, 2) * 0.8f;
                    var orbit = Quaternion.AngleAxis(shape.Flow * speed * 360f, axis.normalized);
                    poses.Add(new Pose(orbit * normal * shape.Radius, orbit * stand));
                }
            }
        }

        /// <summary>A stack, one above another, each turned a little further; the flow turns the levels, every other one back.</summary>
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
                    var turn = i * TurnDegrees + (i % 2 == 0 ? 1f : -1f) * shape.Flow * 360f;
                    poses.Add(new Pose(position, Quaternion.Euler(0f, turn, 0f)));
                }
            }
        }

        /// <summary>Anywhere in a ball, turned any way; the flow lets each drift and turn smoothly, staying in the ball.</summary>
        private sealed class Scatter : IArrangementSampler
        {
            // How far a drift reaches (of the radius) and how quickly it wanders (per flow).
            private const float Drift = 0.6f;
            private const float Wander = 3f;

            public string Name => "散らばり";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var random = new System.Random(shape.Seed);
                var time = shape.Flow * Wander;
                for (var i = 0; i < shape.Count; i++)
                {
                    Vector3 point;
                    do
                    {
                        point = new Vector3(Next(random), Next(random), Next(random));
                    } while (point.sqrMagnitude > 1f);

                    var turn = Quaternion.Euler(Next(random) * 180f, Next(random) * 180f, Next(random) * 180f);
                    var drift = new Vector3(Noise(shape.Seed, i, 0, time), Noise(shape.Seed, i, 1, time),
                        Noise(shape.Seed, i, 2, time));
                    point += drift * Drift;
                    if (point.sqrMagnitude > 1f) point = point.normalized * Mathf.Max(0f, 2f - point.magnitude);
                    var wobble = Quaternion.Euler(Noise(shape.Seed, i, 3, time) * 90f,
                        Noise(shape.Seed, i, 4, time) * 90f, Noise(shape.Seed, i, 5, time) * 90f);
                    poses.Add(new Pose(point * shape.Radius, wobble * turn));
                }
            }

            private static float Next(System.Random random) => (float)random.NextDouble() * 2f - 1f;

            // Smooth, -1 to 1, its own for each object and axis.
            private static float Noise(int seed, int i, int axis, float time) =>
                Mathf.PerlinNoise(Hash(seed, i, axis + 10) * 100f + time, Hash(seed, i, axis + 20) * 100f) * 2f - 1f;
        }
    }
}
