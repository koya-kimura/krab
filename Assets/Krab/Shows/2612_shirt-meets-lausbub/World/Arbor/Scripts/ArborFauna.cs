using System.Collections.Generic;
using System.Runtime.InteropServices;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;
using UnitySimpleContainer;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Animals made of primitive ellipsoids (<see cref="ArborSpecies"/>) roaming the forest near the camera's path.
    /// A compute shader builds the meshes once and moves the herds every frame; each species is one instanced
    /// procedural draw whose vertex shader swings legs, head, tail and wings by the gait.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Fauna")]
    public sealed class ArborFauna : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborFauna";
        private const string MidiPrefix = "World.Arbor.";
        private const int VerticesPerPart = 6 * 4 * 6;
        private const int VertexStride = 48;
        private const int AgentStride = 64;
        private const int PathPointCount = 64;
        private const int ThreadGroupSize = 64;
        private const float BoundsSize = 100000f;
        private const float MaxDeltaTime = 0.1f;

        private static readonly int PartsId = Shader.PropertyToID("_Parts");
        private static readonly int VerticesId = Shader.PropertyToID("_Vertices");
        private static readonly int PartCountId = Shader.PropertyToID("_PartCount");
        private static readonly int AgentsId = Shader.PropertyToID("_Agents");
        private static readonly int MotionsId = Shader.PropertyToID("_Motions");
        private static readonly int TreesId = Shader.PropertyToID("_Trees");
        private static readonly int PathPointsId = Shader.PropertyToID("_PathPoints");
        private static readonly int AgentCountId = Shader.PropertyToID("_AgentCount");
        private static readonly int TreeCountId = Shader.PropertyToID("_TreeCount");
        private static readonly int PathPointCountId = Shader.PropertyToID("_PathPointCount");
        private static readonly int DeltaTimeId = Shader.PropertyToID("_DeltaTime");
        private static readonly int FrameId = Shader.PropertyToID("_Frame");
        private static readonly int RoamId = Shader.PropertyToID("_Roam");
        private static readonly int VertexOffsetId = Shader.PropertyToID("_VertexOffset");
        private static readonly int AgentOffsetId = Shader.PropertyToID("_AgentOffset");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int FaunaParamsId = Shader.PropertyToID("_FaunaParams");

        // Referenced so player builds include them.
        [SerializeField] private Shader _shader;
        [SerializeField] private ComputeShader _compute;
        [SerializeField] private ArborForest _forest;

        private readonly PrefsBool _on = new("Arbor Fauna", true);
        private readonly PrefsFloat _countScale = new("Arbor Fauna Count Scale", 1f);
        private readonly PrefsFloat _size = new("Arbor Fauna Size", 1f);
        private readonly PrefsFloat _speed = new("Arbor Fauna Speed", 1f);
        private readonly PrefsFloat _roam = new("Arbor Fauna Roam", 18f);

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private MaterialPropertyBlock[] _properties;
        private GraphicsBuffer _vertexBuffer;
        private GraphicsBuffer _motionBuffer;
        private GraphicsBuffer _agentBuffer;
        private GraphicsBuffer _treeBuffer;
        private GraphicsBuffer _pathBuffer;
        private int _buildKernel;
        private int _simulateKernel;
        private int[] _vertexOffsets;
        private int[] _agentOffsets;
        private int[] _agentCounts;
        private int _agentCount;
        private int _treeCount;
        private int _layoutVersion = -1;
        private float _builtCountScale = -1f;
        private uint _frame;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (!_forest) _forest = GetComponent<ArborForest>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader || !_compute || !_forest)
            {
                Debug.LogError($"{nameof(ArborFauna)} needs its shader, compute shader and {nameof(ArborForest)}.",
                    this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _buildKernel = _compute.FindKernel("BuildParts");
            _simulateKernel = _compute.FindKernel("Simulate");
            BuildMeshes();
            RegisterMidi();
        }

        private void Update()
        {
            if (!_material || !_on.Get()) return;

            // The path and trees exist only after the forest has laid them out.
            if (_layoutVersion != _forest.LayoutVersion || _forest.Path == null) RefreshLayout();
            if (_layoutVersion < 0 || _pathBuffer == null) return;

            if (!Mathf.Approximately(_builtCountScale, _countScale.Get())) SpawnAgents();

            Simulate(Mathf.Min(Time.deltaTime, MaxDeltaTime));
            Draw();
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Destroy(_material);
            _vertexBuffer?.Release();
            _motionBuffer?.Release();
            _agentBuffer?.Release();
            _treeBuffer?.Release();
            _pathBuffer?.Release();
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public ComputeShader Compute
        {
            get => _compute;
            set => _compute = value;
        }

        public ArborForest Forest
        {
            get => _forest;
            set => _forest = value;
        }

        /// <summary>The animals on the GPU (16 floats each: position at 0-2, size at 12, species at 13); null before
        /// they are placed.</summary>
        public GraphicsBuffer AgentBuffer => _agentBuffer;

        /// <summary>How many animals there are; 0 before they are placed.</summary>
        public int AgentCount => _agentBuffer == null ? 0 : _agentCount;

        /// <summary>
        /// Draws every shown animal's index + 1 (in 1/65535 steps) with the camera's depth, into the bound target.
        /// For ArborCutoutShutter, inside the camera's render graph after the opaques. False when nothing is shown.
        /// </summary>
        public bool DrawIds(RasterCommandBuffer commands)
        {
            if (!_material || !_on.Get() || _agentBuffer == null) return false;

            var pass = _material.FindPass("ArborFaunaId");
            for (var s = 0; s < _properties.Length; s++)
            {
                if (_agentCounts[s] == 0) continue;

                // The blocks were filled by this frame's Draw, before the camera rendered.
                commands.DrawProcedural(Matrix4x4.identity, _material, pass, MeshTopology.Triangles,
                    _vertexOffsets[s + 1] - _vertexOffsets[s], _agentCounts[s], _properties[s]);
            }

            return true;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Row(_on.CreateElement("Animals"), MidiButton("Fauna", "Animals On / Off")),
                UI.Label(StatusText),
                _countScale.CreateSlider("Count Scale", 0f, 3f),
                _size.CreateSlider("Size", 0.3f, 4f),
                _speed.CreateSlider("Speed", 0f, 4f),
                _roam.CreateSlider("Roam (distance from path)", 3f, 60f),
                UI.Button("Scatter Again", SpawnAgents));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private string StatusText()
        {
            if (_agentCounts == null) return "Not built";

            var species = ArborSpecies.All;
            var parts = new List<string>();
            for (var i = 0; i < species.Count; i++)
                parts.Add($"{species[i].Name} {_agentCounts[i]}");

            return string.Join(", ", parts);
        }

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

        private void Simulate(float deltaTime)
        {
            if (_agentBuffer == null) return;

            _compute.SetBuffer(_simulateKernel, AgentsId, _agentBuffer);
            _compute.SetBuffer(_simulateKernel, MotionsId, _motionBuffer);
            _compute.SetBuffer(_simulateKernel, TreesId, _treeBuffer);
            _compute.SetBuffer(_simulateKernel, PathPointsId, _pathBuffer);
            _compute.SetInt(AgentCountId, _agentCount);
            _compute.SetInt(TreeCountId, _treeCount);
            _compute.SetInt(PathPointCountId, PathPointCount);
            _compute.SetFloat(DeltaTimeId, deltaTime);
            _compute.SetInt(FrameId, (int)_frame++);
            _compute.SetVector(RoamId, new Vector4(_roam.Get(), _speed.Get(), _size.Get(), 0f));
            _compute.Dispatch(_simulateKernel, Mathf.CeilToInt(_agentCount / (float)ThreadGroupSize), 1, 1);
        }

        private void Draw()
        {
            if (_agentBuffer == null) return;

            var species = ArborSpecies.All;
            for (var s = 0; s < species.Count; s++)
            {
                if (_agentCounts[s] == 0) continue;

                var properties = _properties[s];
                properties.SetBuffer(VerticesId, _vertexBuffer);
                properties.SetBuffer(AgentsId, _agentBuffer);
                properties.SetBuffer(MotionsId, _motionBuffer);
                properties.SetInt(VertexOffsetId, _vertexOffsets[s]);
                properties.SetInt(AgentOffsetId, _agentOffsets[s]);
                properties.SetColor(ColorId, species[s].Color);
                properties.SetVector(FaunaParamsId, new Vector4(_size.Get(), 0f, 0f, 0f));

                var renderParams = new RenderParams(_material)
                {
                    camera = _camera,
                    layer = gameObject.layer,
                    worldBounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize),
                    matProps = properties
                };
                Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles,
                    _vertexOffsets[s + 1] - _vertexOffsets[s], _agentCounts[s]);
            }
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            const string id = MidiPrefix + "Fauna";
            var pressed = new Param<bool>(false);

            // A press flips the setting, so the pad never disagrees with the checkbox.
            pressed.Changed += value =>
            {
                if (value) _on.Set(!_on.Get());
            };
            _midiBindings.RegisterOneShot(id, pressed);
            _midiActionIds.Add(id);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }

        /// <summary>One animal. GPU layout: 64 bytes, matches <c>Agent</c> in ArborFauna.compute.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct Agent
        {
            public readonly Vector3 Position;
            public readonly float Heading;
            public readonly float Speed;
            public readonly float Phase;
            public readonly float Graze;
            public readonly float Timer;
            public readonly float TargetHeading;
            public readonly float TargetSpeed;
            public readonly float TargetGraze;
            public readonly float TargetAltitude;
            public readonly float Scale;
            public readonly float Species;
            public readonly float Seed;
            public readonly float Tint;

            public Agent(Vector3 position, float heading, int species, float scale, float seed, float tint,
                float timer)
            {
                Position = position;
                Heading = heading;
                Speed = 0f;
                Phase = seed * Mathf.PI * 2f;
                Graze = 0f;
                Timer = timer;
                TargetHeading = heading;
                TargetSpeed = 0f;
                TargetGraze = 0f;
                TargetAltitude = position.y;
                Scale = scale;
                Species = species;
                Seed = seed;
                Tint = tint;
            }
        }
    }
}
