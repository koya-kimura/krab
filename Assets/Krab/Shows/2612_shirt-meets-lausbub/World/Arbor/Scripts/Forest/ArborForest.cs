using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Console.Prefs;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cameras;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using UnityEngine.Splines;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest
{
    /// <summary>
    /// A forest of L-system trees. A few tree variants are grown on the CPU and turned into tube vertices by a
    /// compute shader once; every variant is then drawn with indirect, instanced calls per frame (one for branches,
    /// one for leaf quads). The forest also lays out the camera path and keeps trees off it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed partial class ArborForest : MonoBehaviour, IConsoleSettings, IArborStage, IWorldCutoutSubjects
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
        private readonly WorldMidiActions _midi = new();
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
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }
    }
}
