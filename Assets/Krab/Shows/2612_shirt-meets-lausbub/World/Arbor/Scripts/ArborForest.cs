using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;
using UnitySimpleContainer;
using Random = System.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// A forest of L-system trees. A few tree variants are grown on the CPU and turned into tube vertices by a
    /// compute shader once; every variant is then drawn with indirect, instanced calls per frame (one for branches,
    /// one for leaf quads). The forest also lays out the camera path and keeps trees off it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    [UiTarget("World", "Arbor Forest")]
    public sealed partial class ArborForest : MonoBehaviour, IUiTarget, IArborStage
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborTube";
        private const string LeafShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborLeaf";
        private const string MidiPrefix = "World.Arbor.";
        private const int MaxSymbols = 2_000_000;
        private const int MaxSegmentsPerTree = 100_000;
        private const int MaxLeavesPerTree = 200_000;
        private const int MaxLeavesPerTip = 32;
        private const int MinSides = 3;
        private const int MaxSides = 12;
        private const int MaxVariants = 16;
        private const int MaxTrees = 8000;
        private const int ThreadGroupSize = 64;
        private const int VertexStride = 24;
        private const int InstanceStride = 80;
        private const int ArgsPerDraw = 4;
        private const float PathRadiusRatio = 0.55f;
        private const float BoundsHeight = 400f;

        private static readonly int SegmentsId = Shader.PropertyToID("_Segments");
        private static readonly int VerticesId = Shader.PropertyToID("_Vertices");
        private static readonly int InstancesId = Shader.PropertyToID("_Instances");
        private static readonly int SegmentCountId = Shader.PropertyToID("_SegmentCount");
        private static readonly int SidesId = Shader.PropertyToID("_Sides");
        private static readonly int SegmentOffsetId = Shader.PropertyToID("_SegmentOffset");
        private static readonly int InstanceOffsetId = Shader.PropertyToID("_InstanceOffset");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int ForestRingId = Shader.PropertyToID("_ArborForestRing");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int LeavesId = Shader.PropertyToID("_Leaves");
        private static readonly int LeafOffsetId = Shader.PropertyToID("_LeafOffset");
        private static readonly int LeafShapeId = Shader.PropertyToID("_LeafShape");
        private static readonly int LeafLookId = Shader.PropertyToID("_LeafLook");

        // Referenced so player builds include them.
        [SerializeField] private Shader _shader;
        [SerializeField] private Shader _leafShader;
        [SerializeField] private ComputeShader _compute;
        [SerializeField] private SplineContainer _path;

        private readonly PrefsInt _preset = new("Arbor Preset", 0);
        private readonly PrefsInt _iterations = new("Arbor Iterations", 6);
        private readonly PrefsInt _seed = new("Arbor Seed", 1);
        private readonly PrefsFloat _angle = new("Arbor Angle", 22.5f);
        private readonly PrefsFloat _spread = new("Arbor Spread", 1.4f);
        private readonly PrefsFloat _angleJitter = new("Arbor Angle Jitter", 0.15f);
        private readonly PrefsFloat _twist = new("Arbor Twist", 0.2f);
        private readonly PrefsFloat _stepLength = new("Arbor Step Length", 1f);
        private readonly PrefsFloat _lengthDecay = new("Arbor Length Decay", 0.8f);
        private readonly PrefsFloat _baseRadius = new("Arbor Base Radius", 0.3f);
        private readonly PrefsFloat _widthDecay = new("Arbor Width Decay", 0.7f);
        private readonly PrefsFloat _tipScale = new("Arbor Tip Scale", 0.25f);
        private readonly PrefsFloat _tropism = new("Arbor Tropism", 0f);
        private readonly PrefsInt _sides = new("Arbor Sides", 6);
        private readonly PrefsInt _variants = new("Arbor Variants", 6);
        private readonly PrefsInt _treeCount = new("Arbor Tree Count", 160);
        private readonly PrefsFloat _areaRadius = new("Arbor Area Radius", 110f);
        private readonly PrefsFloat _innerRadius = new("Arbor Inner Radius", 0f);
        private readonly PrefsFloat _pathBand = new("Arbor Path Band", 0f);
        private readonly PrefsFloat _cullDistance = new("Arbor Cull Distance", 0f);
        private readonly PrefsFloat _spacing = new("Arbor Spacing", 12f);
        private readonly PrefsFloat _clearance = new("Arbor Path Clearance", 7f);
        private readonly PrefsFloat _minScale = new("Arbor Min Scale", 0.7f);
        private readonly PrefsFloat _maxScale = new("Arbor Max Scale", 1.3f);
        private readonly PrefsFloat _heightScale = new("Arbor Height Scale", 0.75f);
        private readonly PrefsInt _layoutSeed = new("Arbor Layout Seed", 1);
        private readonly PrefsColor _color = new("Arbor Color", new Color(0.34f, 0.3f, 0.23f));
        private readonly PrefsBool _leavesOn = new("Arbor Leaves", true);
        private readonly PrefsInt _leavesPerTip = new("Arbor Leaves Per Tip", 8);
        private readonly PrefsFloat _leafSpread = new("Arbor Leaf Spread", 0.8f);
        private readonly PrefsFloat _leafSize = new("Arbor Leaf Size", 0.12f);
        private readonly PrefsInt _leafShape = new("Arbor Leaf Shape", 0);
        private readonly PrefsFloat _leafOpacity = new("Arbor Leaf Opacity", 0.6f);
        private readonly PrefsFloat _leafTranslucency = new("Arbor Leaf Translucency", 1.5f);
        private readonly PrefsColor _leafColor = new("Arbor Leaf Color", new Color(0.68f, 0.62f, 0.46f));

        private readonly List<ArborSegment> _segments = new();
        private readonly List<ArborSegment> _treeSegments = new();
        private readonly List<ArborLeaf> _leaves = new();
        private readonly List<ArborLeaf> _treeLeaves = new();
        private readonly List<ArborLayout.Placement> _placements = new();
        private readonly List<string> _midiActionIds = new();
        private readonly WorldCulling _culling = new();

        private Camera _camera;
        private GraphicsBuffer _visibleBuffer;
        private uint[] _visible = Array.Empty<uint>();
        private uint[] _args = Array.Empty<uint>();
        private uint[] _leafArgs = Array.Empty<uint>();
        private int[] _instanceOffsets = Array.Empty<int>();
        private Bounds[] _instanceBounds = Array.Empty<Bounds>();
        private float _treeExtent = 1f;
        private int _visibleCount;
        private Material _material;
        private Material _leafMaterial;
        private GraphicsBuffer _segmentBuffer;
        private GraphicsBuffer _vertexBuffer;
        private GraphicsBuffer _instanceBuffer;
        private GraphicsBuffer _argsBuffer;
        private GraphicsBuffer _leafBuffer;
        private GraphicsBuffer _leafArgsBuffer;
        private MaterialPropertyBlock[] _drawProperties = Array.Empty<MaterialPropertyBlock>();
        private int[] _variantSegmentCounts = Array.Empty<int>();
        private int[] _variantSegmentOffsets = Array.Empty<int>();
        private int[] _variantInstanceCounts = Array.Empty<int>();
        private int[] _variantLeafCounts = Array.Empty<int>();
        private int[] _variantLeafOffsets = Array.Empty<int>();
        private int _buildKernel;
        private TreeKey _builtTree;
        private LayoutKey _builtLayout;
        private bool _treesBuilt;
        private bool _layoutBuilt;
        private int _builtSides;
        private long _triangleCount;
        private long _leafTriangleCount;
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
                Debug.LogError($"{nameof(ArborForest)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            if (!_compute || !_path)
            {
                Debug.LogError($"{nameof(ArborForest)} requires a {nameof(ComputeShader)} and a path.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var leafShader = _leafShader ? _leafShader : Shader.Find(LeafShaderName);
            if (leafShader)
                _leafMaterial = new Material(leafShader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(ArborForest)} could not find the shader {LeafShaderName}.", this);

            _buildKernel = _compute.FindKernel("BuildTubes");
            RegisterMidi();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Shader.SetGlobalVector(ForestRingId, Vector4.zero);
        }

        private void Update()
        {
            var tree = CurrentTreeKey();
            var layout = CurrentLayoutKey();
            if (!_treesBuilt || !tree.Equals(_builtTree)) BuildTrees(tree);
            if (!_layoutBuilt || !layout.Equals(_builtLayout)) BuildLayout(layout, tree.Variants);

            Shader.SetGlobalVector(ForestRingId, new Vector4(InnerRadius, AreaRadius, 0f, 0f));
            if (_segments.Count == 0 || _instanceBuffer == null) return;

            _material.SetBuffer(VerticesId, _vertexBuffer);
            _material.SetBuffer(InstancesId, _instanceBuffer);
            _material.SetBuffer(VisibleId, _visibleBuffer);
            _material.SetInteger(SidesId, _builtSides);
            _material.SetColor(ColorId, _color.Get());

            var bounds = new Bounds(Vector3.up * BoundsHeight * 0.5f,
                new Vector3(AreaRadius * 2f + BoundsHeight, BoundsHeight, AreaRadius * 2f + BoundsHeight));
            for (var variant = 0; variant < _variantInstanceCounts.Length; variant++)
            {
                if (_variantInstanceCounts[variant] == 0) continue;

                var renderParams = new RenderParams(_material)
                {
                    camera = _camera,
                    layer = gameObject.layer,
                    worldBounds = bounds,
                    matProps = _drawProperties[variant]
                };
                Graphics.RenderPrimitivesIndirect(renderParams, MeshTopology.Triangles, _argsBuffer, 1, variant);
            }

            DrawLeaves(bounds);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            _segmentBuffer?.Release();
            _vertexBuffer?.Release();
            _instanceBuffer?.Release();
            _visibleBuffer?.Release();
            _argsBuffer?.Release();
            _leafBuffer?.Release();
            _leafArgsBuffer?.Release();
            Destroy(_material);
            Destroy(_leafMaterial);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public Shader LeafShader
        {
            get => _leafShader;
            set => _leafShader = value;
        }

        public ComputeShader Compute
        {
            get => _compute;
            set => _compute = value;
        }

        public SplineContainer Path
        {
            get => _path;
            set => _path = value;
        }

        public float AreaRadius => Mathf.Max(1f, _areaRadius.Get());

        /// <summary>The city's edge: no trees, grass or path inside it. 0 for a full disc of forest.</summary>
        public float InnerRadius => Mathf.Clamp(_innerRadius.Get(), 0f, AreaRadius);

        /// <summary>Trees drawn last frame after culling, of <see cref="TreeCount"/>.</summary>
        public int VisibleTreeCount => _visibleCount;

        public int TreeCount => _placements.Count;

        public IReadOnlyList<ArborLayout.Placement> Placements => _placements;

        /// <summary>Goes up each time the trees and path are laid out again.</summary>
        public int LayoutVersion { get; private set; }

        public long TriangleCount => _triangleCount;

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private TreeKey CurrentTreeKey()
        {
            var settings = new ArborTurtle.Settings(_angle.Get(), _spread.Get(), _angleJitter.Get(), _twist.Get(),
                _stepLength.Get(), _lengthDecay.Get(), _baseRadius.Get(), _widthDecay.Get(), _tipScale.Get(), _tropism.Get(),
                Mathf.Clamp(_leavesPerTip.Get(), 0, MaxLeavesPerTip), Mathf.Max(0f, _leafSpread.Get()),
                Mathf.Max(0f, _leafSize.Get()));
            return new TreeKey(Mathf.Clamp(_preset.Get(), 0, ArborPresets.All.Count - 1),
                Mathf.Max(0, _iterations.Get()), _seed.Get(), Mathf.Clamp(_sides.Get(), MinSides, MaxSides),
                Mathf.Clamp(_variants.Get(), 1, MaxVariants), settings);
        }

        private LayoutKey CurrentLayoutKey()
        {
            var minScale = Mathf.Max(0.05f, _minScale.Get());
            return new LayoutKey(new ArborLayout.Settings(Mathf.Clamp(_treeCount.Get(), 0, MaxTrees), 0, AreaRadius,
                    Mathf.Max(0.1f, _spacing.Get()), Mathf.Max(0f, _clearance.Get()), minScale,
                    Mathf.Max(minScale, _maxScale.Get()), Mathf.Max(0f, _innerRadius.Get()),
                    Mathf.Max(0f, _pathBand.Get())),
                Mathf.Max(0.05f, _heightScale.Get()), _layoutSeed.Get());
        }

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
                for (var i = start; i < start + _variantInstanceCounts[variant]; i++)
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
        /// into the bound target. For ArborCutoutShutter, inside the camera's render graph after the opaques.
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
