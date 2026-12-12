using System;
using Krab.TypeLayout.Core.Geometry;
using UnityEngine;

namespace Krab.TypeLayout.Unity.Rendering
{
    /// <summary>
    /// Draws images among the text (p5.Unite draws no images): each a quad just past the near plane of the text's
    /// camera, at a place in output pixels (y down, as the canvas), turned as the glyphs are. Drawn for the frame it is
    /// called in. Owns its material and quad; dispose it with its owner.
    /// </summary>
    public sealed class TypeLayoutImageRenderer : IDisposable
    {
        private const string ShaderName = "Hidden/Krab/TypeLayout/Image";
        // Just past the near plane, so nothing of the layer is in front of it.
        private const float NearOffset = 0.01f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private Material _material;
        private Mesh _mesh;
        private MaterialPropertyBlock _properties;
        private bool _missing;

        /// <summary>
        /// Draws texture this frame inside a box of width × height output pixels centred on center, turned by
        /// rotationDegrees as the canvas turns (clockwise on screen), keeping the texture's proportions, tinted by color.
        /// </summary>
        public void Draw(Camera camera, int layer, Texture texture, Point2 center, double width, double height,
            double rotationDegrees, Color color)
        {
            if (!camera || !texture || width <= 0 || height <= 0 || !Prepare()) return;

            var pixelWidth = camera.pixelWidth;
            var pixelHeight = camera.pixelHeight;
            if (pixelWidth <= 0 || pixelHeight <= 0) return;

            // Fit the texture in the box.
            var aspect = texture.width / (double)Math.Max(1, texture.height);
            if (aspect > width / height) height = width / aspect;
            else width = height * aspect;

            var depth = camera.nearClipPlane + NearOffset;
            var middle = ToWorld(camera, center.X, center.Y, pixelWidth, pixelHeight, depth);
            var perPixel = Vector3.Distance(middle,
                ToWorld(camera, center.X + 1, center.Y, pixelWidth, pixelHeight, depth));
            var scale = new Vector3((float)(width * perPixel), (float)(height * perPixel), 1f);
            var rotation = camera.transform.rotation * Quaternion.AngleAxis(-(float)rotationDegrees, Vector3.forward);

            _properties.SetTexture(MainTexId, texture);
            _properties.SetColor(ColorId, color);
            var renderParams = new RenderParams(_material)
            {
                camera = camera,
                layer = layer,
                matProps = _properties,
                worldBounds = new Bounds(middle, Vector3.one * (scale.magnitude + 1f))
            };
            Graphics.RenderMesh(renderParams, _mesh, 0, Matrix4x4.TRS(middle, rotation, scale));
        }

        public void Dispose()
        {
            if (_material) UnityEngine.Object.Destroy(_material);
            if (_mesh) UnityEngine.Object.Destroy(_mesh);
            _material = null;
            _mesh = null;
        }

        // A point of the picture (output pixels, y down) in the world, depth in front of the camera.
        private static Vector3 ToWorld(Camera camera, double x, double y, int width, int height, float depth) =>
            camera.ViewportToWorldPoint(new Vector3((float)(x / width), 1f - (float)(y / height), depth));

        // The material and quad, made once; false without the shader (warned once).
        private bool Prepare()
        {
            if (_material) return true;
            if (_missing) return false;

            var shader = Shader.Find(ShaderName);
            if (!shader)
            {
                _missing = true;
                Debug.LogWarning($"{nameof(TypeLayoutImageRenderer)}: shader {ShaderName} not found.");
                return false;
            }

            _material = new Material(shader) { name = "Type Layout Image", hideFlags = HideFlags.HideAndDontSave };
            _mesh = CreateQuad();
            _properties = new MaterialPropertyBlock();
            return true;
        }

        private static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "Type Layout Image", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
