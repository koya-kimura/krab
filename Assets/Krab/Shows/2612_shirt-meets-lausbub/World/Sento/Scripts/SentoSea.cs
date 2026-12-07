using System.Collections.Generic;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Sento
{
    /// <summary>
    /// The sea inside the bath: a wavy, see-through water surface over the bath's opening and the sea life of
    /// <see cref="SentoSeaLife"/> below it, with caustics and the sea's blue haze. Two procedural draws.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class SentoSea : MonoBehaviour, IConsoleSettings, IWorldCutoutSubjects
    {
        private const string LifeShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SentoSeaLife";
        private const string WaterShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SentoWater";
        private const int Seed = 11;
        private const float BoundsSize = 40f;

        private const string LifeIdPassName = "SentoSeaLifeId";

        private static readonly int LifeId = Shader.PropertyToID("_Life");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");
        private static readonly int SeaColorId = Shader.PropertyToID("_SeaColor");
        private static readonly int SeaParamsId = Shader.PropertyToID("_SeaParams");
        private static readonly int WaterRectId = Shader.PropertyToID("_WaterRect");
        private static readonly int WaterParamsId = Shader.PropertyToID("_WaterParams");

        // Referenced so player builds include them.
        [SerializeField] private Shader _lifeShader;
        [SerializeField] private Shader _waterShader;

        private readonly PrefsColor _seaColor = new("Sento Sea Color", new Color(0.06f, 0.2f, 0.32f));
        private readonly PrefsFloat _haze = new("Sento Sea Haze", 0.22f);
        private readonly PrefsFloat _caustics = new("Sento Sea Caustics", 1f);
        private readonly PrefsFloat _waves = new("Sento Water Waves", 0.25f);
        private readonly PrefsFloat _clarity = new("Sento Water Clarity", 0.75f);
        private readonly PrefsFloat _timeScale = new("Sento Sea Time Scale", 1f);

        private Camera _camera;
        private Material _lifeMaterial;
        private Material _waterMaterial;
        private GraphicsBuffer _lifeBuffer;
        private int _lifeCount;
        private MaterialPropertyBlock _idProperties;
        private float _time;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            _lifeMaterial = CreateMaterial(_lifeShader, LifeShaderName);
            _waterMaterial = CreateMaterial(_waterShader, WaterShaderName);
            if (!_lifeMaterial || !_waterMaterial)
            {
                enabled = false;
                return;
            }

            List<SentoSeaLife.Life> life = SentoSeaLife.Build(Seed);
            _lifeCount = life.Count;
            _lifeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _lifeCount, SentoSeaLife.Life.Stride);
            _lifeBuffer.SetData(life);
        }

        private void Update()
        {
            if (_lifeBuffer == null) return;

            _time += WorldClock.DeltaTime * _timeScale.Get();
            var seaParams = new Vector4(SentoSeaLife.Surface, _haze.Get(), _caustics.Get(), _time);
            var bounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize);

            _lifeMaterial.SetColor(SeaColorId, _seaColor.Get());
            _lifeMaterial.SetVector(SeaParamsId, seaParams);
            _lifeMaterial.SetBuffer(LifeId, _lifeBuffer);
            Graphics.RenderPrimitives(Params(_lifeMaterial, bounds), MeshTopology.Triangles,
                SentoSeaLife.Life.VerticesPerLife, _lifeCount);

            var bath = SentoLayout.Bath;
            _waterMaterial.SetColor(SeaColorId, _seaColor.Get());
            _waterMaterial.SetVector(SeaParamsId, seaParams);
            _waterMaterial.SetVector(WaterRectId, new Vector4(bath.xMin, bath.yMin, bath.xMax, bath.yMax));
            _waterMaterial.SetVector(WaterParamsId, new Vector4(_waves.Get(), _clarity.Get(), 0f, 0f));
            Graphics.RenderPrimitives(Params(_waterMaterial, bounds), MeshTopology.Triangles, 6);
        }

        private void OnDestroy()
        {
            _lifeBuffer?.Release();
            Destroy(_lifeMaterial);
            Destroy(_waterMaterial);
        }

        public Shader LifeShader
        {
            get => _lifeShader;
            set => _lifeShader = value;
        }

        public Shader WaterShader
        {
            get => _waterShader;
            set => _waterShader = value;
        }

        /// <summary>The fish, rocks, coral and seaweed (WorldCutoutIds.Sea + index); not the seabed or bubbles.</summary>
        public void DrawIds(RasterCommandBuffer commands)
        {
            var count = Mathf.Min(_lifeCount, WorldCutoutIds.Capacity(WorldCutoutIds.Sea, WorldCutoutIds.Vehicles));
            if (!_lifeMaterial || _lifeBuffer == null || count == 0) return;

            _idProperties ??= new MaterialPropertyBlock();
            _idProperties.SetFloat(CutoutIdBaseId, WorldCutoutIds.Sea);
            commands.DrawProcedural(Matrix4x4.identity, _lifeMaterial, _lifeMaterial.FindPass(LifeIdPassName),
                MeshTopology.Triangles, SentoSeaLife.Life.VerticesPerLife, count, _idProperties);
        }

        public string SettingsTitle => "Sento Sea";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_lifeCount} things in the sea"),
                ui.Color(_seaColor, "Sea Color"),
                ui.Slider(_haze, "Haze", 0f, 1f),
                ui.Slider(_caustics, "Caustics", 0f, 3f),
                ui.Slider(_waves, "Waves", 0f, 1f),
                ui.Slider(_clarity, "Clarity", 0f, 1f),
                ui.Slider(_timeScale, "Time Scale", 0f, 3f));
        }

        private Material CreateMaterial(Shader assigned, string shaderName)
        {
            var shader = assigned ? assigned : Shader.Find(shaderName);
            if (shader) return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            Debug.LogError($"{nameof(SentoSea)} could not find the shader {shaderName}.", this);
            return null;
        }

        private RenderParams Params(Material material, Bounds bounds)
        {
            return new RenderParams(material) { camera = _camera, layer = gameObject.layer, worldBounds = bounds };
        }
    }
}
