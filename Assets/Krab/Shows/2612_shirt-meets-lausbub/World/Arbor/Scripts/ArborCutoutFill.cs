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
    /// The world's subjects (animals, sea life, cars, buckets, buildings, trees), found by the ids they draw, shown in
    /// two ways on the world camera, before the screen effects:
    /// <list type="bullet">
    /// <item>動: while the world moves, the chosen subjects are masked in place: painted flat, outlined or turned
    /// negative, in one palette color or a color per kind.</item>
    /// <item>静: while <see cref="ArborCutoutStill"/> holds the world still, the screen is split by a preset and each
    /// part shows the still world as it is, with the subjects' places as holes in the color and the subjects shifted
    /// sideways over them, or the shifted subjects on the plain color.</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ArborCutoutFill : MonoBehaviour
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutFill";
        private const float FadeSeconds = 0.12f;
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

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _kindColors = new Vector4[KindCount];

        private Camera _camera;
        private Material _material;
        private ArborCutoutFillPass _pass;
        private List<IWorldCutoutSubjects> _subjects;
        private IBPMManager _bpmManager;
        private float _amount;
        private int _pick;
        private long _cycleStep = long.MinValue;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (!_still) _still = GetComponent<ArborCutoutStill>();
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
            _amount = Mathf.MoveTowards(_amount, _on.Get() ? 1f : 0f, Time.deltaTime / FadeSeconds);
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

        /// <summary>The palette color in use (the mask's, and the plain color of 静).</summary>
        public Color Color => _palette[Mathf.Abs(_colorIndex.Get()) % _palette.Length].Get();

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

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        private bool IsStill => _still && _still.isActiveAndEnabled && _still.Frozen;

        private void Apply()
        {
            _material.SetVector(FillParamsId, new Vector4(_mode.Get(), _share.Get(), _amount, _outlineWidth.Get()));
            _material.SetColor(FillColorId, Color);
            _material.SetVector(FillPickId, new Vector4(_pick, _colorMode.Get(), 0f, 0f));
            _material.SetVector(KindsId, new Vector4(On(WorldCutoutKind.Animal), On(WorldCutoutKind.SeaLife),
                On(WorldCutoutKind.Vehicle), On(WorldCutoutKind.BathPiece)));
            _material.SetVector(ScenicKindsId, new Vector4(On(WorldCutoutKind.Building), On(WorldCutoutKind.Tree), 0f, 0f));
            for (var i = 0; i < KindCount; i++) _kindColors[i] = _kinds[i].Color.Get();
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
            if (camera != _camera || _pass == null || (_amount <= 0f && !IsStill)) return;

            _subjects ??= WorldCutoutSubjects.Find(gameObject, _fauna, _fauna ? _fauna.Forest : null);
            _pass.Setup(_subjects, _wantCapture ? _capture : null);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }
    }
}
