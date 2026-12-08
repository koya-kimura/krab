using System;
using System.Collections.Generic;
using Krab.TypeLayout.Core.Geometry;

namespace Krab.TypeLayout.Core.Paths
{
    /// <summary>
    /// Replaces the corners of a polyline with circular arcs, so text running along it turns smoothly instead of
    /// folding at a vertex, where neighbouring glyphs would collide. Feed the points to <see cref="PolylinePath"/>.
    /// Each radius shrinks so its arc takes at most half of either neighbouring segment.
    /// </summary>
    public static class RoundedCorners
    {
        /// <summary>Largest turn between two arc samples; small enough that glyphs rotate without a visible step.</summary>
        public const double DefaultStepDegrees = 5;

        /// <summary>
        /// Writes the points with every corner rounded into <paramref name="results"/>. The ends of an open polyline
        /// stay where they are.
        /// </summary>
        public static void Round(IReadOnlyList<Point2> points, double radius, bool closed, List<Point2> results,
            double stepDegrees = DefaultStepDegrees)
        {
            Require.NotNull(points, nameof(points));
            Require.NotNull(results, nameof(results));
            Require.NonNegative(radius, nameof(radius));
            Require.Positive(stepDegrees, nameof(stepDegrees));
            results.Clear();

            var count = points.Count;
            for (var i = 0; i < count; i++)
            {
                var isOpenEnd = !closed && (i == 0 || i == count - 1);
                if (isOpenEnd || radius == 0 || count < 3)
                {
                    results.Add(points[i]);
                    continue;
                }

                AddCorner(points[(i - 1 + count) % count], points[i], points[(i + 1) % count], radius, stepDegrees,
                    results);
            }
        }

        /// <summary>
        /// The rectangle clockwise from its top-left corner with rounded corners, as a closed polyline. Clockwise
        /// keeps glyph tops pointing outward, as on <see cref="RectPerimeterPath"/>.
        /// </summary>
        public static void Rect(Rect2 rect, double radius, List<Point2> results, double stepDegrees = DefaultStepDegrees)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
                throw new ArgumentException("Rectangle must have a positive area.", nameof(rect));

            Point2[] corners =
            {
                rect.PointAt(Anchor.TopLeft), rect.PointAt(Anchor.TopRight), rect.PointAt(Anchor.BottomRight),
                rect.PointAt(Anchor.BottomLeft)
            };
            Round(corners, radius, true, results, stepDegrees);
        }

        private static void AddCorner(Point2 previous, Point2 corner, Point2 next, double radius, double stepDegrees,
            List<Point2> results)
        {
            var inLength = Length(corner - previous);
            var outLength = Length(next - corner);
            if (inLength == 0 || outLength == 0)
            {
                results.Add(corner);
                return;
            }

            var inDirection = (corner - previous) * (1 / inLength);
            var outDirection = (next - corner) * (1 / outLength);
            var cross = inDirection.X * outDirection.Y - inDirection.Y * outDirection.X;
            var dot = inDirection.X * outDirection.X + inDirection.Y * outDirection.Y;
            var turn = Math.Atan2(Math.Abs(cross), dot);
            if (turn < 1e-9)
            {
                results.Add(corner);
                return;
            }

            // The arc touches both segments at the same distance from the corner; keep that within half of each,
            // so the neighbouring corner has room for its own arc.
            var tanHalf = Math.Tan(turn / 2);
            var tangent = Math.Min(radius * tanHalf, Math.Min(inLength, outLength) / 2);
            var fitted = tangent / tanHalf;

            // Positive cross is a clockwise turn on screen (Y down), which Point2.Rotate also takes as positive.
            var sign = cross > 0 ? 1 : -1;
            var start = corner - inDirection * tangent;
            var center = start + inDirection.Rotate(90 * sign) * fitted;
            var arm = start - center;
            var sweep = sign * Angles.ToDegrees(turn);
            var steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / stepDegrees));
            for (var step = 0; step <= steps; step++)
                results.Add(center + arm.Rotate(sweep * step / steps));
        }

        private static double Length(Point2 vector) => Math.Sqrt(vector.X * vector.X + vector.Y * vector.Y);
    }
}
