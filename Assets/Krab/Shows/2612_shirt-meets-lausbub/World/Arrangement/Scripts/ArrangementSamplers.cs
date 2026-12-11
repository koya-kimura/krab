using System.Collections.Generic;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// One way of placing objects: a pose (position around the middle, turn) for each of them, in an order a camera
    /// can follow. Forward (+Z) is an object's length. Each moves its objects its own way as the shape's flow goes
    /// on (along the path, round); one flow is once through the layout.
    /// </summary>
    public interface IArrangementSampler
    {
        string Name { get; }

        void Sample(in ArrangementShape shape, List<Pose> poses);
    }

    /// <summary>
    /// How many, how far out, how far apart neighbors stand (about one object's length), how far the flow has gone
    /// (in times through the layout; any value, it wraps), the spacing at size 1 (the flow's pace is set by it, so
    /// the size never changes how fast things move) and how wide the frame is at the middle (rows at least that
    /// long run out of it, however few are on them).
    /// </summary>
    public readonly struct ArrangementShape
    {
        public ArrangementShape(int count, float radius, float spacing, float flow, float paceSpacing, float span)
        {
            Span = span;
            Count = count;
            Radius = radius;
            Spacing = spacing;
            Flow = flow;
            PaceSpacing = paceSpacing;
        }

        public int Count { get; }
        public float Radius { get; }
        public float Spacing { get; }
        public float Flow { get; }
        public float PaceSpacing { get; }
        public float Span { get; }

        // A row's length: its objects side by side, or past both edges of the frame when they are few.
        public float RowLength(float packed) => Mathf.Max(packed, Span + Spacing * 2f);
    }

    public static class ArrangementSamplers
    {
        // The layouts, in the order of the settings' choices.
        public static readonly IArrangementSampler[] All = { new Single(), new Line(), new Ring(), new Grid() };

        // Facing along a curve, upright; straight up or down keeps the last sideways look.
        private static Quaternion Along(Vector3 tangent)
        {
            return tangent.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.LookRotation(tangent, Vector3.up);
        }

        // Where the i-th of count is along a loop, moved on by the flow: 0 to 1.
        private static float Slot(int i, int count, float flow) => Mathf.Repeat(i / (float)count + flow, 1f);

        // The count whose layouts set the speed of the flow; others move their objects as fast, not the layout.
        private const int ReferenceCount = 24;

        /// <summary>Only one, in the middle, turning slowly with the flow.</summary>
        private sealed class Single : IArrangementSampler
        {
            public string Name => "一点";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                poses.Add(new Pose(Vector3.zero, Quaternion.Euler(0f, shape.Flow * 360f, 0f)));
            }
        }

        /// <summary>
        /// A straight row, side by side, all facing the same way; the flow carries it sideways like a belt, the last
        /// one coming in at the other end. The row is at least as long as the frame is wide, so
        /// it runs in and out of it.
        /// </summary>
        private sealed class Line : IArrangementSampler
        {
            public string Name => "一列";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var length = shape.RowLength(shape.Spacing * 0.8f * shape.Count);
                // The belt goes as fast (in meters) however many are on it, however long it is and however big they are.
                var flow = shape.Flow * ReferenceCount * shape.PaceSpacing * 0.8f / length;
                for (var i = 0; i < shape.Count; i++)
                {
                    var x = (Slot(i, shape.Count, flow) - 0.5f) * length;
                    poses.Add(new Pose(new Vector3(x, 0f, 0f), Quaternion.identity));
                }
            }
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

        /// <summary>A square grid on the level, row after row; the flow slides the rows, every other one back.</summary>
        private sealed class Grid : IArrangementSampler
        {
            public string Name => "格子";

            public void Sample(in ArrangementShape shape, List<Pose> poses)
            {
                var side = Mathf.CeilToInt(Mathf.Sqrt(shape.Count));
                var step = shape.Spacing * 1.5f;
                var half = (side - 1) * 0.5f;
                var length = shape.RowLength(side * step);
                // The rows slide as fast (in meters) however long they are and however big the things are.
                var speed = shape.Flow * Mathf.Sqrt(ReferenceCount) * shape.PaceSpacing * 1.5f / length;
                for (var i = 0; i < shape.Count; i++)
                {
                    var row = i / side;
                    var flow = row % 2 == 0 ? speed : -speed;
                    var x = (Slot(i % side, side, flow) - 0.5f) * length;
                    poses.Add(new Pose(new Vector3(x, 0f, (row - half) * step), Quaternion.identity));
                }
            }
        }
    }
}
