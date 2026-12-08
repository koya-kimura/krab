using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>Lays out the forest: a closed path for the camera, and trees scattered off that path.</summary>
    public static class ArborLayout
    {
        private const int PathKnots = 8;
        private const int PathSamples = 256;
        private const int AttemptsPerTree = 30;
        private const float PathWobble = 0.3f;

        /// <summary>
        /// A wobbly loop around the origin, so the camera keeps passing between trees. <paramref name="maxWobble"/>
        /// caps how far it strays from the radius (meters), so a loop in a ring of forest stays inside the ring.
        /// </summary>
        public static void BuildPath(Spline spline, float radius, Random random, float maxWobble = float.MaxValue)
        {
            spline.Clear();
            var wobble = Mathf.Min(radius * PathWobble, maxWobble);
            // About one knot every 60 m, so a long loop still bends.
            var knots = Mathf.Max(PathKnots, Mathf.RoundToInt(Mathf.PI * 2f * radius / 60f));
            for (var i = 0; i < knots; i++)
            {
                var angle = Mathf.PI * 2f * i / knots;
                var knotRadius = radius + (float)(random.NextDouble() * 2.0 - 1.0) * wobble;
                spline.Add(new float3(Mathf.Cos(angle) * knotRadius, 0f, Mathf.Sin(angle) * knotRadius),
                    TangentMode.AutoSmooth);
            }

            spline.Closed = true;
        }

        /// <summary>
        /// Scatters up to <c>Count</c> trees in a disc (or the ring outside <c>InnerRadius</c>), at least
        /// <c>Spacing</c> apart, <c>Clearance</c> away from the path and, with <c>Band</c> above 0, at most
        /// <c>Band</c> from it. Dense settings may place fewer.
        /// </summary>
        public static void PlaceTrees(Spline path, in Settings settings, Random random, List<Placement> output)
        {
            output.Clear();
            var pathPoints = new PointGrid(Mathf.Max(4f, settings.Clearance));
            foreach (var point in SamplePath(path))
                pathPoints.Add(point);

            var trees = new PointGrid(Mathf.Max(1f, settings.Spacing));
            var spacingSquared = settings.Spacing * settings.Spacing;
            var clearanceSquared = settings.Clearance * settings.Clearance;
            var bandSquared = settings.Band > 0f ? settings.Band * settings.Band : float.PositiveInfinity;
            var innerSquared = settings.InnerRadius * settings.InnerRadius;
            var outerSquared = settings.AreaRadius * settings.AreaRadius;

            for (var attempt = 0; attempt < settings.Count * AttemptsPerTree && output.Count < settings.Count; attempt++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var distance = Mathf.Sqrt(Mathf.Lerp(innerSquared, outerSquared, (float)random.NextDouble()));
                var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (pathPoints.AnyWithin(point, clearanceSquared) ||
                    (settings.Band > 0f && !pathPoints.AnyWithin(point, bandSquared)) ||
                    trees.AnyWithin(point, spacingSquared))
                    continue;

                trees.Add(point);

                output.Add(new Placement(new Vector3(point.x, 0f, point.y), (float)random.NextDouble() * 360f,
                    Mathf.Lerp(settings.MinScale, settings.MaxScale, (float)random.NextDouble()),
                    random.Next(settings.Variants), 0.85f + (float)random.NextDouble() * 0.3f));
            }
        }

        private static List<Vector2> SamplePath(Spline path)
        {
            // About one sample every 2 m, at least PathSamples.
            var samples = Mathf.Max(PathSamples, Mathf.CeilToInt(path.GetLength() / 2f));
            var points = new List<Vector2>(samples);
            if (path.Count < 2) return points;

            for (var i = 0; i < samples; i++)
            {
                var position = path.EvaluatePosition(i / (float)samples);
                points.Add(new Vector2(position.x, position.z));
            }

            return points;
        }

        /// <summary>Points bucketed by a square grid, so "is any point near here" checks only nearby cells.</summary>
        private sealed class PointGrid
        {
            private readonly Dictionary<Vector2Int, List<Vector2>> _cells = new();
            private readonly float _cellSize;

            public PointGrid(float cellSize)
            {
                _cellSize = cellSize;
            }

            public void Add(Vector2 point)
            {
                var cell = Cell(point);
                if (!_cells.TryGetValue(cell, out var points)) _cells[cell] = points = new List<Vector2>();

                points.Add(point);
            }

            public bool AnyWithin(Vector2 point, float distanceSquared)
            {
                var reach = Mathf.CeilToInt(Mathf.Sqrt(distanceSquared) / _cellSize);
                var center = Cell(point);
                for (var x = -reach; x <= reach; x++)
                {
                    for (var y = -reach; y <= reach; y++)
                    {
                        if (!_cells.TryGetValue(new Vector2Int(center.x + x, center.y + y), out var points)) continue;

                        foreach (var other in points)
                        {
                            if ((other - point).sqrMagnitude < distanceSquared) return true;
                        }
                    }
                }

                return false;
            }

            private Vector2Int Cell(Vector2 point) =>
                new(Mathf.FloorToInt(point.x / _cellSize), Mathf.FloorToInt(point.y / _cellSize));
        }

        public readonly struct Settings
        {
            public Settings(int count, int variants, float areaRadius, float spacing, float clearance, float minScale,
                float maxScale, float innerRadius = 0f, float band = 0f)
            {
                InnerRadius = Mathf.Clamp(innerRadius, 0f, areaRadius);
                Band = Mathf.Max(0f, band);
                Count = count;
                Variants = variants;
                AreaRadius = areaRadius;
                Spacing = spacing;
                Clearance = clearance;
                MinScale = minScale;
                MaxScale = maxScale;
            }

            public int Count { get; }

            public int Variants { get; }

            public float AreaRadius { get; }

            public float Spacing { get; }

            public float Clearance { get; }

            public float MinScale { get; }

            public float MaxScale { get; }

            /// <summary>No trees nearer the origin than this (the city inside the forest); 0 for a full disc.</summary>
            public float InnerRadius { get; }

            /// <summary>No trees farther than this from the path; 0 for no limit.</summary>
            public float Band { get; }
        }

        public readonly struct Placement
        {
            public Placement(Vector3 position, float yawDegrees, float scale, int variant, float tint)
            {
                Position = position;
                YawDegrees = yawDegrees;
                Scale = scale;
                Variant = variant;
                Tint = tint;
            }

            public Vector3 Position { get; }

            public float YawDegrees { get; }

            public float Scale { get; }

            public int Variant { get; }

            public float Tint { get; }
        }
    }
}
