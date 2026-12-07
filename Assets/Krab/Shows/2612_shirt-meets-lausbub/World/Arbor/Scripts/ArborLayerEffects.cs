using Krab.Common.Midi.Bindings;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Effects on the world camera's picture after its screen effects, each layer apart: the background (the world,
    /// the holes and the plain color of 静) and the subjects (<see cref="ArborCutoutFill"/>'s chosen ones, in place or
    /// shifted). Both layers have the same effects: stretch (vertical strips, each one column drawn out sideways),
    /// mosaic, posterize, lines, mono, negative, fill and outline. <see cref="ArborCutoutFill"/>'s pass runs them.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ArborLayerEffects : MonoBehaviour
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborLayerEffects";

        private static readonly int StretchId = Shader.PropertyToID("_LayerStretch");
        private static readonly int LookId = Shader.PropertyToID("_LayerLook");
        private static readonly int EdgeId = Shader.PropertyToID("_LayerEdge");
        private static readonly int FillId = Shader.PropertyToID("_LayerFill");
        private static readonly int LineColorId = Shader.PropertyToID("_LineColor");
        private static readonly int PaperColorId = Shader.PropertyToID("_PaperColor");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int FillPickId = Shader.PropertyToID("_FillPick");
        private static readonly int KindColorsId = Shader.PropertyToID("_FillKindColors");

        [SerializeField] private ArborCutoutFill _fill;

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _stretch = new Vector4[2];
        private readonly Vector4[] _look = new Vector4[2];
        private readonly Vector4[] _edge = new Vector4[2];
        private readonly Vector4[] _fillParams = new Vector4[2];
        private readonly Vector4[] _kindColors = new Vector4[6];

        private Material _material;

        private void Awake()
        {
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
            if (_material) Apply();
        }

        private void OnDestroy()
        {
            _midi.Clear();
            Destroy(_material);
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }

        /// <summary>The material the pass draws with, once started.</summary>
        public Material Material => _material;

        /// <summary>True when any effect of either layer is on.</summary>
        public bool AnyOn => _background.AnyOn || _subject.AnyOn;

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
            for (var i = 0; i < 2; i++)
            {
                var layer = i == 0 ? _background : _subject;
                _stretch[i] = layer.StretchParams;
                _look[i] = layer.LookParams;
                _edge[i] = layer.EdgeParams;
                _fillParams[i] = layer.FillParams;
            }

            _material.SetVectorArray(StretchId, _stretch);
            _material.SetVectorArray(LookId, _look);
            _material.SetVectorArray(EdgeId, _edge);
            _material.SetVectorArray(FillId, _fillParams);
            // Hidden shaders declare no properties, so the colors are not made linear for them: done here.
            _material.SetVector(LineColorId, _lineColor.Get().linear);
            _material.SetVector(PaperColorId, _paperColor.Get().linear);
            if (!_fill) return;

            _material.SetVector(FillColorId, _fill.Color.linear);
            _material.SetVector(FillPickId, new Vector4(0f, _fill.ColorsByKind ? 1f : 0f, 0f, 0f));
            for (var i = 0; i < _kindColors.Length && i < _fill.KindColors.Count; i++) _kindColors[i] = _fill.KindColors[i];
            _material.SetVectorArray(KindColorsId, _kindColors);
        }
    }
}
