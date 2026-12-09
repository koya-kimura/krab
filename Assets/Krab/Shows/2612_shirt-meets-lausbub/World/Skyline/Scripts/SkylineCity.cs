using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using PrefsGUI;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// A city of primitive boxes, filmed with the Arbor cameras, fog and sky: <see cref="SkylineLayout"/> lays out the
    /// streets and buildings, and every box is one instance of a single procedural draw. Also lays a loop through the
    /// streets around downtown for the dolly shots.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class SkylineCity : MonoBehaviour, ISettingsTarget, IWorldStage, IWorldCutoutSubjects
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylineBuilding";
        private const int VerticesPerBox = 36;
        private const float BoundsHeight = 1000f;
        private const float LoopRatio = 0.4f;
        private const float CornerCut = 18f;

        private const string IdPassName = "SkylineBuildingId";

        private static readonly int BoxesId = Shader.PropertyToID("_Boxes");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeId = Shader.PropertyToID("_Shade");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;
        [SerializeField] private SplineContainer _path;
        [Tooltip("Radius of the empty circle in the middle, for the lake: no buildings, sidewalks or streets; 0 for none.")]
        [FormerlySerializedAs("_clearHalf")]
        [SerializeField] private float _clearRadius;
        [Tooltip("Radius of the old town of low houses in the middle; 0 for none (downtown towers in the middle).")]
        [SerializeField] private float _lowRadius;

        private readonly PrefsInt _seed = new("Skyline Seed", 3);
        private readonly PrefsFloat _radius = new("Skyline Radius", 420f);
        private readonly PrefsFloat _block = new("Skyline Block", 60f);
        private readonly PrefsFloat _street = new("Skyline Street", 14f);
        private readonly PrefsFloat _avenue = new("Skyline Avenue", 26f);
        private readonly PrefsInt _avenueEvery = new("Skyline Avenue Every", 2);
        private readonly PrefsFloat _lot = new("Skyline Lot", 22f);
        private readonly PrefsFloat _downtown = new("Skyline Downtown", 0.55f);
        private readonly PrefsFloat _minHeight = new("Skyline Min Height", 6f);
        private readonly PrefsFloat _maxHeight = new("Skyline Max Height", 230f);
        private readonly PrefsColor _color = new("Skyline Color", new Color(0.86f, 0.85f, 0.83f));
        private readonly PrefsFloat _occlusion = new("Skyline Occlusion", 0.6f);
        private readonly PrefsFloat _faceContrast = new("Skyline Face Contrast", 1f);
        private readonly PrefsFloat _cullDistance = new("Skyline Cull Distance", 900f);

        private readonly List<Rect> _blocks = new();
        private readonly List<SkylineLayout.Chunk> _chunks = new();
        private readonly WorldCulling _culling = new();
        private readonly GraphicsBuffer.IndirectDrawArgs[] _args = new GraphicsBuffer.IndirectDrawArgs[1];

        private Camera _camera;
        private Material _material;
        private GraphicsBuffer _boxBuffer;
        private GraphicsBuffer _visibleBuffer;
        private GraphicsBuffer _argsBuffer;
        private uint[] _visible = System.Array.Empty<uint>();
        private int _visibleCount;
        private int _boxCount;
        private int _buildingCount;
        private SkylineLayout.Settings _built;
        private bool _hasBuilt;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(SkylineCity)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
                GraphicsBuffer.IndirectDrawArgs.size);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void Update()
        {
            if (!_material) return;

            var settings = CurrentSettings();
            if (!_hasBuilt || !settings.Equals(_built)) Build(settings);

            if (_boxBuffer == null || _boxCount == 0 || Hidden) return;

            _material.SetBuffer(BoxesId, _boxBuffer);
            _material.SetBuffer(VisibleId, _visibleBuffer);
            ApplyLook(_material);
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.up * BoundsHeight * 0.5f,
                    new Vector3(AreaRadius * 2f + 100f, BoundsHeight, AreaRadius * 2f + 100f))
            };
            Graphics.RenderPrimitivesIndirect(renderParams, MeshTopology.Triangles, _argsBuffer);
        }

        private void OnDestroy()
        {
            _boxBuffer?.Release();
            _visibleBuffer?.Release();
            _argsBuffer?.Release();
            Destroy(_material);
        }

        public float AreaRadius => Mathf.Max(50f, _radius.Get());

        /// <summary>Increases each time the city is laid out again.</summary>
        public int LayoutVersion { get; private set; }

        /// <summary>The boxes of the current layout (sidewalks, then each building's), empty until the first.</summary>
        public IReadOnlyList<SkylineLayout.Box> Boxes { get; private set; } = System.Array.Empty<SkylineLayout.Box>();

        /// <summary>The road network of the current layout; null until the first layout.</summary>
        public SkylineStreets Streets { get; private set; }

        public int Seed => _seed.Get();

        /// <summary>The clay color and shading, for other clay drawn with the city.</summary>
        public void ApplyLook(Material material)
        {
            material.SetColor(ColorId, _color.Get());
            material.SetVector(ShadeId, new Vector4(_occlusion.Get(), _faceContrast.Get(), 0f, 0f));
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public float ClearRadius
        {
            get => _clearRadius;
            set => _clearRadius = value;
        }

        public float LowRadius
        {
            get => _lowRadius;
            set => _lowRadius = value;
        }

        public SplineContainer Path
        {
            get => _path;
            set => _path = value;
        }

        /// <summary>The buildings in view (WorldCutoutIds.Buildings + building), sidewalks left out.</summary>
        /// <summary>Not drawn (a bare world), whatever the settings say; it keeps running unseen.</summary>
        public bool Hidden { get; set; }

        public void DrawIds(RasterCommandBuffer commands)
        {
            if (Hidden || !_material || _boxBuffer == null || _argsBuffer == null || _visibleCount == 0) return;

            commands.DrawProceduralIndirect(Matrix4x4.identity, _material, _material.FindPass(IdPassName),
                MeshTopology.Triangles, _argsBuffer);
        }

        public string SettingsTitle => "Skyline City";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_buildingCount} buildings · {_visibleCount} / {_boxCount} boxes drawn"),
                ui.Slider(_cullDistance, "Cull Distance (0: frustum only)", 0f, 3000f),
                ui.Fold("Layout",
                    ui.Slider(_seed, "Seed", 0, 100),
                    ui.Slider(_radius, "Radius", 100f, 1000f),
                    ui.Slider(_block, "Block", 20f, 150f),
                    ui.Slider(_street, "Street", 4f, 40f),
                    ui.Slider(_avenue, "Avenue", 4f, 60f),
                    ui.Slider(_avenueEvery, "Avenue Every (blocks)", 1, 8),
                    ui.Slider(_lot, "Lot", 8f, 80f)),
                ui.Fold("Height",
                    ui.Slider(_downtown, "Downtown (share of the radius)", 0.05f, 1f),
                    ui.Slider(_minHeight, "Min Height", 3f, 40f),
                    ui.Slider(_maxHeight, "Max Height", 30f, 500f)),
                ui.Fold("Look",
                    ui.Color(_color, "Color"),
                    ui.Slider(_occlusion, "Occlusion (darker near the ground)", 0f, 1f),
                    ui.Slider(_faceContrast, "Face Contrast", 0f, 1f)));
        }

        private SkylineLayout.Settings CurrentSettings()
        {
            return new SkylineLayout.Settings(_seed.Get(), AreaRadius, Mathf.Max(10f, _block.Get()),
                Mathf.Max(2f, _street.Get()), Mathf.Max(2f, _avenue.Get()), _avenueEvery.Get(),
                Mathf.Max(6f, _lot.Get()), _downtown.Get(), _minHeight.Get(), Mathf.Max(_minHeight.Get(), _maxHeight.Get()),
                _clearRadius, _lowRadius);
        }

        private void Build(SkylineLayout.Settings settings)
        {
            _built = settings;
            _hasBuilt = true;
            var boxes = SkylineLayout.Build(settings, _blocks, _chunks);
            Boxes = boxes;
            _boxCount = boxes.Count;
            _buildingCount = boxes.Count == 0 ? 0 : (int)boxes.Max(box => box.Options.z);

            _boxBuffer?.Release();
            _boxBuffer = null;
            _visibleBuffer?.Release();
            _visibleBuffer = null;
            if (_boxCount > 0)
            {
                _boxBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _boxCount, SkylineLayout.Box.Stride);
                _boxBuffer.SetData(boxes);
                _visibleBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _boxCount, sizeof(uint));
                _visible = new uint[_boxCount];
            }

            var xs = StreetCenters(_blocks.Select(block => (block.xMin, block.xMax)));
            var zs = StreetCenters(_blocks.Select(block => (block.yMin, block.yMax)));
            Streets = new SkylineStreets(xs, zs, AreaRadius - (settings.Block + settings.Street) * 0.5f, settings.ClearRadius);
            if (_path) BuildLoop(_path.Spline, xs, zs);
            LayoutVersion++;
        }

        // Lists the boxes of the blocks in view, just before this camera renders.
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _visibleBuffer == null || _argsBuffer == null) return;

            _culling.Begin(camera, _cullDistance.Get());
            var count = 0;
            foreach (var chunk in _chunks)
            {
                if (!_culling.IsVisible(chunk.Bounds)) continue;

                for (var i = 0; i < chunk.Count; i++)
                    _visible[count++] = (uint)(chunk.Start + i);
            }

            _visibleCount = count;
            if (count > 0) _visibleBuffer.SetData(_visible, 0, 0, count);
            _args[0] = new GraphicsBuffer.IndirectDrawArgs
                { vertexCountPerInstance = VerticesPerBox, instanceCount = (uint)count };
            _argsBuffer.SetData(_args);
        }

        // A loop along the avenues nearest a ring around downtown, with its corners cut so the dolly turns smoothly.
        private void BuildLoop(Spline spline, List<(float center, float width)> xLines,
            List<(float center, float width)> zLines)
        {
            var xs = Avenues(xLines);
            var zs = Avenues(zLines);
            if (xs.Count < 2 || zs.Count < 2) return;

            var reach = AreaRadius * LoopRatio;
            float Nearest(List<float> lines, float target) => lines.OrderBy(line => Mathf.Abs(line - target)).First();
            var left = Nearest(xs, -reach);
            var right = Nearest(xs, reach);
            var back = Nearest(zs, -reach);
            var front = Nearest(zs, reach);

            spline.Clear();
            var corners = new[]
            {
                new Vector2(left, back), new Vector2(right, back), new Vector2(right, front), new Vector2(left, front)
            };
            for (var i = 0; i < corners.Length; i++)
            {
                var previous = corners[(i + corners.Length - 1) % corners.Length];
                var corner = corners[i];
                var next = corners[(i + 1) % corners.Length];
                var cutIn = corner + (previous - corner).normalized * CornerCut;
                var cutOut = corner + (next - corner).normalized * CornerCut;
                spline.Add(new BezierKnot(new float3(cutIn.x, 0f, cutIn.y)), TangentMode.AutoSmooth);
                spline.Add(new BezierKnot(new float3(cutOut.x, 0f, cutOut.y)), TangentMode.AutoSmooth);
            }

            spline.Closed = true;
        }

        // The middle and width of each gap between neighbouring blocks along one axis.
        private static List<(float center, float width)> StreetCenters(IEnumerable<(float min, float max)> spans)
        {
            var sorted = spans.Distinct().OrderBy(span => span.min).ToList();
            var streets = new List<(float, float)>();
            for (var i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].min <= sorted[i - 1].max) continue;

                streets.Add(((sorted[i - 1].max + sorted[i].min) * 0.5f, sorted[i].min - sorted[i - 1].max));
            }

            return streets;
        }

        // The widest streets, so the street-level shots look down an avenue rather than into a wall.
        private static List<float> Avenues(List<(float center, float width)> streets)
        {
            if (streets.Count == 0) return new List<float>();

            var widest = streets.Max(street => street.width);
            var avenues = streets.Where(street => street.width >= widest - 0.5f).Select(street => street.center).ToList();
            return avenues.Count >= 2 ? avenues : streets.Select(street => street.center).ToList();
        }
    }
}
