using System;
using System.Collections.Generic;
using Krab.TypeLayout.Core.Distribution;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Paths;
using NUnit.Framework;
using static Krab.TypeLayout.Tests.Editor.GeometryTests;

namespace Krab.TypeLayout.Tests.Editor
{
    /// <summary>Scrolling text enters and leaves outside the frame, and turns corners without folding.</summary>
    public sealed class EdgeMotionTests
    {
        private static readonly Rect2 Frame = new(0, 0, 1920, 1080);
        private readonly List<Point2> _points = new();
        private readonly List<FlowItem> _items = new();

        [Test]
        public void AcrossRunsPastBothSidesByTheOverhang()
        {
            Assert.That(LinePath.TryAcross(Frame, new Point2(960, 500), new Point2(1, 0), 100, out var line), Is.True);
            Assert.That(line.Start, Is.EqualTo(new Point2(-100, 500)));
            Assert.That(line.End, Is.EqualTo(new Point2(2020, 500)));

            // A slanted line leaves the frame where it crosses an edge, then runs the overhang further.
            var direction = Point2.FromAngle(-30);
            Assert.That(LinePath.TryAcross(Frame, Frame.Center, direction, 50, out var slanted), Is.True);
            var enter = slanted.Sample(50).Position;
            var leave = slanted.Sample(slanted.Length - 50).Position;
            Assert.That(OnEdge(enter) && OnEdge(leave), Is.True, $"{enter} {leave}");

            Assert.That(LinePath.TryAcross(Frame, new Point2(960, -10), new Point2(1, 0), 100, out _), Is.False);
            Assert.That(LinePath.TryAcross(Frame, new Point2(0, 1080), new Point2(1, 1), 100, out _), Is.False);
        }

        [TestCase(1.0)]
        [TestCase(-1.0)]
        public void ScrollingBandNeverShowsAGlyphBornOrDroppedInsideTheFrame(double sign)
        {
            // Glyphs 80 wide with tracking 15 at size 100: the overhang of two sizes is wider than a glyph.
            const double size = 100;
            const double overhang = size * 2;
            Assert.That(LinePath.TryAcross(Frame, Frame.Center, new Point2(1, 0), overhang, out var line), Is.True);
            var advances = new[] { 80.0, 80.0, 80.0 };
            for (var offset = 0.0; offset < 600; offset += 7.3)
            {
                FlowDistributor.Flow(line, advances, new FlowOptions(15, fill: FlowFill.Glyphs, offset: sign * offset),
                    _items);

                // The glyph before the first and after the last are not drawn (one pitch of 95 away, 40 half wide);
                // both must lie wholly off screen.
                var first = _items[0].Slot.Position.X;
                var last = _items[_items.Count - 1].Slot.Position.X;
                Assert.That(first - 95 + 40, Is.LessThan(Frame.Left), $"offset {offset}");
                Assert.That(last + 95 - 40, Is.GreaterThan(Frame.Right), $"offset {offset}");
                for (var i = 1; i < _items.Count; i++)
                    Assert.That(_items[i].Distance - _items[i - 1].Distance, Is.EqualTo(95).Within(1e-9));
            }
        }

        [Test]
        public void CornerBecomesAnArcTangentToBothSegments()
        {
            RoundedCorners.Round(new[] { new Point2(0, 0), new Point2(100, 0), new Point2(100, 100) }, 20, false,
                _points);
            Assert.That(_points[0], Is.EqualTo(new Point2(0, 0)));
            Assert.That(_points[_points.Count - 1], Is.EqualTo(new Point2(100, 100)));
            AssertPoint(_points[1], 80, 0);
            AssertPoint(_points[_points.Count - 2], 100, 20);
            for (var i = 1; i < _points.Count - 1; i++)
                Assert.That(Distance(_points[i], new Point2(80, 20)), Is.EqualTo(20).Within(1e-9));
        }

