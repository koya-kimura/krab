using System;
using System.Collections.Generic;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna
{
    // Copies of the animals standing still anywhere, turned any way (WorldArrangement).
    public sealed partial class ArborFauna
    {
        private static readonly int AgentTurnsId = Shader.PropertyToID("_AgentTurns");
        private static readonly int AgentTurnedId = Shader.PropertyToID("_AgentTurned");
        private static readonly int IdOffsetId = Shader.PropertyToID("_IdOffset");
        private static readonly int LookId = Shader.PropertyToID("_ArrangementLook");
        private static readonly int LensId = Shader.PropertyToID("_ArrangementLens");

        public static int SpeciesCount => ArborSpecies.All.Count;

        /// <summary>
        /// Animals drawn with the herds' shapes and shader at any place and turn, set again each frame, standing
        /// still. Ids from the given base (base + index + 1).
        /// </summary>
        public sealed class Copies : IDisposable
        {
            private readonly ArborFauna _fauna;
            private readonly List<(int Species, Agent Agent, Vector4 Turn)> _animals = new();
            private readonly List<Agent> _agents = new();
            private readonly List<Vector4> _turns = new();
            private readonly MaterialPropertyBlock[] _properties;
            private readonly int[] _offsets;
            private readonly int[] _counts;
            private readonly int _idBase;
            private GraphicsBuffer _agentBuffer;
            private GraphicsBuffer _turnBuffer;

            public Copies(ArborFauna fauna, int idBase)
            {
                _fauna = fauna;
                _idBase = idBase;
                var species = SpeciesCount;
                _offsets = new int[species];
                _counts = new int[species];
                _properties = new MaterialPropertyBlock[species];
                for (var i = 0; i < species; i++)
                    _properties[i] = new MaterialPropertyBlock();
            }

            /// <summary>How they are lit and shown (WorldOverlay.hlsl): the camera's light's share, how far faded.</summary>
            public Vector4 Look { get; set; }

            /// <summary>The held lens's share (WorldOverlay.hlsl): 1 held, 0 the camera's own.</summary>
            public float Lens { get; set; }

            public void Clear() => _animals.Clear();

            /// <param name="species">Which animal (wrapped to <see cref="SpeciesCount"/>).</param>
            /// <param name="feet">Where it stands.</param>
            /// <param name="turn">Its whole turn (it faces +Z unturned).</param>
            /// <param name="size">Its size (the herds' range is about 0.6 to 2.6).</param>
            public void Add(int species, Vector3 feet, Quaternion turn, float size, float seed, float tint)
            {
                var index = Mathf.Abs(species) % SpeciesCount;
                _animals.Add((index, new Agent(feet, 0f, index, size, seed, tint, 0f),
                    new Vector4(turn.x, turn.y, turn.z, turn.w)));
            }

            public void Draw(Camera camera, int layer, Bounds bounds)
            {
                if (!Upload()) return;

                for (var s = 0; s < _counts.Length; s++)
                {
                    if (_counts[s] == 0) continue;

                    var renderParams = new RenderParams(_fauna._material)
                    {
                        camera = camera, layer = layer, worldBounds = bounds, matProps = _properties[s]
                    };
                    Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles,
                        _fauna._vertexOffsets[s + 1] - _fauna._vertexOffsets[s], _counts[s]);
                }
            }

            public void DrawIds(RasterCommandBuffer commands)
            {
                if (_agents.Count == 0 || !_fauna._material) return;

                var pass = _fauna._material.FindPass("ArborFaunaId");
                for (var s = 0; s < _counts.Length; s++)
                {
                    if (_counts[s] == 0) continue;

                    commands.DrawProcedural(Matrix4x4.identity, _fauna._material, pass, MeshTopology.Triangles,
                        _fauna._vertexOffsets[s + 1] - _fauna._vertexOffsets[s], _counts[s], _properties[s]);
                }
            }

            public void Dispose()
            {
                _agentBuffer?.Release();
                _turnBuffer?.Release();
            }

            // Grouped by species, so each draw reads one range.
            private bool Upload()
            {
                var fauna = _fauna;
                _agents.Clear();
                _turns.Clear();
                if (_animals.Count == 0 || !fauna._material || fauna._vertexBuffer == null) return false;

                for (var s = 0; s < _counts.Length; s++)
                {
                    _offsets[s] = _agents.Count;
                    foreach (var (species, agent, turn) in _animals)
                    {
                        if (species != s) continue;

                        _agents.Add(agent);
                        _turns.Add(turn);
                    }

                    _counts[s] = _agents.Count - _offsets[s];
                }

                Ensure(ref _agentBuffer, _agents.Count, AgentStride);
                Ensure(ref _turnBuffer, _turns.Count, sizeof(float) * 4);
                _agentBuffer.SetData(_agents);
                _turnBuffer.SetData(_turns);

                var all = ArborSpecies.All;
                for (var s = 0; s < _counts.Length; s++)
                {
                    var properties = _properties[s];
                    properties.SetBuffer(VerticesId, fauna._vertexBuffer);
                    properties.SetBuffer(AgentsId, _agentBuffer);
                    properties.SetBuffer(MotionsId, fauna._motionBuffer);
                    properties.SetBuffer(AgentTurnsId, _turnBuffer);
                    properties.SetFloat(AgentTurnedId, 1f);
                    properties.SetInt(IdOffsetId, _idBase);
                    properties.SetVector(LookId, Look);
                    properties.SetVector(LensId, new Vector4(Lens, 0f, 0f, 0f));
                    properties.SetInt(VertexOffsetId, fauna._vertexOffsets[s]);
                    properties.SetInt(AgentOffsetId, _offsets[s]);
                    properties.SetColor(ColorId, all[s].Color);
                    properties.SetVector(FaunaParamsId, new Vector4(1f, 0f, 0f, 0f));
                }

                return true;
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
