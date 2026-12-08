using UnityEngine;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    // Building: tree variants grown on the CPU and turned into tubes on the GPU, then the path and the placements.
    public sealed partial class ArborForest
    {
        // Each variant grows from its own seed; their segments sit back to back in one buffer.
        private void BuildTrees(TreeKey key)
        {
            _treesBuilt = true;
            _builtTree = key;
            _builtSides = key.Sides;
            _segments.Clear();
            _leaves.Clear();
            _variantSegmentCounts = new int[key.Variants];
            _variantSegmentOffsets = new int[key.Variants];
            _variantLeafCounts = new int[key.Variants];
            _variantLeafOffsets = new int[key.Variants];

            var preset = ArborPresets.All[key.Preset];
            for (var variant = 0; variant < key.Variants; variant++)
            {
                var random = new Random(key.Seed * 7919 + variant);
                var symbols = preset.Expand(key.Iterations, random, MaxSymbols);
                ArborTurtle.Interpret(symbols, key.Settings, random, _treeSegments, _treeLeaves, MaxSegmentsPerTree,
                    MaxLeavesPerTree);
                _variantSegmentOffsets[variant] = _segments.Count;
                _variantSegmentCounts[variant] = _treeSegments.Count;
                _segments.AddRange(_treeSegments);
                _variantLeafOffsets[variant] = _leaves.Count;
                _variantLeafCounts[variant] = _treeLeaves.Count;
                _leaves.AddRange(_treeLeaves);
            }

            _leafBuffer?.Release();
            _leafBuffer = null;
            if (_leaves.Count > 0)
            {
                _leafBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _leaves.Count, ArborLeaf.Stride);
                _leafBuffer.SetData(_leaves);
            }

            if (_segments.Count == 0) return;

            _segmentBuffer?.Release();
            _vertexBuffer?.Release();
            _segmentBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _segments.Count,
                ArborSegment.Stride);
            _vertexBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _segments.Count * key.Sides * 2,
                VertexStride);
            _segmentBuffer.SetData(_segments);

            _compute.SetBuffer(_buildKernel, SegmentsId, _segmentBuffer);
            _compute.SetBuffer(_buildKernel, VerticesId, _vertexBuffer);
            _compute.SetInt(SegmentCountId, _segments.Count);
            _compute.SetInt(SidesId, key.Sides);
            _compute.Dispatch(_buildKernel, Mathf.CeilToInt(_segments.Count / (float)ThreadGroupSize), 1, 1);

            // How far a tree reaches from its root at scale 1, for the culling bounds (leaves stick out a little).
            var reach = 1f;
            foreach (var segment in _segments)
                reach = Mathf.Max(reach, segment.Start.magnitude, segment.End.magnitude + segment.EndRadius);

            _treeExtent = reach * 1.2f;

            // Instance counts are per variant, so draws are rewritten for the new variants.
            _layoutBuilt = false;
        }

        private void BuildLayout(LayoutKey key, int variants)
        {
            _layoutBuilt = true;
            _builtLayout = key;
            LayoutVersion++;

            var random = new Random(key.Seed);
            var settings = key.Settings;
            // In a ring of forest the loop runs down the middle of the ring.
            if (settings.InnerRadius > 0f)
                ArborLayout.BuildPath(_path.Spline, (settings.InnerRadius + settings.AreaRadius) * 0.5f, random,
                    (settings.AreaRadius - settings.InnerRadius) * 0.2f);
            else
                ArborLayout.BuildPath(_path.Spline, AreaRadius * PathRadiusRatio, random);

            ArborLayout.PlaceTrees(_path.Spline, new ArborLayout.Settings(settings.Count, variants,
                settings.AreaRadius, settings.Spacing, settings.Clearance, settings.MinScale, settings.MaxScale,
                settings.InnerRadius, settings.Band), random, _placements);

            // Instances are grouped by variant so each draw reads one contiguous range.
            _variantInstanceCounts = new int[variants];
            var instances = new Instance[_placements.Count];
            var instanceOffsets = new int[variants];
            foreach (var placement in _placements)
                _variantInstanceCounts[placement.Variant]++;

            for (var variant = 1; variant < variants; variant++)
                instanceOffsets[variant] = instanceOffsets[variant - 1] + _variantInstanceCounts[variant - 1];

            var cursors = (int[])instanceOffsets.Clone();
            _instanceBounds = new Bounds[instances.Length];
            foreach (var placement in _placements)
            {
                var scale = placement.Scale;
                var matrix = Matrix4x4.TRS(placement.Position, Quaternion.Euler(0f, placement.YawDegrees, 0f),
                    new Vector3(scale, scale * key.HeightScale, scale));
                var index = cursors[placement.Variant]++;
                instances[index] = new Instance(matrix, placement.Tint);
                var reach = _treeExtent * scale;
                _instanceBounds[index] = new Bounds(placement.Position + Vector3.up * reach * 0.5f,
                    new Vector3(reach * 2f, reach, reach * 2f));
            }

            _instanceBuffer?.Release();
            _instanceBuffer = null;
            _visibleBuffer?.Release();
            _visibleBuffer = null;
            _instanceOffsets = instanceOffsets;
            if (instances.Length == 0) return;

            _instanceBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, instances.Length, InstanceStride);
            _instanceBuffer.SetData(instances);
            _visible = new uint[instances.Length];
            for (var i = 0; i < _visible.Length; i++)
                _visible[i] = (uint)i;

            _visibleBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, instances.Length, sizeof(uint));
            _visibleBuffer.SetData(_visible);
            WriteDraws(instanceOffsets);
        }
    }
}