        [Test]
        public void RadiusShrinksToHalfTheShorterSegment()
        {
            RoundedCorners.Round(new[] { new Point2(0, 0), new Point2(10, 0), new Point2(10, 100) }, 50, false,
                _points);
            AssertPoint(_points[1], 5, 0);
            AssertPoint(_points[_points.Count - 2], 10, 5);

            // Straight runs and repeated points stay as they are.
            RoundedCorners.Round(new[] { new Point2(0, 0), new Point2(5, 0), new Point2(10, 0) }, 50, false, _points);
            Assert.That(_points, Has.Count.EqualTo(3));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                RoundedCorners.Round(new[] { new Point2(0, 0) }, -1, false, _points));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PathTurnsInSmallStepsWithoutJumping(bool counterClockwise)
        {
            var zigzag = new[] { new Point2(0, 0), new Point2(150, 300), new Point2(300, 0), new Point2(450, 300) };
            if (counterClockwise) Array.Reverse(zigzag);

            RoundedCorners.Round(zigzag, 60, false, _points);
            var path = new PolylinePath(_points);
            var previous = path.Sample(0);
            for (var distance = 1.0; distance <= path.Length; distance += 1)
            {
                var slot = path.Sample(distance);
                Assert.That(Distance(slot.Position, previous.Position), Is.LessThanOrEqualTo(1 + 1e-9));
                var turn = Math.Abs(Angles.Normalize(slot.DirectionDegrees - previous.DirectionDegrees));
                Assert.That(turn, Is.LessThanOrEqualTo(RoundedCorners.DefaultStepDegrees + 1e-9), $"at {distance}");
                previous = slot;
            }
        }

        [Test]
        public void RoundedRectStaysInsideAndRunsClockwise()
        {
            var rect = new Rect2(0, 0, 200, 100);
            RoundedCorners.Rect(rect, 20, _points);
            var path = new PolylinePath(_points, closed: true);
            Assert.That(path.Length, Is.EqualTo(600 - 8 * 20 + 2 * Math.PI * 20).Within(0.5));
            foreach (var point in _points)
            {
                Assert.That(point.X, Is.InRange(-1e-9, 200 + 1e-9));
                Assert.That(point.Y, Is.InRange(-1e-9, 100 + 1e-9));
                Assert.That(Distance(point, new Point2(0, 0)), Is.GreaterThan(8));
            }

            Assert.That(path.Sample(40).DirectionDegrees, Is.EqualTo(0).Within(1e-9));
        }

        [Test]
        public void GlyphsHangingInsideARoundedCornerKeepApart()
        {
            // Size 50 (cap height 35) centred on a line rounded at one and a half sizes, as the Frame Loop uses.
            const double halfCap = 35 / 2.0;
            const double pitch = 30 + 12;
            RoundedCorners.Rect(new Rect2(0, 0, 1000, 500), 75, _points);
            var path = new PolylinePath(_points, closed: true);
            var advances = new double[40];
            Array.Fill(advances, 30);
            for (var offset = 0.0; offset < pitch; offset += 3)
            {
                FlowDistributor.Flow(path, advances, new FlowOptions(12, fill: FlowFill.Glyphs, offset: offset),
                    _items);
                for (var i = 1; i < _items.Count; i++)
                {
                    var a = Inner(_items[i - 1].Slot, halfCap);
                    var b = Inner(_items[i].Slot, halfCap);
                    Assert.That(Distance(a, b), Is.GreaterThan(pitch * 0.6), $"glyph {i} at offset {offset}");
                }
            }
        }

        [Test]
        public void GlyphMiddlesStayEvenlySpacedRoundACorner()
        {
            // Glyphs are spaced along their middle line, so the gap at a corner matches the straight runs
            // (the chord of a 42 arc on radius 75 is within 1.5% of it).
            const double pitch = 30 + 12;
            RoundedCorners.Rect(new Rect2(0, 0, 1000, 500), 75, _points);
            var path = new PolylinePath(_points, closed: true);
            var advances = new double[40];
            Array.Fill(advances, 30);
            for (var offset = 0.0; offset < pitch; offset += 3)
            {
                FlowDistributor.Flow(path, advances, new FlowOptions(12, fill: FlowFill.Glyphs, offset: offset),
                    _items);
                for (var i = 1; i < _items.Count; i++)
                {
                    Assert.That(_items[i].Distance - _items[i - 1].Distance, Is.EqualTo(pitch).Within(1e-9));
                    var chord = Distance(_items[i - 1].Slot.Position, _items[i].Slot.Position);
                    Assert.That(chord, Is.EqualTo(pitch).Within(pitch * 0.015), $"glyph {i} at offset {offset}");
                }
            }
        }

        // The point a glyph's body reaches on the inside of a clockwise path.
        private static Point2 Inner(LayoutSlot slot, double depth)
        {
            return slot.Position + Point2.FromAngle(slot.DirectionDegrees + 90) * depth;
        }

        private static bool OnEdge(Point2 point)
        {
            const double tolerance = 1e-6;
            return Math.Abs(point.X - Frame.Left) < tolerance || Math.Abs(point.X - Frame.Right) < tolerance
                                                             || Math.Abs(point.Y - Frame.Top) < tolerance
                                                             || Math.Abs(point.Y - Frame.Bottom) < tolerance;
        }

        private static double Distance(Point2 a, Point2 b)
        {
            var delta = b - a;
            return Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y);
        }
    }
}
