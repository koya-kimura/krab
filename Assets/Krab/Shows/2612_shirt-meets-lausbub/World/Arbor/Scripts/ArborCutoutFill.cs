using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// The world's subjects (animals, sea life, cars, buckets, buildings, trees), found by the ids they draw, made the
    /// subject layer on the world camera, after its screen effects; the rest is the background layer. Each layer then
    /// gets its own effects (<see cref="ArborLayerEffects"/>).
    /// <list type="bullet">
    /// <item>動: the world as it moves; the chosen subjects are the subject layer where they are.</item>
    /// <item>静: while <see cref="ArborCutoutStill"/> holds the world still, the screen is split by a preset and each
    /// part shows the still world as it is, with the subjects' places as holes in the color and the subjects shifted
    /// over them, or the shifted subjects on the plain color.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ArborCutoutFill : MonoBehaviour
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutFill";
        private const float FallbackBeatsPerSecond = 2f;

        private static readonly int FillParamsId = Shader.PropertyToID("_FillParams");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int FillPickId = Shader.PropertyToID("_FillPick");
        private static readonly int KindsId = Shader.PropertyToID("_FillKinds");
        private static readonly int ScenicKindsId = Shader.PropertyToID("_FillScenicKinds");
        private static readonly int KindColorsId = Shader.PropertyToID("_FillKindColors");
        private static readonly int StillId = Shader.PropertyToID("_Still");
        private static readonly int StillRegionsId = Shader.PropertyToID("_StillRegions");
        private static readonly int StillInfoId = Shader.PropertyToID("_StillInfo");

        [SerializeField] private ArborFauna _fauna;
        [SerializeField] private ArborCutoutStill _still;
        [SerializeField] private ArborLayerEffects _effects;

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _kindColors = new Vector4[KindCount];

        private Camera _camera;
        private Material _material;
        private ArborCutoutFillPass _pass;
        private List<IWorldCutoutSubjects> _subjects;
        private IBPMManager _bpmManager;
        private int _pick;
        private long _cycleStep = long.MinValue;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (!_still) _still = GetComponent<ArborCutoutStill>();
            if (!_effects) _effects = GetComponent<ArborLayerEffects>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborCutoutFill)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _pass = new ArborCutoutFillPass(_material);
            RegisterMidi();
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
            CycleColor();
            UpdateSubjects();
            if (_material) Apply();
        }

        private void OnDestroy()
        {
            _midi.Clear();
            ReleaseSubjects();
            Destroy(_material);
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IBPMManager bpmManager)
        {
            _midi.Bind(midi);
            _bpmManager = bpmManager;
        }

        /// <summary>The palette color in use (the plain color of 静 and its holes, and the fill effect's).</summary>
        public Color Color => _palette[Mathf.Abs(_colorIndex.Get()) % _palette.Length].Get();

        /// <summary>True to color each kind its own color, false for the palette color.</summary>
        public bool ColorsByKind => _colorMode.Get() == 1;

        /// <summary>The colors per kind, linear, in the mask's kind order (animals first).</summary>
        public IReadOnlyList<Vector4> KindColors => _kindColors;

        public ArborFauna Fauna
        {
            get => _fauna;
            set => _fauna = value;
        }

        public ArborCutoutStill Still
        {
            get => _still;
            set => _still = value;
        }

        public ArborLayerEffects Effects
        {
            get => _effects;
            set => _effects = value;
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        private bool IsStill => _still && _still.isActiveAndEnabled && _still.Frozen;

        private void Apply()
        {
            _material.SetVector(FillParamsId, new Vector4(0f, _share.Get(), 0f, 0f));
            // Hidden shaders declare no properties, so the colors are not made linear for them: done here.
            _material.SetVector(FillColorId, Color.linear);
            _material.SetVector(FillPickId, new Vector4(_pick, _colorMode.Get(), 0f, 0f));
            _material.SetVector(KindsId, new Vector4(On(WorldCutoutKind.Animal), On(WorldCutoutKind.SeaLife),
                On(WorldCutoutKind.Vehicle), On(WorldCutoutKind.BathPiece)));
            _material.SetVector(ScenicKindsId, new Vector4(On(WorldCutoutKind.Building), On(WorldCutoutKind.Tree), 0f, 0f));
            for (var i = 0; i < KindCount; i++) _kindColors[i] = _kinds[i].Color.Get().linear;
            _material.SetVectorArray(KindColorsId, _kindColors);

            if (IsStill)
            {
                _material.SetVector(StillId, new Vector4(1f, _still.Shift, _still.Layout, _still.Scattered ? 1f : 0f));
                _material.SetVector(StillRegionsId, _still.Regions);
                _material.SetVector(StillInfoId, ApplySubjects());
            }
            else
            {
                _material.SetVector(StillId, Vector4.zero);
            }
        }

        private float On(WorldCutoutKind kind) => _kinds[(int)kind - 1].On.Get() ? 1f : 0f;

        // Every few beats, the next palette color (by the BPM, so it goes on while the world is still).
        private void CycleColor()
        {
            if (!_cycle.Get())
            {
                _cycleStep = long.MinValue;
                return;
            }

            var beat = _bpmManager?.Beat ?? Time.timeAsDouble * FallbackBeatsPerSecond;
            var step = (long)System.Math.Floor(beat / Mathf.Max(1, _cycleBeats.Get()));
            if (_cycleStep != long.MinValue && step != _cycleStep) NextColor();
            _cycleStep = step;
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            var effects = _effects && _effects.isActiveAndEnabled && _effects.AnyOn ? _effects.Material : null;
            if (camera != _camera || _pass == null || (!effects && !IsStill)) return;

            _subjects ??= WorldCutoutSubjects.Find(gameObject, _fauna, _fauna ? _fauna.Forest : null);
            _pass.Setup(_subjects, _wantCapture ? _capture : null, effects);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }
    }
}
