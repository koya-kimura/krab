using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    // Drawing: indirect draws per variant, culled per camera, and the trees' ids for the cutout.
    public sealed partial class ArborForest
    {
        private void WriteDraws(int[] instanceOffsets)
        {
            var variants = _variantInstanceCounts.Length;
            var args = new uint[variants * ArgsPerDraw];
            var leafArgs = new uint[variants * ArgsPerDraw];
            _drawProperties = new MaterialPropertyBlock[variants];
            _triangleCount = 0;
            _leafTriangleCount = 0;
            for (var variant = 0; variant < variants; variant++)
            {
                var vertexCount = _variantSegmentCounts[variant] * _builtSides * 6;
                args[variant * ArgsPerDraw] = (uint)vertexCount;
                args[variant * ArgsPerDraw + 1] = (uint)_variantInstanceCounts[variant];
                _triangleCount += (long)vertexCount / 3 * _variantInstanceCounts[variant];
                leafArgs[variant * ArgsPerDraw] = (uint)(_variantLeafCounts[variant] * 6);
                leafArgs[variant * ArgsPerDraw + 1] = (uint)_variantInstanceCounts[variant];
                _leafTriangleCount += (long)_variantLeafCounts[variant] * 2 * _variantInstanceCounts[variant];

                _drawProperties[variant] = new MaterialPropertyBlock();
                _drawProperties[variant].SetInteger(SegmentOffsetId, _variantSegmentOffsets[variant]);
                _drawProperties[variant].SetInteger(InstanceOffsetId, instanceOffsets[variant]);
                _drawProperties[variant].SetInteger(LeafOffsetId, _variantLeafOffsets[variant]);
            }

            _argsBuffer?.Release();
            _argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, variants,
                GraphicsBuffer.IndirectDrawArgs.size);
            _argsBuffer.SetData(args);
            _leafArgsBuffer?.Release();
            _leafArgsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, variants,
                GraphicsBuffer.IndirectDrawArgs.size);
            _leafArgsBuffer.SetData(leafArgs);
            _args = args;
            _leafArgs = leafArgs;
        }

        /// <summary>No trees drawn (a world without them), whatever the settings say.</summary>
        public bool Hidden { get; set; }

        // Lists, per variant, the trees in view just before this camera renders; ids stay the trees' own.
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _visibleBuffer == null || _argsBuffer == null || _leafArgsBuffer == null ||
                _instanceOffsets.Length != _variantInstanceCounts.Length)
                return;

            _culling.Begin(camera, _cullDistance.Get());
            _visibleCount = 0;
            for (var variant = 0; variant < _variantInstanceCounts.Length; variant++)
            {
                var start = _instanceOffsets[variant];
                var count = 0;
                for (var i = start; i < start + _variantInstanceCounts[variant] && !Hidden; i++)
                {
                    if (_culling.IsVisible(_instanceBounds[i])) _visible[start + count++] = (uint)i;
                }

                _args[variant * ArgsPerDraw + 1] = (uint)count;
                _leafArgs[variant * ArgsPerDraw + 1] = (uint)count;
                _visibleCount += count;
            }

            _visibleBuffer.SetData(_visible);
            _argsBuffer.SetData(_args);
            _leafArgsBuffer.SetData(_leafArgs);
        }

        /// <summary>
        /// Draws every tree's id (40000 + instance + 1, in 1/65535 steps), trunks and leaves, with the camera's depth,
        /// into the bound target. For the cutout, inside the camera's render graph after the opaques.
        /// </summary>
        public void DrawIds(UnityEngine.Rendering.RasterCommandBuffer commands)
        {
            if (!_material || _drawProperties == null || _argsBuffer == null) return;

            var stride = GraphicsBuffer.IndirectDrawArgs.size;
            var tubePass = _material.FindPass("ArborTubeId");
            var leafPass = _leafMaterial ? _leafMaterial.FindPass("ArborLeafId") : -1;
            var leaves = _leavesOn.Get() && leafPass >= 0 && _leafBuffer != null && _leafArgsBuffer != null;
            for (var variant = 0; variant < _variantInstanceCounts.Length; variant++)
            {
                if (_variantInstanceCounts[variant] == 0) continue;

                commands.DrawProceduralIndirect(Matrix4x4.identity, _material, tubePass, MeshTopology.Triangles,
                    _argsBuffer, variant * stride, _drawProperties[variant]);
                if (leaves && _variantLeafCounts[variant] > 0)
                    commands.DrawProceduralIndirect(Matrix4x4.identity, _leafMaterial, leafPass,
                        MeshTopology.Triangles, _leafArgsBuffer, variant * stride, _drawProperties[variant]);
            }
        }

        private void DrawLeaves(Bounds bounds)
        {
            if (!_leavesOn.Get() || !_leafMaterial || _leafBuffer == null || _leafArgsBuffer == null) return;

            _leafMaterial.SetBuffer(LeavesId, _leafBuffer);
            _leafMaterial.SetBuffer(InstancesId, _instanceBuffer);
            _leafMaterial.SetBuffer(VisibleId, _visibleBuffer);
            _leafMaterial.SetColor(ColorId, _leafColor.Get());
            _leafMaterial.SetInteger(LeafShapeId, _leafShape.Get());
            _leafMaterial.SetVector(LeafLookId,
                new Vector4(Mathf.Clamp01(_leafOpacity.Get()), Mathf.Max(0f, _leafTranslucency.Get()), 0f, 0f));
            for (var variant = 0; variant < _variantInstanceCounts.Length; variant++)
            {
                if (_variantInstanceCounts[variant] == 0 || _variantLeafCounts[variant] == 0) continue;

                var renderParams = new RenderParams(_leafMaterial)
                {
                    camera = _camera,
                    layer = gameObject.layer,
                    worldBounds = bounds,
                    matProps = _drawProperties[variant]
                };
                Graphics.RenderPrimitivesIndirect(renderParams, MeshTopology.Triangles, _leafArgsBuffer, 1, variant);
            }
        }

        private readonly struct Instance
        {
            public readonly Matrix4x4 ObjectToWorld;
            public readonly Vector4 Options;

            public Instance(Matrix4x4 objectToWorld, float tint)
            {
                ObjectToWorld = objectToWorld;
                Options = new Vector4(tint, 0f, 0f, 0f);
            }
        }
    }
}
