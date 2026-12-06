using Krab.Shows.ShirtMeetsLausbub.Performance;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Turns the forest's camera path into a cobbled footpath: no grass, stones on the ground. A compute shader bakes
    /// the distance to the path into a texture whenever the forest is laid out again; the grass and ground shaders
    /// read it (<c>ArborPath.hlsl</c>). Trees already keep clear of the path (Arbor Forest's Path Clearance).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArborPathway : MonoBehaviour, IShowSettings
    {
        private const int MapResolution = 2048;
        private const int PathPointCount = 256;
        private const float MapMargin = 1.15f;
        private const int ThreadGroupSize = 8;

        private static readonly int PathMapId = Shader.PropertyToID("_PathMap");
        private static readonly int PathPointsId = Shader.PropertyToID("_PathPoints");
        private static readonly int PathPointCountId = Shader.PropertyToID("_PathPointCount");
        private static readonly int MapParamsId = Shader.PropertyToID("_MapParams");
        private static readonly int GlobalPathMapId = Shader.PropertyToID("_ArborPathMap");
        private static readonly int GlobalPathMapParamsId = Shader.PropertyToID("_ArborPathMapParams");
        private static readonly int GlobalPathParamsId = Shader.PropertyToID("_ArborPathParams");
        private static readonly int StoneColorId = Shader.PropertyToID("_ArborStoneColor");
        private static readonly int StoneGapColorId = Shader.PropertyToID("_ArborStoneGapColor");
        private static readonly int GrassMarginId = Shader.PropertyToID("_ArborPathGrassMargin");

        [SerializeField] private ComputeShader _compute;
        [SerializeField] private ArborForest _forest;

        private readonly PrefsBool _on = new("Arbor Path", true);
        private readonly PrefsFloat _width = new("Arbor Path Width", 3.6f);
        private readonly PrefsFloat _raggedness = new("Arbor Path Raggedness", 0.6f);
        private readonly PrefsFloat _grassMargin = new("Arbor Path Grass Margin", 0.4f);
        private readonly PrefsFloat _stoneSize = new("Arbor Path Stone Size", 0.45f);
        private readonly PrefsFloat _stoneVariation = new("Arbor Path Stone Variation", 0.25f);
        private readonly PrefsColor _stoneColor = new("Arbor Path Stone Color", new Color(0.5f, 0.48f, 0.44f));
        private readonly PrefsColor _gapColor = new("Arbor Path Gap Color", new Color(0.12f, 0.12f, 0.11f));

        private RenderTexture _map;
        private int _layoutVersion = -1;
        private Vector4 _mapParams;

        private void Awake()
        {
            if (!_forest) _forest = GetComponent<ArborForest>();
        }

        private void Update()
        {
            if (!_compute || !_forest) return;

            if (_layoutVersion != _forest.LayoutVersion) Bake();

            var shown = _on.Get() && _map;
            Shader.SetGlobalVector(GlobalPathMapParamsId,
                new Vector4(_mapParams.x, _mapParams.y, _mapParams.z, shown ? 1f : 0f));
            Shader.SetGlobalVector(GlobalPathParamsId, new Vector4(Mathf.Max(0.1f, _width.Get() * 0.5f),
                _raggedness.Get(), _stoneSize.Get(), _stoneVariation.Get()));
            Shader.SetGlobalFloat(GrassMarginId, _grassMargin.Get());
            Shader.SetGlobalColor(StoneColorId, _stoneColor.Get());
            Shader.SetGlobalColor(StoneGapColorId, _gapColor.Get());
        }

        private void OnDestroy()
        {
            Shader.SetGlobalVector(GlobalPathMapParamsId, Vector4.zero);
            if (_map) _map.Release();
            Destroy(_map);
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

        public string SettingsTitle => "Arbor Path";

        public VisualElement CreateSettings(SettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Path"),
                ui.Slider(_width, "Width", 0.5f, 12f),
                ui.Slider(_raggedness, "Raggedness (edge)", 0f, 2f),
                ui.Slider(_grassMargin, "Grass Margin", 0f, 2f),
                ui.Slider(_stoneSize, "Stone Size", 0.1f, 2f),
                ui.Slider(_stoneVariation, "Stone Variation", 0f, 0.6f),
                ui.Color(_stoneColor, "Stone Color"),
                ui.Color(_gapColor, "Gap Color"),
                ui.Label("Keep Arbor Forest's Path Clearance wider than half the width, or trees stand on the path."));
        }

        // The map covers the forest's disc; each texel holds the distance to the nearest point of the path.
        private void Bake()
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

            if (!_map)
            {
                _map = new RenderTexture(MapResolution, MapResolution, 0, RenderTextureFormat.RFloat)
                {
                    enableRandomWrite = true,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "Arbor Path Map"
                };
                _map.Create();
            }

            var size = _forest.AreaRadius * 2f * MapMargin;
            var corner = -size * 0.5f;
            _mapParams = new Vector4(corner, corner, 1f / size, 0f);

            using var pointBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, PathPointCount, 8);
            pointBuffer.SetData(points);
            var kernel = _compute.FindKernel("BuildDistance");
            _compute.SetTexture(kernel, PathMapId, _map);
            _compute.SetBuffer(kernel, PathPointsId, pointBuffer);
            _compute.SetInt(PathPointCountId, PathPointCount);
            _compute.SetVector(MapParamsId, new Vector4(corner, corner, size / MapResolution, MapResolution));
            var groups = Mathf.CeilToInt(MapResolution / (float)ThreadGroupSize);
            _compute.Dispatch(kernel, groups, groups, 1);
            Shader.SetGlobalTexture(GlobalPathMapId, _map);
        }
    }
}
