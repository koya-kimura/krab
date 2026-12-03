using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnitySimpleContainer;
using Random = System.Random;

namespace Krab.Labs.Arbor
{
    /// <summary>
    /// Grows one L-system tree. The CPU rewrites the grammar and walks it into segments; a compute shader turns the
    /// grown part into tube vertices every frame and writes the vertex count for an indirect draw on this camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Arbor")]
    public sealed partial class ArborTree : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Labs/ArborTube";
        private const string MidiPrefix = "Labs.Arbor.";
        private const int MaxSymbols = 4_000_000;
        private const int MaxSegments = 300_000;
        private const int MinSides = 3;
        private const int MaxSides = 16;
        private const int ThreadGroupSize = 64;
        private const int VertexStride = 24;
        private const float FallbackBeatsPerSecond = 2f;

        private static readonly int SegmentsId = Shader.PropertyToID("_Segments");
        private static readonly int VerticesId = Shader.PropertyToID("_Vertices");
        private static readonly int ArgsId = Shader.PropertyToID("_Args");
        private static readonly int SegmentCountId = Shader.PropertyToID("_SegmentCount");
        private static readonly int SidesId = Shader.PropertyToID("_Sides");
        private static readonly int GrowthId = Shader.PropertyToID("_Growth");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        // Referenced so player builds include them.
        [SerializeField] private Shader _shader;
        [SerializeField] private ComputeShader _compute;

        private readonly PrefsInt _preset = new("Arbor Preset", 0);
        private readonly PrefsInt _iterations = new("Arbor Iterations", 7);
        private readonly PrefsInt _seed = new("Arbor Seed", 1);
        private readonly PrefsFloat _angle = new("Arbor Angle", 22.5f);
        private readonly PrefsFloat _angleJitter = new("Arbor Angle Jitter", 0.15f);
        private readonly PrefsFloat _twist = new("Arbor Twist", 0.2f);
        private readonly PrefsFloat _stepLength = new("Arbor Step Length", 1f);
        private readonly PrefsFloat _baseRadius = new("Arbor Base Radius", 0.3f);
        private readonly PrefsFloat _widthDecay = new("Arbor Width Decay", 0.7f);
        private readonly PrefsFloat _tipScale = new("Arbor Tip Scale", 0.25f);
        private readonly PrefsFloat _tropism = new("Arbor Tropism", 0f);
        private readonly PrefsInt _sides = new("Arbor Sides", 8);
        private readonly PrefsFloat _growBeats = new("Arbor Grow Beats", 32f);
        private readonly PrefsFloat _holdBeats = new("Arbor Hold Beats", 16f);
        private readonly PrefsBool _loop = new("Arbor Loop", true);
        private readonly PrefsBool _reseedOnRegrow = new("Arbor Reseed On Regrow", true);
        private readonly PrefsColor _color = new("Arbor Color", new Color(0.85f, 0.8f, 0.72f));

