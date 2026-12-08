using System;
using Krab.TypeLayout.Core.Geometry;

namespace Krab.TypeLayout.Core.Paths
{
    public sealed class LinePath : ILayoutPath
    {
        private readonly Point2 _direction;
        private readonly double _directionDegrees;

        public LinePath(Point2 start, Point2 end)
        {
            var delta = end - start;
            Length = Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y);
            if (Length <= 0) throw new ArgumentException("Line start and end must differ.", nameof(end));

            _direction = delta * (1 / Length);
            _directionDegrees = AxisAlignedDegrees(delta) ?? Angles.ToDegrees(Math.Atan2(delta.Y, delta.X));
            Start = start;
            End = end;
        }

        public Point2 Start { get; }

        public Point2 End { get; }

        public double Length { get; }

        public bool IsClosed => false;

        /// <summary>
        /// Runs along one side of the rectangle in clockwise reading order (the bottom reads right to left).
        /// </summary>
        public static LinePath AlongEdge(Rect2 rect, RectEdge edge)
        {
            return edge switch
            {
                RectEdge.Top => new LinePath(rect.PointAt(Anchor.TopLeft), rect.PointAt(Anchor.TopRight)),
                RectEdge.Right => new LinePath(rect.PointAt(Anchor.TopRight), rect.PointAt(Anchor.BottomRight)),
                RectEdge.Bottom => new LinePath(rect.PointAt(Anchor.BottomRight), rect.PointAt(Anchor.BottomLeft)),
                RectEdge.Left => new LinePath(rect.PointAt(Anchor.BottomLeft), rect.PointAt(Anchor.TopLeft)),
                _ => throw new ArgumentOutOfRangeException(nameof(edge), edge, null)
            };
        }

        /// <summary>
        /// The part of the infinite line through <paramref name="origin"/> along <paramref name="direction"/> that
        /// crosses the rectangle, extended by <paramref name="overhang"/> past both sides. With an overhang wider
        /// than a glyph, scrolled text enters and leaves outside the rectangle.
        /// </summary>
        /// <returns>False when the line misses the rectangle or only touches it.</returns>
        public static bool TryAcross(Rect2 rect, Point2 origin, Point2 direction, double overhang, out LinePath line)
        {
            Require.NonNegative(overhang, nameof(overhang));
            line = null;
            var length = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y);
            if (length <= 0) throw new ArgumentException("Direction must not be zero.", nameof(direction));

            // Liang–Barsky: the parameter range of origin + direction * t that lies inside the rectangle.
            var unit = direction * (1 / length);
            var start = double.NegativeInfinity;
            var end = double.PositiveInfinity;
            if (!ClipAxis(origin.X, unit.X, rect.Left, rect.Right, ref start, ref end)
                || !ClipAxis(origin.Y, unit.Y, rect.Top, rect.Bottom, ref start, ref end)) return false;

            line = new LinePath(origin + unit * (start - overhang), origin + unit * (end + overhang));
            return true;
        }

        public LayoutSlot Sample(double distance)
        {
            Require.Finite(distance, nameof(distance));
            if (distance == Length) return new LayoutSlot(End, _directionDegrees);

            return new LayoutSlot(Start + _direction * distance, _directionDegrees);
        }

        private static bool ClipAxis(double origin, double direction, double min, double max, ref double start,
            ref double end)
        {
            if (Math.Abs(direction) < 1e-12) return origin >= min && origin <= max;

            var a = (min - origin) / direction;
            var b = (max - origin) / direction;
            start = Math.Max(start, Math.Min(a, b));
            end = Math.Min(end, Math.Max(a, b));
            return start < end;
        }

        private static double? AxisAlignedDegrees(Point2 delta)
        {
            if (delta.Y == 0) return delta.X > 0 ? 0 : 180;
            if (delta.X == 0) return delta.Y > 0 ? 90 : -90;

            return null;
        }
    }
}
