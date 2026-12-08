using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// The look of the world camera's picture, after its screen effects, from the subjects' ids and the depth:
    /// <list type="bullet">
    /// <item>paint: each object a palette color, shaded hard by its depth's slope; the rest a plain color on request;</item>
    /// <item>lines: around each object (where the id changes) and where the brightness changes;</item>
    /// <item>mosaic: square cells, each object its own size (a base size and a random offset);</item>
    /// <item>feedback: the subject layer laid each frame over its fading, zoomed, turned and moved trails;</item>
    /// <item>stretch: on the background, vertical strips each drawing one column out sideways;</item>
    /// <item>held frames: the whole frame, the background or the subject layer (<see cref="ArborCutoutFill"/>'s)
    /// kept a few frames, or until the next beat, while the show runs at its fixed frame rate.</item>
    /// </list>
    /// <see cref="ArborCutoutFill"/>'s pass runs it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ArborLayerEffects : MonoBehaviour
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborLayerEffects";

        private static readonly int PaintId = Shader.PropertyToID("_Paint");
        private static readonly int PaletteId = Shader.PropertyToID("_Palette");
        private static readonly int PaletteInfoId = Shader.PropertyToID("_PaletteInfo");
        private static readonly int LinesId = Shader.PropertyToID("_Lines");
        private static readonly int LineColorId = Shader.PropertyToID("_LineColor");
        private static readonly int MosaicId = Shader.PropertyToID("_Mosaic");
        private static readonly int StretchId = Shader.PropertyToID("_Stretch");
        private static readonly int KindsId = Shader.PropertyToID("_SubjectKinds");
        private static readonly int ScenicKindsId = Shader.PropertyToID("_SubjectScenicKinds");
        private static readonly int PickId = Shader.PropertyToID("_SubjectPick");
        private static readonly int InverseProjectionId = Shader.PropertyToID("_InverseProjection");
        private static readonly int HoldId = Shader.PropertyToID("_Hold");

        [SerializeField] private ArborCutoutFill _fill;

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _paletteColors = new Vector4[PaletteSize];

        private Camera _camera;
        private Material _material;
        private IBPMManager _bpmManager;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (!_fill) _fill = GetComponent<ArborCutoutFill>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborLayerEffects)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RegisterMidi();
        }

        private void Update()
        {
            UpdateHold();
            UpdateFeedbackClear();
            if (_material) Apply();
        }

        private void OnDestroy()
        {
            _midi.Clear();
            Destroy(_material);
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IBPMManager bpmManager)
        {
            _midi.Bind(midi);
            _bpmManager = bpmManager;
        }

        /// <summary>The material the pass draws with, once started.</summary>
        public Material Material => _material;

        public ArborCutoutFill Fill
        {
            get => _fill;
            set => _fill = value;
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        private void Apply()
        {
            var palette = CurrentPalette;
            var count = palette.Count;
            for (var i = 0; i < PaletteSize; i++) _paletteColors[i] = i < count ? palette.Colors[i].Get().linear : Vector4.zero;
            var background = _plainBackground.Get() ? BackgroundIndex(count) : -1;

            // Hidden shaders declare no properties, so the colors are not made linear for them: done here.
            _material.SetVectorArray(PaletteId, _paletteColors);
            _material.SetVector(PaletteInfoId, new Vector4(count, background, _colorSeed, 0f));
            _material.SetVector(PaintId, new Vector4(_paint.Get() ? _paintAmount.Get() : 0f, _shade.Get(),
                _shadeSteps.Get(), _paintDetail.Get()));
            _material.SetVector(LinesId, new Vector4(_outline.Get() ? Mathf.Max(1f, _outlineWidth.Get()) : 0f,
                _edge.Get() ? 1f : 0f, _edgeThreshold.Get(), _lineMode.Get()));
            _material.SetVector(LineColorId, _lineColor.Get().linear);
            _material.SetVector(MosaicId, new Vector4(_mosaic.Get() ? Mathf.Max(1f, _mosaicSize.Get()) : 0f,
                _mosaicRandom.Get(), _mosaicSeed, _mosaicTone.Get()));
            _material.SetVector(StretchId, new Vector4(_stretch.Get() ? 1f + Mathf.Max(0, _stretchReach.Get()) : 0f,
                Mathf.Max(1f, _stretchWidth.Get()), _stretchShare.Get(), _stretchSeed));
            _material.SetVector(HoldId, new Vector4((float)Hold.Target, 0f, 0f, 0f));
            ApplyFeedback();

            if (_fill)
            {
                _material.SetVector(KindsId, _fill.Kinds);
                _material.SetVector(ScenicKindsId, _fill.ScenicKinds);
                _material.SetVector(PickId, new Vector4(_fill.Pick, _fill.Share, 0f, 0f));
            }
            else
            {
                _material.SetVector(PickId, Vector4.zero);
            }

            // Into textures, so the depth reads back to view space with y up whatever the platform.
            var projection = GL.GetGPUProjectionMatrix(_camera.projectionMatrix, true);
            _material.SetMatrix(InverseProjectionId, projection.inverse);
        }
    }
}
