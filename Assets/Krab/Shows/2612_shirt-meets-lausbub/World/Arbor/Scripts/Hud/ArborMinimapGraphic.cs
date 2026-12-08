using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Hud
{
    /// <summary>
    /// A thin-lined map of the forest seen from above, north (+Z) up: the path, trees as faint dots, animals as bright
    /// dots, and the camera as a marker with its view cone. Everything is drawn in the graphic's color (white by
    /// default) at different strengths, inside a ring.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArborMinimapGraphic : MaskableGraphic
    {
        private const int RingSegments = 72;
        private const float LineWidth = 1.5f;

        public List<Vector2> Path { get; } = new();

        /// <summary>x, y = position on the ground, z = trunk radius.</summary>
        public List<Vector3> Trees { get; } = new();

        /// <summary>x, y = position on the ground, z = size.</summary>
        public List<Vector3> Animals { get; } = new();

        public Vector2 CameraPosition { get; set; }

        /// <summary>Radians, clockwise from north (+Z).</summary>
        public float CameraHeading { get; set; }

        /// <summary>Horizontal field of view, radians.</summary>
        public float CameraFieldOfView { get; set; } = 1f;

        /// <summary>The world point at the map's center.</summary>
        public Vector2 Center { get; set; }

        /// <summary>World distance from the center to the ring.</summary>
        public float Range { get; set; } = 100f;

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            var rect = GetPixelAdjustedRect();
            var radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            var middle = rect.center;
            var scale = radius / Mathf.Max(Range, 1f);

            Ring(vertexHelper, middle, radius, 0.55f);
            Ring(vertexHelper, middle, radius * 0.5f, 0.15f);
            Cross(vertexHelper, middle, radius);

            for (var i = 0; i < Path.Count; i++)
            {
                var a = ToMap(Path[i], middle, scale);
                var b = ToMap(Path[(i + 1) % Path.Count], middle, scale);
                if (Inside(a, middle, radius) && Inside(b, middle, radius)) Line(vertexHelper, a, b, LineWidth, 0.7f);
            }

            foreach (var tree in Trees)
            {
                var point = ToMap(new Vector2(tree.x, tree.y), middle, scale);
                if (Inside(point, middle, radius)) Dot(vertexHelper, point, Mathf.Max(1.2f, tree.z * scale), 0.3f);
            }

            foreach (var animal in Animals)
            {
                var point = ToMap(new Vector2(animal.x, animal.y), middle, scale);
                if (Inside(point, middle, radius)) Dot(vertexHelper, point, 1.6f + animal.z, 0.95f);
            }

            CameraMarker(vertexHelper, ToMap(CameraPosition, middle, scale), radius);
        }

        private Vector2 ToMap(Vector2 world, Vector2 middle, float scale) => middle + (world - Center) * scale;

        private static bool Inside(Vector2 point, Vector2 middle, float radius) =>
            (point - middle).sqrMagnitude <= radius * radius;

        private void CameraMarker(VertexHelper vertexHelper, Vector2 position, float radius)
        {
            var forward = new Vector2(Mathf.Sin(CameraHeading), Mathf.Cos(CameraHeading));
            var right = new Vector2(forward.y, -forward.x);

            // A faint wedge for what the camera sees, then a small solid arrow.
            var reach = radius * 0.3f;
            var half = CameraFieldOfView * 0.5f;
            var left = Rotate(forward, -half) * reach;
            var rightEdge = Rotate(forward, half) * reach;
            Triangle(vertexHelper, position, position + left, position + rightEdge, 0.14f);
            Line(vertexHelper, position, position + left, 1f, 0.45f);
            Line(vertexHelper, position, position + rightEdge, 1f, 0.45f);

            const float size = 6f;
            Triangle(vertexHelper, position + forward * size * 1.4f, position - forward * size * 0.7f + right * size * 0.8f,
                position - forward * size * 0.7f - right * size * 0.8f, 1f);
        }

        private static Vector2 Rotate(Vector2 direction, float angle)
        {
            var sin = Mathf.Sin(angle);
            var cos = Mathf.Cos(angle);
            return new Vector2(direction.x * cos + direction.y * sin, -direction.x * sin + direction.y * cos);
        }

        private void Ring(VertexHelper vertexHelper, Vector2 middle, float radius, float strength)
        {
            for (var i = 0; i < RingSegments; i++)
            {
                var a = i * Mathf.PI * 2f / RingSegments;
                var b = (i + 1) * Mathf.PI * 2f / RingSegments;
                Line(vertexHelper, middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    middle + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, 1f, strength);
            }
        }

        // Short ticks at the four compass points.
        private void Cross(VertexHelper vertexHelper, Vector2 middle, float radius)
        {
            const float tick = 6f;
            Line(vertexHelper, middle + Vector2.up * radius, middle + Vector2.up * (radius - tick), 1f, 0.6f);
            Line(vertexHelper, middle + Vector2.down * radius, middle + Vector2.down * (radius - tick), 1f, 0.6f);
            Line(vertexHelper, middle + Vector2.left * radius, middle + Vector2.left * (radius - tick), 1f, 0.6f);
            Line(vertexHelper, middle + Vector2.right * radius, middle + Vector2.right * (radius - tick), 1f, 0.6f);
        }

        private void Line(VertexHelper vertexHelper, Vector2 a, Vector2 b, float width, float strength)
        {
            var direction = b - a;
            if (direction.sqrMagnitude < 1e-6f) return;

            var side = new Vector2(-direction.y, direction.x).normalized * width * 0.5f;
            Quad(vertexHelper, a - side, a + side, b + side, b - side, strength);
        }

        private void Dot(VertexHelper vertexHelper, Vector2 center, float radius, float strength)
        {
            Quad(vertexHelper, center + new Vector2(0f, radius), center + new Vector2(radius, 0f),
                center + new Vector2(0f, -radius), center + new Vector2(-radius, 0f), strength);
        }

        private void Quad(VertexHelper vertexHelper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float strength)
        {
            var start = vertexHelper.currentVertCount;
            var tint = Tint(strength);
            vertexHelper.AddVert(a, tint, Vector4.zero);
            vertexHelper.AddVert(b, tint, Vector4.zero);
            vertexHelper.AddVert(c, tint, Vector4.zero);
            vertexHelper.AddVert(d, tint, Vector4.zero);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start, start + 2, start + 3);
        }

        private void Triangle(VertexHelper vertexHelper, Vector2 a, Vector2 b, Vector2 c, float strength)
        {
            var start = vertexHelper.currentVertCount;
            var tint = Tint(strength);
            vertexHelper.AddVert(a, tint, Vector4.zero);
            vertexHelper.AddVert(b, tint, Vector4.zero);
            vertexHelper.AddVert(c, tint, Vector4.zero);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
        }

        private Color32 Tint(float strength)
        {
            var tint = color;
            tint.a *= strength;
            return tint;
        }
    }
}
