using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    // Copies of the forest's trees, trunks and leaves, placed anywhere (WorldArrangement).
    public sealed partial class ArborForest
    {
        private static readonly int TreeIdOffsetId = Shader.PropertyToID("_TreeIdOffset");
        private static readonly int LookId = Shader.PropertyToID("_ArrangementLook");
        private static readonly int LensId = Shader.PropertyToID("_ArrangementLens");
        private static readonly int WindParamsId = Shader.PropertyToID("_ArborWindParams");

        /// <summary>How many kinds of tree there are; a copy picks one.</summary>
        public int VariantCount => _variantSegmentCounts.Length;

        /// <summary>About how far a tree of scale 1 reaches up (and out).</summary>
        public float TreeExtent => _treeExtent;

        /// <summary>
        /// Trees drawn with the forest's shaders and shapes at any transform, set again each frame. Ids follow the
        /// given base (base + index + 1, at least WorldCutoutIds.Trees).
        /// </summary>
        public sealed class Copies : IDisposable
        {
            private readonly ArborForest _forest;
            private readonly int _idOffset;
            private readonly List<(int Variant, Instance Instance)> _trees = new();
            private readonly List<Instance> _instances = new();
            private readonly List<uint> _visible = new();
            private MaterialPropertyBlock[] _tubeProperties = Array.Empty<MaterialPropertyBlock>();
            private MaterialPropertyBlock[] _leafProperties = Array.Empty<MaterialPropertyBlock>();
            private uint[] _args = Array.Empty<uint>();
            private uint[] _leafArgs = Array.Empty<uint>();
            private int[] _counts = Array.Empty<int>();
            private GraphicsBuffer _instanceBuffer;
            private GraphicsBuffer _visibleBuffer;
            private GraphicsBuffer _argsBuffer;
            private GraphicsBuffer _leafArgsBuffer;

            public Copies(ArborForest forest, int idBase)
            {
                _forest = forest;
                _idOffset = Mathf.Max(0, idBase - WorldCutoutIds.Trees);
            }

            /// <summary>How they are lit and shown (WorldOverlay.hlsl): the camera's light's share, how far faded.</summary>
            public Vector4 Look { get; set; }

            /// <summary>The held lens's share (WorldOverlay.hlsl): 1 held, 0 the camera's own.</summary>
            public float Lens { get; set; }

            public void Clear() => _trees.Clear();

            /// <param name="variant">Which kind of tree (wrapped to <see cref="VariantCount"/>).</param>
            /// <param name="objectToWorld">From the tree's foot (scale 1 is the forest's size).</param>
            public void Add(int variant, Matrix4x4 objectToWorld, float tint)
            {
                var variants = _forest.VariantCount;
                if (variants > 0) _trees.Add((Mathf.Abs(variant) % variants, new Instance(objectToWorld, tint)));
            }

            public void Draw(Camera camera, int layer, Bounds bounds)
            {
                if (!Upload()) return;

                for (var variant = 0; variant < _counts.Length; variant++)
                {
                    if (_counts[variant] == 0) continue;

                    Graphics.RenderPrimitivesIndirect(Params(_forest._material, _tubeProperties[variant]),
                        MeshTopology.Triangles, _argsBuffer, 1, variant);
                    if (Leaves && _forest._variantLeafCounts[variant] > 0)
                        Graphics.RenderPrimitivesIndirect(Params(_forest._leafMaterial, _leafProperties[variant]),
                            MeshTopology.Triangles, _leafArgsBuffer, 1, variant);
                }

                RenderParams Params(Material material, MaterialPropertyBlock properties) =>
                    new(material) { camera = camera, layer = layer, worldBounds = bounds, matProps = properties };
            }

            public void DrawIds(RasterCommandBuffer commands)
            {
                if (_instances.Count == 0 || _argsBuffer == null) return;

                var stride = GraphicsBuffer.IndirectDrawArgs.size;
                var tubePass = _forest._material.FindPass("ArborTubeId");
                var leafPass = Leaves ? _forest._leafMaterial.FindPass("ArborLeafId") : -1;
                for (var variant = 0; variant < _counts.Length; variant++)
                {
                    if (_counts[variant] == 0) continue;

                    commands.DrawProceduralIndirect(Matrix4x4.identity, _forest._material, tubePass,
                        MeshTopology.Triangles, _argsBuffer, variant * stride, _tubeProperties[variant]);
                    if (leafPass >= 0 && _forest._variantLeafCounts[variant] > 0)
                        commands.DrawProceduralIndirect(Matrix4x4.identity, _forest._leafMaterial, leafPass,
                            MeshTopology.Triangles, _leafArgsBuffer, variant * stride, _leafProperties[variant]);
                }
            }

            public void Dispose()
            {
                _instanceBuffer?.Release();
                _visibleBuffer?.Release();
                _argsBuffer?.Release();
                _leafArgsBuffer?.Release();
            }

            private bool Leaves => _forest._leavesOn.Get() && _forest._leafMaterial && _forest._leafBuffer != null;

            // The trees grouped by kind, so each draw reads one range, and every one listed as in view.
            private bool Upload()
            {
                var forest = _forest;
                var variants = forest.VariantCount;
                _instances.Clear();
                _visible.Clear();
                if (_trees.Count == 0 || variants == 0 || !forest._material || forest._vertexBuffer == null)
                    return false;

                if (_counts.Length != variants) Resize(variants);
                var offsets = new int[variants];
                for (var variant = 0; variant < variants; variant++)
                {
                    offsets[variant] = _instances.Count;
                    foreach (var (kind, instance) in _trees)
                    {
                        if (kind == variant) _instances.Add(instance);
                    }

                    _counts[variant] = _instances.Count - offsets[variant];
                }

                for (var i = 0; i < _instances.Count; i++)
                    _visible.Add((uint)i);

                Ensure(ref _instanceBuffer, _instances.Count, InstanceStride);
                Ensure(ref _visibleBuffer, _visible.Count, sizeof(uint));
                _instanceBuffer.SetData(_instances);
                _visibleBuffer.SetData(_visible);

                const int argsPerDraw = ArgsPerDraw;
                for (var variant = 0; variant < variants; variant++)
                {
                    _args[variant * argsPerDraw] = (uint)(forest._variantSegmentCounts[variant] * forest._builtSides * 6);
                    _args[variant * argsPerDraw + 1] = (uint)_counts[variant];
                    _leafArgs[variant * argsPerDraw] = (uint)(forest._variantLeafCounts[variant] * 6);
                    _leafArgs[variant * argsPerDraw + 1] = (uint)_counts[variant];

                    var tube = _tubeProperties[variant];
                    tube.SetBuffer(VerticesId, forest._vertexBuffer);
                    tube.SetBuffer(InstancesId, _instanceBuffer);
                    tube.SetBuffer(VisibleId, _visibleBuffer);
                    tube.SetInteger(SidesId, forest._builtSides);
                    tube.SetInteger(SegmentOffsetId, forest._variantSegmentOffsets[variant]);
                    tube.SetInteger(InstanceOffsetId, offsets[variant]);
                    tube.SetInteger(TreeIdOffsetId, _idOffset);
                    tube.SetVector(LookId, Look);
                    tube.SetVector(LensId, new Vector4(Lens, 0f, 0f, 0f));
                    // No wind: it is a field over the world, so a copy moving through it (held by the camera) would
                    // shake from frame to frame.
                    tube.SetVector(WindParamsId, Vector4.zero);
                    tube.SetColor(ColorId, forest._color.Get());

                    if (forest._leafBuffer == null) continue;

                    var leaf = _leafProperties[variant];
                    leaf.SetBuffer(LeavesId, forest._leafBuffer);
                    leaf.SetBuffer(InstancesId, _instanceBuffer);
                    leaf.SetBuffer(VisibleId, _visibleBuffer);
                    leaf.SetInteger(LeafOffsetId, forest._variantLeafOffsets[variant]);
                    leaf.SetInteger(InstanceOffsetId, offsets[variant]);
                    leaf.SetInteger(TreeIdOffsetId, _idOffset);
                    leaf.SetVector(LookId, Look);
                    leaf.SetVector(LensId, new Vector4(Lens, 0f, 0f, 0f));
                    leaf.SetVector(WindParamsId, Vector4.zero);
                    leaf.SetColor(ColorId, forest._leafColor.Get());
                }

                _argsBuffer.SetData(_args);
                _leafArgsBuffer.SetData(_leafArgs);
                return true;
            }

            private void Resize(int variants)
            {
                _counts = new int[variants];
                _args = new uint[variants * ArgsPerDraw];
                _leafArgs = new uint[variants * ArgsPerDraw];
                _tubeProperties = new MaterialPropertyBlock[variants];
                _leafProperties = new MaterialPropertyBlock[variants];
                for (var variant = 0; variant < variants; variant++)
                {
                    _tubeProperties[variant] = new MaterialPropertyBlock();
                    _leafProperties[variant] = new MaterialPropertyBlock();
                }

                _argsBuffer?.Release();
                _argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, variants,
                    GraphicsBuffer.IndirectDrawArgs.size);
                _leafArgsBuffer?.Release();
                _leafArgsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, variants,
                    GraphicsBuffer.IndirectDrawArgs.size);
            }

            private static void Ensure(ref GraphicsBuffer buffer, int count, int stride)
            {
                if (buffer != null && buffer.count >= count) return;

                buffer?.Release();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(count), stride);
            }
        }
    }
}
