using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using Unite.Canvas;
using UnityEngine;
using Shape = Krab.Shows.ShirtMeetsLausbub.World.Atmosphere.WorldSpotlights.LightShape;

namespace Krab.Shows.ShirtMeetsLausbub.World.Shapes
{
    // The lights' shapes as the world's spots cut them (WorldSpot.hlsl), flat on the canvas, turned as the head is on
    // the screen: x across the head, y up it, in edge widths (1 is the cone's edge) times the radius in pixels.
    public sealed partial class WorldLightCircles
    {
        // Ring: the band, in edge widths.
        private const float RingInner = 0.55f;
        private const float RingOuter = 0.95f;
        // Slits: the open part of each, from and to, as a share of its period (the shader's soft edges' middles).
        private const float SlitFrom = 0.16f;
        private const float SlitTo = 0.64f;
        private const int DappleSpots = 16;

        // One light's shape around (x, y), radius: pixels for an edge width.
        private void DrawShape(int light, float x, float y, float radius, Color color)
        {
            _canvas.Push();
            try
            {
                _canvas.ResetMatrix();
                _canvas.Translate(x, y);
                Turn(light);
                _canvas.NoStroke();
                _canvas.Fill(color);
                _canvas.EllipseMode = ShapeMode.Center;
                _canvas.RectMode = ShapeMode.Center;
                var aspect = _lights.ShapeAspect;
                var r = radius;
                switch (_lights.ShapeOf(light))
                {
                    case Shape.Square:
                        _canvas.Rect(0f, 0f, 2f * r, 2f * r);
                        break;
                    case Shape.Wide:
                        _canvas.Rect(0f, 0f, 2f * r, 2f * r / aspect);
                        break;
                    case Shape.Tall:
                        _canvas.Rect(0f, 0f, 2f * r / aspect, 2f * r);
                        break;
                    case Shape.Dots:
                        DrawDots(r);
                        break;
                    case Shape.Ring:
                        _canvas.NoFill();
                        _canvas.Stroke(color);
                        _canvas.StrokeWeight((RingOuter - RingInner) * r);
                        _canvas.Circle(0f, 0f, (RingOuter + RingInner) * r);
                        break;
                    case Shape.Slits:
                        DrawSlits(r);
                        break;
                    case Shape.Dappled:
                        DrawDapple(light, r);
                        break;
                    default:
                        _canvas.Circle(0f, 0f, 2f * r);
                        break;
                }
            }
            finally
            {
                _canvas.Pop();
            }
        }

        // Turns the canvas so x runs across the head and y up it, as they lie on the screen (mirrored if need be),
        // then by the shape's turn within that: the head's own right is laid on the screen, not the turning one, whose
        // angle there would speed up and slow down wherever the light is not square to the screen.
        private void Turn(int light)
        {
            var view = Quaternion.Inverse(_lights.ViewCamera.transform.rotation);
            var right = _lights.LightRestRight(light);
            var up = Vector3.Cross(_lights.LightDirection(light), right);
            var across = OnCanvas(view * right);
            var along = OnCanvas(view * up);
            if (across.sqrMagnitude < 1e-6f) return;

            _canvas.Rotate(Mathf.Atan2(across.y, across.x));
            if (across.x * along.y - across.y * along.x < 0f) _canvas.Scale(1f, -1f);
            if (_lights.LightRight(light) != right) _canvas.Rotate(_lights.ShapeTurn * Mathf.Deg2Rad);
        }

        // A direction in the camera's frame on the canvas (y down when it counts from the top).
        private Vector2 OnCanvas(Vector3 direction) =>
            new Vector2(direction.x, _invertY ? -direction.y : direction.y).normalized;

        // The shader's hexagonal grid of dots (WorldSpotDots): the same centers and sizes.
        private void DrawDots(float r)
        {
            var cell = 2f / _lights.Dots;
            var spacing = new Vector2(cell, cell * 1.7320508f);
            var rows = Mathf.CeilToInt(1f / spacing.y) + 1;
            var columns = Mathf.CeilToInt(1f / spacing.x) + 1;
            for (var row = -rows; row <= rows; row++)
            {
                for (var column = -columns; column <= columns; column++)
                {
                    Dot(new Vector2(column * spacing.x, row * spacing.y));
                    Dot(new Vector2((column + 0.5f) * spacing.x, (row + 0.5f) * spacing.y));
                }
            }

            void Dot(Vector2 center)
            {
                if (center.magnitude > 1f - cell * 0.45f) return;

                var size = cell * 0.42f * Mathf.Lerp(0.55f, 1f, Hash(Round(center * 1000f)));
                _canvas.Circle(center.x * r, center.y * r, size * 1.8f * r);
            }
        }

        // Bands across the light, cut to its round edge (WorldSpotPattern's slits).
        private void DrawSlits(float r)
        {
            var count = _lights.Slits;
            var period = 2f / count;
            for (var i = 0; i < count; i++)
            {
                var y = -1f + (i + (SlitFrom + SlitTo) * 0.5f) * period;
                var half = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                if (half <= 0f) continue;

                _canvas.Rect(0f, y * r, half * 2f * r, (SlitTo - SlitFrom) * period * r);
            }
        }

        // Light through leaves: a few spots of each light's own (not the shader's noise, but its look).
        private void DrawDapple(int light, float r)
        {
            var random = new System.Random(light * 977 + 13);
            for (var i = 0; i < DappleSpots; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var distance = Mathf.Sqrt((float)random.NextDouble()) * 0.8f;
                var size = Mathf.Lerp(0.12f, 0.38f, (float)random.NextDouble());
                _canvas.Circle(Mathf.Cos(angle) * distance * r, Mathf.Sin(angle) * distance * r, size * r);
            }
        }

        private static Vector2 Round(Vector2 value) => new(Mathf.Round(value.x), Mathf.Round(value.y));

        // WorldSpotHash.
        private static float Hash(Vector2 p)
        {
            var value = Mathf.Sin(Vector2.Dot(p, new Vector2(127.1f, 311.7f))) * 43758.5453f;
            return value - Mathf.Floor(value);
        }
    }
}
