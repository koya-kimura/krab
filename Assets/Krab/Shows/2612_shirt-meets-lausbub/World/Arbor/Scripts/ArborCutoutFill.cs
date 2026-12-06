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
    /// The other way round from the collage: keeps the forest with its fog and light and paints some of its animals and
    /// trees flat in place, in one color. Pads turn it on, change the color through a palette, and pick other subjects.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Cutout Fill")]
    public sealed class ArborCutoutFill : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutFill";
        private const string MidiPrefix = "World.Arbor.";
        private const float FadeSeconds = 0.12f;

        private static readonly int FillParamsId = Shader.PropertyToID("_FillParams");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int FillPickId = Shader.PropertyToID("_FillPick");

        [SerializeField] private ArborFauna _fauna;

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _on = new("Arbor Fill", false);
        private readonly PrefsBool _animals = new("Arbor Fill Animals", true);
        private readonly PrefsBool _trees = new("Arbor Fill Trees", false);
        private readonly PrefsFloat _share = new("Arbor Fill Share", 0.6f);
        private readonly PrefsInt _colorIndex = new("Arbor Fill Color Index", 0);
        private readonly PrefsColor[] _palette =
        {
            new("Arbor Fill Color 1", new Color(0.93f, 0.32f, 0.2f)),
            new("Arbor Fill Color 2", new Color(0.97f, 0.96f, 0.93f)),
            new("Arbor Fill Color 3", new Color(0.08f, 0.08f, 0.09f)),
            new("Arbor Fill Color 4", new Color(0.2f, 0.36f, 0.85f))
        };

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private ArborCutoutFillPass _pass;
        private float _amount;
        private int _pick;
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
            if (!_material) return;

            var palette = _palette[Mathf.Abs(_colorIndex.Get()) % _palette.Length];
            _material.SetVector(FillParamsId, new Vector4(_animals.Get() ? 1f : 0f, _trees.Get() ? 1f : 0f,
                _share.Get(), _amount));
            _material.SetColor(FillColorId, palette.Get());
            _material.SetVector(FillPickId, new Vector4(_pick, 0f, 0f, 0f));
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Destroy(_material);
        }

        public ArborFauna Fauna
        {
            get => _fauna;
            set => _fauna = value;
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Row(_on.CreateElement("Fill"), MidiButton("Fill", "Fill On / Off")),
                _animals.CreateElement("Animals"),
                _trees.CreateElement("Trees"),
                UI.Row(_share.CreateSlider("Share (of the subjects)", 0f, 1f), UI.Button("Pick Others", PickOthers),
                    MidiButton("Fill Pick", "Fill Pick Others")),
                UI.Row(_colorIndex.CreateSlider("Color (palette)", 0, _palette.Length - 1),
                    MidiButton("Fill Color", "Fill Next Color")),
                UI.Fold("Palette",
                    _palette[0].CreateElement("1"),
                    _palette[1].CreateElement("2"),
                    _palette[2].CreateElement("3"),
                    _palette[3].CreateElement("4")));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private void PickOthers()
        {
            _pick++;
        }

        private void NextColor()
        {
            _colorIndex.Set((_colorIndex.Get() + 1) % _palette.Length);
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _pass == null || _amount <= 0f) return;

            _pass.Setup(_fauna, _fauna ? _fauna.Forest : null);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            Register(MidiPrefix + "Fill", () => _on.Set(!_on.Get()));
            Register(MidiPrefix + "Fill Color", NextColor);
            Register(MidiPrefix + "Fill Pick", PickOthers);
        }

        private void Register(string id, System.Action action)
        {
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) action();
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
