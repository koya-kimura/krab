using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Screen effects on the Arbor camera, after depth of field: a mosaic with square cells, posterization, and
    /// edge lines (over the image, or alone on paper). Each one has a pad to switch it.
    /// Like depth of field, it works on the camera's color, so layers drawn before this one are affected too.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Post Effect")]
    public sealed class ArborPostEffect : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborPostEffect";
        private const string MidiPrefix = "World.Arbor.";

        private static readonly int MosaicId = Shader.PropertyToID("_Mosaic");
        private static readonly int PosterizeId = Shader.PropertyToID("_Posterize");
        private static readonly int EdgeId = Shader.PropertyToID("_Edge");
        private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        private static readonly int PaperColorId = Shader.PropertyToID("_PaperColor");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _mosaic = new("Arbor Post Mosaic", false);
        private readonly PrefsFloat _cellSize = new("Arbor Post Mosaic Cell Size", 16f);
        private readonly PrefsBool _posterize = new("Arbor Post Posterize", false);
        private readonly PrefsInt _levels = new("Arbor Post Posterize Levels", 5);
        private readonly PrefsBool _edge = new("Arbor Post Edge", false);
        private readonly PrefsFloat _edgeThreshold = new("Arbor Post Edge Threshold", 0.12f);
        private readonly PrefsFloat _edgeWidth = new("Arbor Post Edge Width", 1f);
        private readonly PrefsFloat _edgeStrength = new("Arbor Post Edge Strength", 1f);
        private readonly PrefsFloat _edgeOnly = new("Arbor Post Edge Only", 0f);
        private readonly PrefsColor _edgeColor = new("Arbor Post Edge Color", new Color(0.08f, 0.09f, 0.09f));
        private readonly PrefsColor _paperColor = new("Arbor Post Paper Color", new Color(0.86f, 0.84f, 0.78f));

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private ArborPostEffectPass _pass;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborPostEffect)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _pass = new ArborPostEffectPass(_material);
            RegisterMidi();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void Update()
        {
            if (!_material) return;

            _material.SetVector(MosaicId, new Vector4(_mosaic.Get() ? 1f : 0f, Mathf.Max(1f, _cellSize.Get()), 0f, 0f));
            _material.SetVector(PosterizeId, new Vector4(_posterize.Get() ? 1f : 0f, Mathf.Max(2, _levels.Get()), 0f, 0f));
            _material.SetVector(EdgeId,
                new Vector4(_edge.Get() ? 1f : 0f, _edgeThreshold.Get(), Mathf.Max(1f, _edgeWidth.Get()), _edgeOnly.Get()));
            var edgeColor = _edgeColor.Get();
            edgeColor.a = _edgeStrength.Get();
            _material.SetColor(EdgeColorId, edgeColor);
            _material.SetColor(PaperColorId, _paperColor.Get());
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Destroy(_material);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Fold("Mosaic",
                    UI.Row(_mosaic.CreateElement("Mosaic"), MidiButton("Mosaic", "Mosaic On / Off")),
                    _cellSize.CreateSlider("Cell Size (pixels)", 2f, 128f)),
                UI.Fold("Posterize",
                    UI.Row(_posterize.CreateElement("Posterize"), MidiButton("Posterize", "Posterize On / Off")),
                    _levels.CreateSlider("Levels", 2, 16)),
                UI.Fold("Edge",
                    UI.Row(_edge.CreateElement("Edge"), MidiButton("Edge", "Edge On / Off")),
                    _edgeThreshold.CreateSlider("Threshold", 0.01f, 1f),
                    _edgeWidth.CreateSlider("Width (pixels)", 1f, 8f),
                    _edgeStrength.CreateSlider("Strength", 0f, 1f),
                    _edgeOnly.CreateSlider("Edge Only (paper)", 0f, 1f),
                    _edgeColor.CreateElement("Line Color"),
                    _paperColor.CreateElement("Paper Color")));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private bool AnyOn => _mosaic.Get() || _posterize.Get() || _edge.Get();

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _pass == null || !AnyOn) return;

            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            // A press flips the setting, so the pad never disagrees with the checkbox.
            Register("Mosaic", _mosaic);
            Register("Posterize", _posterize);
            Register("Edge", _edge);
        }

        private void Register(string name, PrefsBool setting)
        {
            var id = MidiPrefix + name;
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) setting.Set(!setting.Get());
            };
            _midiBindings.RegisterOneShot(id, pressed);
            _midiActionIds.Add(id);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }
    }
}
