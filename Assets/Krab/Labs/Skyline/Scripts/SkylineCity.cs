using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.Labs.Arbor;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace Krab.Labs.Skyline
{
    /// <summary>
    /// A city of primitive boxes, filmed with the Arbor cameras, fog and sky: <see cref="SkylineLayout"/> lays out the
    /// streets and buildings, and every box is one instance of a single procedural draw. Also lays a loop through the
    /// streets around downtown for the dolly shots.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Skyline City")]
    public sealed class SkylineCity : MonoBehaviour, IUiTarget, IArborStage
    {
        private const string ShaderName = "Hidden/Krab/Labs/SkylineBuilding";
        private const int VerticesPerBox = 36;
        private const float BoundsHeight = 1000f;
        private const float LoopRatio = 0.4f;
        private const float CornerCut = 18f;

        private static readonly int BoxesId = Shader.PropertyToID("_Boxes");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeId = Shader.PropertyToID("_Shade");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;
        [SerializeField] private SplineContainer _path;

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

        private readonly List<Rect> _blocks = new();

        private Camera _camera;
        private Material _material;
        private GraphicsBuffer _boxBuffer;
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
        }

        private void Update()
        {
            if (!_material) return;

            var settings = CurrentSettings();
            if (!_hasBuilt || !settings.Equals(_built)) Build(settings);

            if (_boxBuffer == null || _boxCount == 0) return;

            _material.SetBuffer(BoxesId, _boxBuffer);
            ApplyLook(_material);
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.up * BoundsHeight * 0.5f,
                    new Vector3(AreaRadius * 2f + 100f, BoundsHeight, AreaRadius * 2f + 100f))
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, VerticesPerBox, _boxCount);
        }

        private void OnDestroy()
        {
            _boxBuffer?.Release();
            Destroy(_material);
        }

        public float AreaRadius => Mathf.Max(50f, _radius.Get());

        /// <summary>Increases each time the city is laid out again.</summary>
        public int LayoutVersion { get; private set; }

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

        public SplineContainer Path
        {
            get => _path;
            set => _path = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(() => $"{_buildingCount} buildings · {_boxCount} boxes · {_boxCount * 12} triangles"),
                UI.Fold("Layout",
                    _seed.CreateSlider("Seed", 0, 100),
                    _radius.CreateSlider("Radius", 100f, 1000f),
                    _block.CreateSlider("Block", 20f, 150f),
                    _street.CreateSlider("Street", 4f, 40f),
                    _avenue.CreateSlider("Avenue", 4f, 60f),
                    _avenueEvery.CreateSlider("Avenue Every (blocks)", 1, 8),
                    _lot.CreateSlider("Lot", 8f, 80f)),
                UI.Fold("Height",
                    _downtown.CreateSlider("Downtown (share of the radius)", 0.05f, 1f),
                    _minHeight.CreateSlider("Min Height", 3f, 40f),
                    _maxHeight.CreateSlider("Max Height", 30f, 500f)),
                UI.Fold("Look",
                    _color.CreateElement("Color"),
                    _occlusion.CreateSlider("Occlusion (darker near the ground)", 0f, 1f),
                    _faceContrast.CreateSlider("Face Contrast", 0f, 1f)));
        }

        private SkylineLayout.Settings CurrentSettings()
        {
            return new SkylineLayout.Settings(_seed.Get(), AreaRadius, Mathf.Max(10f, _block.Get()),
                Mathf.Max(2f, _street.Get()), Mathf.Max(2f, _avenue.Get()), _avenueEvery.Get(),
                Mathf.Max(6f, _lot.Get()), _downtown.Get(), _minHeight.Get(), Mathf.Max(_minHeight.Get(), _maxHeight.Get()));
        }

        private void Build(SkylineLayout.Settings settings)
        {
            _built = settings;
            _hasBuilt = true;
            var boxes = SkylineLayout.Build(settings, _blocks);
            _boxCount = boxes.Count;
            _buildingCount = boxes.Count == 0 ? 0 : (int)boxes.Max(box => box.Options.z);

            _boxBuffer?.Release();
            _boxBuffer = null;
            if (_boxCount > 0)
            {
                _boxBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _boxCount, SkylineLayout.Box.Stride);
                _boxBuffer.SetData(boxes);
            }

            var xs = StreetCenters(_blocks.Select(block => (block.xMin, block.xMax)));
            var zs = StreetCenters(_blocks.Select(block => (block.yMin, block.yMax)));
            Streets = new SkylineStreets(xs, zs, AreaRadius - (settings.Block + settings.Street) * 0.5f);
            if (_path) BuildLoop(_path.Spline, xs, zs);
            LayoutVersion++;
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
