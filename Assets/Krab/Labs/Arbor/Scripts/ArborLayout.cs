using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using Random = System.Random;

namespace Krab.Labs.Arbor
{
    /// <summary>Lays out the forest: a closed path for the camera, and trees scattered off that path.</summary>
    public static class ArborLayout
    {
        private const int PathKnots = 8;
        private const int PathSamples = 256;
        private const int AttemptsPerTree = 30;
        private const float PathWobble = 0.3f;

        /// <summary>A wobbly loop around the origin, so the camera keeps passing between trees.</summary>
        public static void BuildPath(Spline spline, float radius, Random random)
        {
            spline.Clear();
            for (var i = 0; i < PathKnots; i++)
            {
                var angle = Mathf.PI * 2f * i / PathKnots;
                var knotRadius = radius * (1f + (float)(random.NextDouble() * 2.0 - 1.0) * PathWobble);
                spline.Add(new float3(Mathf.Cos(angle) * knotRadius, 0f, Mathf.Sin(angle) * knotRadius),
                    TangentMode.AutoSmooth);
            }

            spline.Closed = true;
        }

        /// <summary>
        /// Scatters up to <c>Count</c> trees in a disc, at least <c>Spacing</c> apart and <c>Clearance</c> away from
        /// the path. Dense settings may place fewer.
        /// </summary>
        public static void PlaceTrees(Spline path, in Settings settings, Random random, List<Placement> output)
        {
            output.Clear();
            var pathPoints = SamplePath(path);
            var spacingSquared = settings.Spacing * settings.Spacing;
            var clearanceSquared = settings.Clearance * settings.Clearance;

            for (var attempt = 0; attempt < settings.Count * AttemptsPerTree && output.Count < settings.Count; attempt++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var distance = Mathf.Sqrt((float)random.NextDouble()) * settings.AreaRadius;
                var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (NearAny(point, pathPoints, clearanceSquared) || NearAnyTree(point, output, spacingSquared))
                    continue;

                output.Add(new Placement(new Vector3(point.x, 0f, point.y), (float)random.NextDouble() * 360f,
                    Mathf.Lerp(settings.MinScale, settings.MaxScale, (float)random.NextDouble()),
                    random.Next(settings.Variants), 0.85f + (float)random.NextDouble() * 0.3f));
            }
        }

        private static List<Vector2> SamplePath(Spline path)
        {
            var points = new List<Vector2>(PathSamples);
            if (path.Count < 2) return points;

            for (var i = 0; i < PathSamples; i++)
            {
                var position = path.EvaluatePosition(i / (float)PathSamples);
                points.Add(new Vector2(position.x, position.z));
            }

            return points;
        }

        private static bool NearAny(Vector2 point, List<Vector2> points, float distanceSquared)
        {
            foreach (var other in points)
            {
                if ((other - point).sqrMagnitude < distanceSquared) return true;
            }

            return false;
        }

        private static bool NearAnyTree(Vector2 point, List<Placement> trees, float distanceSquared)
        {
            foreach (var tree in trees)
            {
                if ((new Vector2(tree.Position.x, tree.Position.z) - point).sqrMagnitude < distanceSquared)
                    return true;
            }

            return false;
        }

        public readonly struct Settings
        {
            public Settings(int count, int variants, float areaRadius, float spacing, float clearance, float minScale,
                float maxScale)
            {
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
