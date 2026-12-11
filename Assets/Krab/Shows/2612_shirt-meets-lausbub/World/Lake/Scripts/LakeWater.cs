using System.Collections.Generic;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Lake
{
    /// <summary>
    /// The lake in the middle of the city: a round, wavy, see-through water surface and the lakebed and life of
    /// <see cref="LakeLife"/> below it, with caustics and the water's green haze. Two procedural draws.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class LakeWater : MonoBehaviour, ISettingsTarget, IWorldCutoutSubjects
    {
        private const string LifeShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/LakeLife";
        private const string WaterShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/LakeWater";
        private const int Seed = 11;
        private const float BoundsSize = LakeLife.Radius * 2f + 8f;

        private const string LifeIdPassName = "LakeLifeId";

        private static readonly int LifeId = Shader.PropertyToID("_Life");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");
        private static readonly int SeaColorId = Shader.PropertyToID("_SeaColor");
        private static readonly int SeaParamsId = Shader.PropertyToID("_SeaParams");
        private static readonly int WaterRectId = Shader.PropertyToID("_WaterRect");
        private static readonly int WaterParamsId = Shader.PropertyToID("_WaterParams");

        // Referenced so player builds include them.
        [SerializeField] private Shader _lifeShader;
        [SerializeField] private Shader _waterShader;

        private readonly PrefsColor _seaColor = new("Lake Color", new Color(0.07f, 0.2f, 0.16f));
        private readonly PrefsFloat _haze = new("Lake Haze", 0.04f);
        private readonly PrefsFloat _caustics = new("Lake Caustics", 1f);
        private readonly PrefsFloat _waves = new("Lake Water Waves", 0.25f);
        private readonly PrefsFloat _clarity = new("Lake Water Clarity", 0.75f);
        private readonly PrefsFloat _timeScale = new("Lake Time Scale", 1f);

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

            List<LakeLife.Life> life = LakeLife.Build(Seed);
            _lifeCount = life.Count;
            _lifeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _lifeCount, LakeLife.Life.Stride);
            _lifeBuffer.SetData(life);
        }

        private void Update()
        {
            if (_lifeBuffer == null) return;

            _time += WorldClock.DeltaTime * _timeScale.Get();
            if (Hidden) return;

            var seaParams = SeaParams;
            var bounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize);

            ApplyLook(_lifeMaterial);
            _lifeMaterial.SetBuffer(LifeId, _lifeBuffer);
            Graphics.RenderPrimitives(Params(_lifeMaterial, bounds), MeshTopology.Triangles,
                LakeLife.Life.VerticesPerLife, _lifeCount);

            var radius = LakeLife.Radius;
            _waterMaterial.SetColor(SeaColorId, _seaColor.Get());
            _waterMaterial.SetVector(SeaParamsId, seaParams);
            _waterMaterial.SetVector(WaterRectId, new Vector4(-radius, -radius, radius, radius));
            _waterMaterial.SetVector(WaterParamsId, new Vector4(_waves.Get(), _clarity.Get(), 0f, 0f));
            Graphics.RenderPrimitives(Params(_waterMaterial, bounds), MeshTopology.Triangles, 6);
        }

        private void OnDestroy()
        {
            _lifeBuffer?.Release();
            Destroy(_lifeMaterial);
            Destroy(_waterMaterial);
        }

        /// <summary>The water's color, haze, caustics and time, for another material of the LakeLife shader.</summary>
        public void ApplyLook(Material material)
        {
            material.SetColor(SeaColorId, _seaColor.Get());
            material.SetVector(SeaParamsId, SeaParams);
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

        /// <summary>The fish, stones, rocks and weed (WorldCutoutIds.Sea + index); not the bed or bubbles.</summary>
        /// <summary>Not drawn (a bare world), whatever the settings say; it keeps running unseen.</summary>
        public bool Hidden { get; set; }

        /// <summary>The ground's height under a point: the lake's bed while the lake is shown, else 0.</summary>
        public float GroundUnder(Vector3 position) =>
            Hidden ? 0f : LakeLife.Bed(new Vector2(position.x, position.z).magnitude);

        public void DrawIds(RasterCommandBuffer commands)
        {
            var count = Mathf.Min(_lifeCount, WorldCutoutIds.Capacity(WorldCutoutIds.Sea, WorldCutoutIds.Vehicles));
            if (Hidden || !_lifeMaterial || _lifeBuffer == null || count == 0) return;

            _idProperties ??= new MaterialPropertyBlock();
            _idProperties.SetFloat(CutoutIdBaseId, WorldCutoutIds.Sea);
            commands.DrawProcedural(Matrix4x4.identity, _lifeMaterial, _lifeMaterial.FindPass(LifeIdPassName),
                MeshTopology.Triangles, LakeLife.Life.VerticesPerLife, count, _idProperties);
        }

        public string SettingsTitle => "Lake";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_lifeCount} things in the lake"),
                ui.Color(_seaColor, "Water Color"),
                ui.Slider(_haze, "Haze", 0f, 1f),
                ui.Slider(_caustics, "Caustics", 0f, 3f),
                ui.Slider(_waves, "Waves", 0f, 1f),
                ui.Slider(_clarity, "Clarity", 0f, 1f),
                ui.Slider(_timeScale, "Time Scale", 0f, 3f));
        }

        private Vector4 SeaParams => new(LakeLife.Surface, _haze.Get(), _caustics.Get(), _time);

        private Material CreateMaterial(Shader assigned, string shaderName)
        {
            var shader = assigned ? assigned : Shader.Find(shaderName);
            if (shader) return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            Debug.LogError($"{nameof(LakeWater)} could not find the shader {shaderName}.", this);
            return null;
        }

        private RenderParams Params(Material material, Bounds bounds)
        {
            return new RenderParams(material) { camera = _camera, layer = gameObject.layer, worldBounds = bounds };
        }
    }
}
