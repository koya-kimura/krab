using System.Collections.Generic;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    // The bar and the heads on it, drawn as the city's clay pieces (SkylinePiece): a dark box of a lamp with a lens
    // lit in its color and four barn doors, on a yoke hung from the bar by a short stem. Sizes in heads (unit).
    public sealed partial class WorldSpotlights
    {
        private const string PieceShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece";
        private const string IdPassName = "SkylinePieceId";
        // How far below the top of the picture a head's pivot hangs, and the lens ahead of the pivot.
        private const float BarDrop = 1.4f;
        private const float LensAhead = 0.5f;
        private const float BarAbove = 1.3f;
        private const float DoorAngle = 20f;
        // The yoke's cross piece, above the farthest the head reaches as it turns (its doors and cap).
        private const float YokeTop = 0.98f;
        // Grays of the clay, and how far the world's clay color is taken toward gray for them.
        private const float Body = 0.34f;
        private const float Metal = 0.46f;
        private const float Grayed = 0.7f;
        // The slab of depth the rig is squeezed into, in near planes: in front of the whole world and of the
        // arrangement held in front (1.2 to 2.5), so it hangs on the picture, its parts still in their order.
        private const float SlabNear = 1.02f;
        private const float SlabFar = 1.18f;
        // How far (in heads) the rig reaches before and behind the bar's depth.
        private const float RigReach = 2f;

        // The gray leaned a little to green, with the color grading.
        private static readonly Color GrayTint = new(0.88f, 1f, 0.92f);
        private static readonly int PiecesId = Shader.PropertyToID("_Pieces");
        private static readonly int PieceTurnsId = Shader.PropertyToID("_PieceTurns");
        private static readonly int PieceTurnedId = Shader.PropertyToID("_PieceTurned");
        private static readonly int ClayColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeId = Shader.PropertyToID("_Shade");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");
        private static readonly int LookId = Shader.PropertyToID("_ArrangementLook");

        // Referenced so player builds include it.
        [SerializeField] private Shader _pieceShader;

        private readonly List<SkylinePiece> _rigPieces = new();
        private readonly List<Vector4> _rigTurns = new();
        private MaterialPropertyBlock _rigProperties;
        private MaterialPropertyBlock _rigIdProperties;
        private bool _rigDrawn;
        private Vector4 _rigLook;
        private Material _rigMaterial;
        private GraphicsBuffer _rigPieceBuffer;
        private GraphicsBuffer _rigTurnBuffer;

        public Shader PieceShader
        {
            get => _pieceShader;
            set => _pieceShader = value;
        }

        private void CreateRig()
        {
            _rigProperties = new MaterialPropertyBlock();
            _rigIdProperties = new MaterialPropertyBlock();
            var shader = _pieceShader ? _pieceShader : Shader.Find(PieceShaderName);
            if (shader)
                _rigMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(WorldSpotlights)} could not find the shader {PieceShaderName}.", this);
        }

        private void DestroyRig()
        {
            _rigPieceBuffer?.Release();
            _rigTurnBuffer?.Release();
            Destroy(_rigMaterial);
        }

        /// <summary>The bar and heads as one cutout id, so the effects leave them as drawn (WorldCutoutIds.Rig).</summary>
        public void DrawIds(RasterCommandBuffer commands)
        {
            if (!_rigDrawn || !_rigMaterial || _rigIdProperties == null || _rigPieces.Count == 0) return;

            _rigIdProperties.SetBuffer(PiecesId, _rigPieceBuffer);
            _rigIdProperties.SetBuffer(PieceTurnsId, _rigTurnBuffer);
            _rigIdProperties.SetFloat(PieceTurnedId, 1f);
            _rigIdProperties.SetFloat(CutoutIdBaseId, WorldCutoutIds.Rig);
            _rigIdProperties.SetVector(LookId, _rigLook);
            commands.DrawProcedural(Matrix4x4.identity, _rigMaterial, _rigMaterial.FindPass(IdPassName),
                MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, _rigPieces.Count, _rigIdProperties);
        }

        private void DrawRig(int count)
        {
            _rigDrawn = false;
            if (!_rigMaterial || _rigProperties == null) return;

            _rigPieces.Clear();
            _rigTurns.Clear();
            var view = _camera.transform;
            var barPoint = BarPoint(0f, _camera.fieldOfView, out var unit);
            var barCenter = barPoint + view.up * (unit * BarAbove);
            // Across the whole picture, whatever the count, a little past its edges.
            var barLength = HalfWidth() * 2f + unit * 4f;
            Add(barCenter, view.rotation, new Vector3(barLength, unit * 0.09f, unit * 0.09f), Metal);

            for (var i = 0; i < count; i++)
            {
                var pivot = _pivots[i];
                var yoke = _yokes[i];
                var head = _heads[i];

                // The yoke: two arms from the pivot, a cross piece over the head and the stem up to the bar.
                foreach (var side in new[] { -1f, 1f })
                    AddAt(pivot, yoke, new Vector3(side * 0.5f, YokeTop * 0.5f, 0f),
                        new Vector3(0.05f, YokeTop + 0.03f, 0.1f), Metal);
                AddAt(pivot, yoke, new Vector3(0f, YokeTop, 0f), new Vector3(1.05f, 0.06f, 0.1f), Metal);
                AddAt(pivot, yoke, new Vector3(0f, (YokeTop + BarAbove) * 0.5f, 0f),
                    new Vector3(0.06f, BarAbove - YokeTop, 0.06f), Metal);
                AddAt(pivot, yoke, new Vector3(0f, BarAbove, 0f), new Vector3(0.16f, 0.14f, 0.16f), Metal);

                // The head: the body, a cap at the back, the lens and the barn doors. A little longer than it is wide
                // across the doors, not so much that it reads as another shape seen face on and from the side.
                AddAt(pivot, head, new Vector3(0f, 0f, 0f), new Vector3(0.8f, 0.8f, 0.9f), Body);
                AddAt(pivot, head, new Vector3(0f, 0f, -0.49f), new Vector3(0.5f, 0.5f, 0.08f), Body);
                var lens = _hues[i] * (0.2f + 0.9f * _levels[i]);
                AddAt(pivot, head, new Vector3(0f, 0f, 0.46f), new Vector3(0.66f, 0.66f, 0.04f), 1f,
                    PieceShape.Plate, lens);
                Door(Vector3.up, Vector3.right, -1f, new Vector3(0.8f, 0.02f, 0.3f));
                Door(Vector3.down, Vector3.right, 1f, new Vector3(0.8f, 0.02f, 0.3f));
                Door(Vector3.right, Vector3.up, 1f, new Vector3(0.02f, 0.62f, 0.26f));
                Door(Vector3.left, Vector3.up, -1f, new Vector3(0.02f, 0.62f, 0.26f));

                // A barn door hinged on the front edge on this side, opened outward.
                void Door(Vector3 side, Vector3 axis, float sign, Vector3 size)
                {
                    var open = Quaternion.AngleAxis(sign * DoorAngle, axis);
                    var hinge = side * 0.4f + Vector3.forward * 0.45f;
                    var center = hinge + open * Vector3.forward * (size.z * 0.5f);
                    AddAt(pivot, head * open, Vector3.zero, size, Body, PieceShape.Box, null,
                        pivot + head * (center * unit));
                }
            }

            ArrangementBuffers.Upload(ref _rigPieceBuffer, _rigPieces, SkylinePiece.Stride);
            ArrangementBuffers.Upload(ref _rigTurnBuffer, _rigTurns, sizeof(float) * 4);
            if (_city)
            {
                // The world's clay, taken toward its own gray so the lamps sit in it without its tint.
                _city.ApplyLook(_rigMaterial);
                var clay = _rigMaterial.GetColor(ClayColorId);
                var gray = clay.grayscale;
                _rigMaterial.SetColor(ClayColorId,
                    Color.Lerp(clay, new Color(gray, gray, gray, clay.a), Grayed) * GrayTint);
            }
            else
            {
                _rigMaterial.SetColor(ClayColorId, GrayTint);
                _rigMaterial.SetVector(ShadeId, Vector4.zero);
            }

            _rigProperties.SetBuffer(PiecesId, _rigPieceBuffer);
            _rigProperties.SetBuffer(PieceTurnsId, _rigTurnBuffer);
            _rigProperties.SetFloat(PieceTurnedId, 1f);
            _rigLook = InFront(unit);
            _rigProperties.SetVector(LookId, _rigLook);
            var bounds = new Bounds(view.position, Vector3.one * (Mathf.Max(1f, _depth.Get()) * 4f + 10f));
            Graphics.RenderPrimitives(ArrangementBuffers.Params(_rigMaterial, _rigProperties, _camera,
                gameObject.layer, bounds), MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, _rigPieces.Count);
            _rigDrawn = true;

            // A part at local (in heads) in the turned frame about the pivot.
            void AddAt(Vector3 pivot, Quaternion turn, Vector3 local, Vector3 size, float tint,
                PieceShape shape = PieceShape.Box, Color? lamp = null, Vector3? at = null)
            {
                Add(at ?? pivot + turn * (local * unit), turn, size * unit, tint, shape, lamp);
            }
        }

        // A piece with its middle at center, turned.
        private void Add(Vector3 center, Quaternion turn, Vector3 size, float tint, PieceShape shape = PieceShape.Box,
            Color? lamp = null)
        {
            var piece = SkylinePiece.Clay(new Vector2(center.x, center.z), center.y - size.y * 0.5f, 0f, size, shape,
                tint);
            _rigPieces.Add(lamp.HasValue ? piece.WithLamp(lamp.Value) : piece);
            _rigTurns.Add(ArrangementBuffers.Quaternion(turn));
        }

        // WorldOverlay.hlsl's clip-depth map (z, w of _ArrangementLook; the world's light kept) that takes the rig's
        // depths, around the bar's, into the slab just past the near plane. With the camera's own projection, so it
        // holds whichever way the depth runs.
        private Vector4 InFront(float unit)
        {
            var projection = GL.GetGPUProjectionMatrix(_camera.projectionMatrix, true);
            var near = Mathf.Max(_camera.nearClipPlane, 0.01f);
            var depth = Mathf.Max(0.5f, _depth.Get());
            var from = Depth(Mathf.Max(depth - unit * RigReach, near * 1.01f));
            var span = Depth(depth + unit * RigReach) - from;
            if (Mathf.Abs(span) < 1e-9f) return Vector4.zero;

            var to = Depth(near * SlabNear);
            var scale = (Depth(near * SlabFar) - to) / span;
            return new Vector4(0f, 0f, scale, to - scale * from);

            // z / w of a point this far ahead.
            float Depth(float distance) => (-projection.m22 * distance + projection.m23) / distance;
        }

        private float HalfWidth() =>
            Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.5f, _depth.Get()) * _camera.aspect;
    }
}
