using System;
using System.Collections.Generic;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// Street pieces (cars, buses, tubs, boxes) drawn with the city's SkylinePiece shader, each turned by a
    /// quaternion about its middle. Ids from the given base.
    /// </summary>
    internal sealed class PieceCopies : IDisposable
    {
        private const string IdPassName = "SkylinePieceId";

        private static readonly int PiecesId = Shader.PropertyToID("_Pieces");
        private static readonly int PieceTurnsId = Shader.PropertyToID("_PieceTurns");
        private static readonly int PieceTurnedId = Shader.PropertyToID("_PieceTurned");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");

        private readonly Material _material;
        private readonly int _idBase;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly MaterialPropertyBlock _idProperties = new();
        private readonly List<SkylinePiece> _pieces = new();
        private readonly List<Vector4> _turns = new();
        private GraphicsBuffer _pieceBuffer;
        private GraphicsBuffer _turnBuffer;

        public PieceCopies(Material material, int idBase)
        {
            _material = material;
            _idBase = idBase;
        }

        public void Clear()
        {
            _pieces.Clear();
            _turns.Clear();
        }

        /// <param name="center">Where its middle goes.</param>
        /// <param name="size">Width, height, length.</param>
        public void Add(Vector3 center, Quaternion turn, Vector3 size, PieceShape shape, float tint)
        {
            _pieces.Add(SkylinePiece.Clay(new Vector2(center.x, center.z), center.y - size.y * 0.5f, 0f, size, shape,
                tint));
            _turns.Add(ArrangementBuffers.Quaternion(turn));
        }

        public void Draw(Camera camera, int layer, Bounds bounds)
        {
            if (_pieces.Count == 0) return;

            ArrangementBuffers.Upload(ref _pieceBuffer, _pieces, SkylinePiece.Stride);
            ArrangementBuffers.Upload(ref _turnBuffer, _turns, sizeof(float) * 4);
            foreach (var properties in new[] { _properties, _idProperties })
            {
                properties.SetBuffer(PiecesId, _pieceBuffer);
                properties.SetBuffer(PieceTurnsId, _turnBuffer);
                properties.SetFloat(PieceTurnedId, 1f);
            }

            _idProperties.SetFloat(CutoutIdBaseId, _idBase);
            Graphics.RenderPrimitives(ArrangementBuffers.Params(_material, _properties, camera, layer, bounds),
                MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, _pieces.Count);
        }

        public void DrawIds(RasterCommandBuffer commands)
        {
            if (_pieces.Count == 0 || _pieceBuffer == null) return;

            commands.DrawProcedural(Matrix4x4.identity, _material, _material.FindPass(IdPassName),
                MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, _pieces.Count, _idProperties);
        }

        public void Dispose()
        {
            _pieceBuffer?.Release();
            _turnBuffer?.Release();
        }
    }

    /// <summary>Fish, rocks and water weed drawn with the lake's LakeLife shader, each turned by a quaternion.</summary>
    internal sealed class LifeCopies : IDisposable
    {
        private const string IdPassName = "LakeLifeId";

        private static readonly int LifeId = Shader.PropertyToID("_Life");
        private static readonly int LifeTurnsId = Shader.PropertyToID("_LifeTurns");
        private static readonly int LifeTurnedId = Shader.PropertyToID("_LifeTurned");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");

        private readonly Material _material;
        private readonly int _idBase;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly MaterialPropertyBlock _idProperties = new();
        private readonly List<LakeLife.Life> _life = new();
        private readonly List<Vector4> _turns = new();
        private GraphicsBuffer _lifeBuffer;
        private GraphicsBuffer _turnBuffer;

        public LifeCopies(Material material, int idBase)
        {
            _material = material;
            _idBase = idBase;
        }

        public void Clear()
        {
            _life.Clear();
            _turns.Clear();
        }

        /// <param name="origin">The shape's own origin (a fish's middle, a rock's or a weed's foot).</param>
        public void Add(Vector3 origin, Quaternion turn, LakeLife.Life life)
        {
            _life.Add(new LakeLife.Life(origin, 0f, life.Size, (LakeLife.LifeShape)life.Shape,
                new Color(life.Color.x, life.Color.y, life.Color.z), life.Motion));
            _turns.Add(ArrangementBuffers.Quaternion(turn));
        }

        public void Draw(Camera camera, int layer, Bounds bounds)
        {
            if (_life.Count == 0) return;

            ArrangementBuffers.Upload(ref _lifeBuffer, _life, LakeLife.Life.Stride);
            ArrangementBuffers.Upload(ref _turnBuffer, _turns, sizeof(float) * 4);
            foreach (var properties in new[] { _properties, _idProperties })
            {
                properties.SetBuffer(LifeId, _lifeBuffer);
                properties.SetBuffer(LifeTurnsId, _turnBuffer);
                properties.SetFloat(LifeTurnedId, 1f);
            }

            _idProperties.SetFloat(CutoutIdBaseId, _idBase);
            Graphics.RenderPrimitives(ArrangementBuffers.Params(_material, _properties, camera, layer, bounds),
                MeshTopology.Triangles, LakeLife.Life.VerticesPerLife, _life.Count);
        }

        public void DrawIds(RasterCommandBuffer commands)
        {
            if (_life.Count == 0 || _lifeBuffer == null) return;

            commands.DrawProcedural(Matrix4x4.identity, _material, _material.FindPass(IdPassName),
                MeshTopology.Triangles, LakeLife.Life.VerticesPerLife, _life.Count, _idProperties);
        }

        public void Dispose()
        {
            _lifeBuffer?.Release();
            _turnBuffer?.Release();
        }
    }

    /// <summary>
    /// Whole buildings of the city (all their boxes), scaled down and turned about their middle, drawn with the
    /// city's SkylineBuilding shader. Ids from the given base (base + copy + 1).
    /// </summary>
    internal sealed class BuildingCopies : IDisposable
    {
        private const string IdPassName = "SkylineBuildingId";
        private const int VerticesPerBox = 36;

        private static readonly int BoxesId = Shader.PropertyToID("_Boxes");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int BoxTurnsId = Shader.PropertyToID("_BoxTurns");
        private static readonly int BoxTurnedId = Shader.PropertyToID("_BoxTurned");
        private static readonly int BuildingIdOffsetId = Shader.PropertyToID("_BuildingIdOffset");

        private readonly Material _material;
        private readonly float _idOffset;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly List<(int Start, int Count, Bounds Bounds)> _buildings = new();
        private readonly List<SkylineLayout.Box> _sorted = new();
        private readonly List<SkylineLayout.Box> _boxes = new();
        private readonly List<Vector4> _turns = new();
        private readonly List<uint> _visible = new();
        private IReadOnlyList<SkylineLayout.Box> _source;
        private GraphicsBuffer _boxBuffer;
        private GraphicsBuffer _turnBuffer;
        private GraphicsBuffer _visibleBuffer;
        private int _copies;

        public BuildingCopies(Material material, int idBase)
        {
            _material = material;
            // The shader adds its own WorldCutoutIds.Buildings.
            _idOffset = idBase - WorldCutoutIds.Buildings;
        }

        /// <summary>How many buildings the city has to copy.</summary>
        public int Count => _buildings.Count;

        /// <summary>The city's boxes, grouped by building again when they change.</summary>
        public void Use(IReadOnlyList<SkylineLayout.Box> boxes)
        {
            if (ReferenceEquals(boxes, _source)) return;

            _source = boxes;
            _buildings.Clear();
            _sorted.Clear();
            var byBuilding = new SortedDictionary<int, List<SkylineLayout.Box>>();
            foreach (var box in boxes)
            {
                var building = (int)box.Options.z;
                if (building <= 0) continue;

                if (!byBuilding.TryGetValue(building, out var list))
                    byBuilding[building] = list = new List<SkylineLayout.Box>();
                list.Add(box);
            }

            foreach (var list in byBuilding.Values)
            {
                var bounds = new Bounds(list[0].Center, list[0].Size);
                foreach (var box in list)
                    bounds.Encapsulate(new Bounds(box.Center, box.Size));
                _buildings.Add((_sorted.Count, list.Count, bounds));
                _sorted.AddRange(list);
            }
        }

        /// <summary>A building's size (width, height, length).</summary>
        public Vector3 Size(int building) => _buildings[Mathf.Abs(building) % _buildings.Count].Bounds.size;

        public void Clear()
        {
            _boxes.Clear();
            _turns.Clear();
            _copies = 0;
        }

        /// <param name="center">Where the building's middle goes.</param>
        /// <param name="scale">Its size against the city's.</param>
        public void Add(int building, Vector3 center, Quaternion turn, float scale)
        {
            if (_buildings.Count == 0) return;

            var (start, count, bounds) = _buildings[Mathf.Abs(building) % _buildings.Count];
            _copies++;
            var q = ArrangementBuffers.Quaternion(turn);
            for (var i = start; i < start + count; i++)
            {
                var box = _sorted[i];
                var offset = turn * ((box.Center - bounds.center) * scale);
                _boxes.Add(new SkylineLayout.Box(center + offset, box.Size * scale,
                    (SkylineLayout.BoxKind)Mathf.RoundToInt(box.Options.x), box.Options.y, _copies));
                _turns.Add(q);
            }
        }

        public void Draw(Camera camera, int layer, Bounds bounds)
        {
            if (_boxes.Count == 0) return;

            while (_visible.Count < _boxes.Count)
                _visible.Add((uint)_visible.Count);
            ArrangementBuffers.Upload(ref _boxBuffer, _boxes, SkylineLayout.Box.Stride);
            ArrangementBuffers.Upload(ref _turnBuffer, _turns, sizeof(float) * 4);
            ArrangementBuffers.Upload(ref _visibleBuffer, _visible, sizeof(uint));
            _properties.SetBuffer(BoxesId, _boxBuffer);
            _properties.SetBuffer(VisibleId, _visibleBuffer);
            _properties.SetBuffer(BoxTurnsId, _turnBuffer);
            _properties.SetFloat(BoxTurnedId, 1f);
            _properties.SetFloat(BuildingIdOffsetId, _idOffset);
            Graphics.RenderPrimitives(ArrangementBuffers.Params(_material, _properties, camera, layer, bounds),
                MeshTopology.Triangles, VerticesPerBox, _boxes.Count);
        }

        public void DrawIds(RasterCommandBuffer commands)
        {
            if (_boxes.Count == 0 || _boxBuffer == null) return;

            commands.DrawProcedural(Matrix4x4.identity, _material, _material.FindPass(IdPassName),
                MeshTopology.Triangles, VerticesPerBox, _boxes.Count, _properties);
        }

        public void Dispose()
        {
            _boxBuffer?.Release();
            _turnBuffer?.Release();
            _visibleBuffer?.Release();
        }
    }

    internal static class ArrangementBuffers
    {
        public static Vector4 Quaternion(Quaternion q) => new(q.x, q.y, q.z, q.w);

        /// <summary>Into the buffer, made larger (to a power of two) when it is too small.</summary>
        public static void Upload<T>(ref GraphicsBuffer buffer, List<T> data, int stride) where T : struct
        {
            if (buffer == null || buffer.count < data.Count)
            {
                buffer?.Release();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(data.Count), stride);
            }

            buffer.SetData(data);
        }

        public static RenderParams Params(Material material, MaterialPropertyBlock properties, Camera camera, int layer,
            Bounds bounds)
        {
            return new RenderParams(material)
            {
                camera = camera, layer = layer, worldBounds = bounds, matProps = properties
            };
        }
    }
}
