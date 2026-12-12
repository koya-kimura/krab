using System.Collections.Generic;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest;
using UnityEngine;
using UnityEngine.Splines;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna
{
    // Building: the species' meshes once, the path and trunks from the forest's layout, and the animals along it.
    public sealed partial class ArborFauna
    {
        // Every part of every species becomes triangles once, in one dispatch.
        private void BuildMeshes()
        {
            var species = ArborSpecies.All;
            var parts = new List<ArborSpecies.Part>();
            var motions = new ArborSpecies.Motion[species.Count];
            _vertexOffsets = new int[species.Count + 1];
            _properties = new MaterialPropertyBlock[species.Count];
            for (var i = 0; i < species.Count; i++)
            {
                _vertexOffsets[i] = parts.Count * VerticesPerPart;
                parts.AddRange(species[i].Parts);
                motions[i] = species[i].Motion;
                _properties[i] = new MaterialPropertyBlock();
            }

            _vertexOffsets[species.Count] = parts.Count * VerticesPerPart;

            using var partBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, parts.Count,
                ArborSpecies.Part.Stride);
            partBuffer.SetData(parts);
            // Built again after a script reload in Play: let go of whatever is left first.
            _vertexBuffer?.Release();
            _motionBuffer?.Release();
            _vertexBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, parts.Count * VerticesPerPart,
                VertexStride);
            _motionBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, motions.Length,
                ArborSpecies.Motion.Stride);
            _motionBuffer.SetData(motions);

            _compute.SetBuffer(_buildKernel, PartsId, partBuffer);
            _compute.SetBuffer(_buildKernel, VerticesId, _vertexBuffer);
            _compute.SetInt(PartCountId, parts.Count);
            _compute.Dispatch(_buildKernel, Mathf.CeilToInt(parts.Count / (float)ThreadGroupSize), 1, 1);
        }

        private void RefreshLayout()
        {
            var spline = _forest.Path ? _forest.Path.Spline : null;
            if (spline == null || spline.Count < 2 || _forest.TreeCount == 0) return;

            _layoutVersion = _forest.LayoutVersion;

            var points = new Vector2[PathPointCount];
            for (var i = 0; i < PathPointCount; i++)
            {
                var position = (Vector3)spline.EvaluatePosition(i / (float)PathPointCount);
                points[i] = new Vector2(position.x, position.z);
            }

            _pathBuffer ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, PathPointCount, 8);
            _pathBuffer.SetData(points);

            // Trunks to walk around: position and radius with a little room.
            var placements = _forest.Placements;
            var trees = new Vector4[Mathf.Max(1, placements.Count)];
            for (var i = 0; i < placements.Count; i++)
            {
                var placement = placements[i];
                trees[i] = new Vector4(placement.Position.x, placement.Position.z, 0.4f + 0.6f * placement.Scale, 0f);
            }

            _treeCount = placements.Count;
            _treeBuffer?.Release();
            _treeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, trees.Length, 16);
            _treeBuffer.SetData(trees);

            // A new layout moves the path, so the animals are scattered along it again.
            _builtCountScale = -1f;
        }

        // Scatters each species along the path: fewer of the big ones (ArborSpecies.Count), times Count Scale.
        private void SpawnAgents()
        {
            if (_pathBuffer == null) return;

            _builtCountScale = _countScale.Get();
            var species = ArborSpecies.All;
            var spline = _forest.Path.Spline;
            var random = new Random(1234);
            var agents = new List<Agent>();
            _agentOffsets = new int[species.Count];
            _agentCounts = new int[species.Count];
            for (var s = 0; s < species.Count; s++)
            {
                _agentOffsets[s] = agents.Count;
                var count = Mathf.RoundToInt(species[s].Count * _builtCountScale);
                _agentCounts[s] = count;
                var motion = species[s].Motion;
                for (var i = 0; i < count; i++)
                {
                    var along = (Vector3)spline.EvaluatePosition((float)random.NextDouble());
                    var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    var distance = (float)random.NextDouble() * _roam.Get();
                    var position = along + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                    if (motion.Gait == ArborSpecies.Fly)
                        position.y = Mathf.Lerp(motion.AltitudeMin, motion.AltitudeMax, (float)random.NextDouble());

                    // Squaring the draw makes most individuals small and a few big.
                    var sizeDraw = (float)random.NextDouble();
                    var size = Mathf.Lerp(species[s].SizeMin, species[s].SizeMax, sizeDraw * sizeDraw);
                    agents.Add(new Agent(position, (float)random.NextDouble() * Mathf.PI * 2f, s, size,
                        (float)random.NextDouble(),
                        0.85f + (float)random.NextDouble() * 0.3f, (float)random.NextDouble() * 3f));
                }
            }

            _agentCount = agents.Count;
            _agentBuffer?.Release();
            _agentBuffer = null;
            if (_agentCount == 0) return;

            _agentBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _agentCount, AgentStride);
            _agentBuffer.SetData(agents);
        }
    }
}