        private readonly List<ArborSegment> _segments = new();
        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private GraphicsBuffer _segmentBuffer;
        private GraphicsBuffer _vertexBuffer;
        private GraphicsBuffer _argsBuffer;
        private int _resetKernel;
        private int _buildKernel;
        private BuildKey _builtKey;
        private bool _built;
        private int _builtSides;
        private double _cycleStartBeat;
        private float _growth;
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborTree)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            if (!_compute)
            {
                Debug.LogError($"{nameof(ArborTree)} requires a {nameof(ComputeShader)}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _resetKernel = _compute.FindKernel("ResetArgs");
            _buildKernel = _compute.FindKernel("BuildTubes");
            _argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
                GraphicsBuffer.IndirectDrawArgs.size);
            _cycleStartBeat = CurrentBeat();
            RegisterMidi();
        }

        private void Update()
        {
            UpdateGrowth();

            var key = CurrentKey();
            if (!_built || !key.Equals(_builtKey)) Rebuild(key);

            if (_segments.Count == 0) return;

            var sides = _builtSides;
            _compute.SetBuffer(_resetKernel, ArgsId, _argsBuffer);
            _compute.SetBuffer(_buildKernel, SegmentsId, _segmentBuffer);
            _compute.SetBuffer(_buildKernel, VerticesId, _vertexBuffer);
            _compute.SetBuffer(_buildKernel, ArgsId, _argsBuffer);
            _compute.SetInt(SegmentCountId, _segments.Count);
            _compute.SetInt(SidesId, sides);
            _compute.SetFloat(GrowthId, _growth);
            _compute.Dispatch(_resetKernel, 1, 1, 1);
            _compute.Dispatch(_buildKernel, Mathf.CeilToInt(_segments.Count / (float)ThreadGroupSize), 1, 1);

            _material.SetBuffer(VerticesId, _vertexBuffer);
            _material.SetInteger(SidesId, sides);
            _material.SetColor(ColorId, _color.Get());

            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = Bounds
            };
            Graphics.RenderPrimitivesIndirect(renderParams, MeshTopology.Triangles, _argsBuffer);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            _segmentBuffer?.Release();
            _vertexBuffer?.Release();
            _argsBuffer?.Release();
            Destroy(_material);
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

        /// <summary>Bounds of the fully grown tree, in world space.</summary>
        public Bounds Bounds { get; private set; } = new(Vector3.zero, Vector3.one);

        public int SegmentCount => _segments.Count;

        public float Growth => _growth;

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] IMidiBindingUi midiUi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        /// <summary>Starts growing again from the root; with Reseed On Regrow the next tree differs.</summary>
        public void Regrow()
        {
            _cycleStartBeat = CurrentBeat();
            if (_reseedOnRegrow.Get()) _seed.Set(_seed.Get() + 1);
        }

        // Grows over Grow Beats with an ease-out, holds for Hold Beats, then regrows when Loop is on.
        private void UpdateGrowth()
        {
            var beat = CurrentBeat();
            if (beat < _cycleStartBeat) _cycleStartBeat = beat;

            var growBeats = _growBeats.Get();
            if (growBeats <= 0f)
            {
                _growth = 1f;
                return;
            }

            var elapsed = beat - _cycleStartBeat;
            if (_loop.Get() && elapsed >= growBeats + Mathf.Max(0f, _holdBeats.Get()))
            {
                Regrow();
                elapsed = 0.0;
            }

            var progress = Mathf.Clamp01((float)(elapsed / growBeats));
            _growth = 1f - (1f - progress) * (1f - progress);
        }

        private BuildKey CurrentKey()
        {
            var settings = new ArborTurtle.Settings(_angle.Get(), _angleJitter.Get(), _twist.Get(), _stepLength.Get(),
                _baseRadius.Get(), _widthDecay.Get(), _tipScale.Get(), _tropism.Get());
            return new BuildKey(Mathf.Clamp(_preset.Get(), 0, ArborPresets.All.Count - 1),
                Mathf.Max(0, _iterations.Get()), _seed.Get(), Mathf.Clamp(_sides.Get(), MinSides, MaxSides),
                settings);
        }

        private void Rebuild(BuildKey key)
        {
            _built = true;
            _builtKey = key;
            _builtSides = key.Sides;

            var random = new Random(key.Seed);
            var symbols = ArborPresets.All[key.Preset].Expand(key.Iterations, random, MaxSymbols);
            ArborTurtle.Interpret(symbols, key.Settings, random, _segments, MaxSegments);
            if (_segments.Count == 0) return;

            EnsureBuffers(_segments.Count, key.Sides);
            _segmentBuffer.SetData(_segments);
            Bounds = CalculateBounds(_segments);
        }

        private void EnsureBuffers(int segmentCount, int sides)
        {
            if (_segmentBuffer == null || _segmentBuffer.count < segmentCount)
            {
                _segmentBuffer?.Release();
                _segmentBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, segmentCount,
                    ArborSegment.Stride);
            }

            var vertexCount = segmentCount * sides * 2;
            if (_vertexBuffer != null && _vertexBuffer.count >= vertexCount) return;

            _vertexBuffer?.Release();
            _vertexBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, vertexCount, VertexStride);
        }

        // The tree is drawn at the world origin: this component sits on the camera, which moves around it.
        private static Bounds CalculateBounds(List<ArborSegment> segments)
        {
            var bounds = new Bounds(segments[0].Start, Vector3.zero);
            foreach (var segment in segments)
            {
                bounds.Encapsulate(segment.Start);
                bounds.Encapsulate(segment.End);
            }

            bounds.Expand(segments[0].StartRadius * 2f);
            return bounds;
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private readonly struct BuildKey : IEquatable<BuildKey>
        {
            public BuildKey(int preset, int iterations, int seed, int sides, ArborTurtle.Settings settings)
            {
                Preset = preset;
                Iterations = iterations;
                Seed = seed;
                Sides = sides;
                Settings = settings;
            }

            public int Preset { get; }

            public int Iterations { get; }

            public int Seed { get; }

            public int Sides { get; }

            public ArborTurtle.Settings Settings { get; }

            public bool Equals(BuildKey other)
            {
                return Preset == other.Preset && Iterations == other.Iterations && Seed == other.Seed &&
                       Sides == other.Sides && Settings.Equals(other.Settings);
            }

            public override bool Equals(object obj) => obj is BuildKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Preset, Iterations, Seed, Sides, Settings);
        }
    }
}
