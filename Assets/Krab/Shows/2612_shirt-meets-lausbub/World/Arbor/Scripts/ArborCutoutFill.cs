using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// The other way round from the collage: keeps the forest with its fog and light and paints some of its animals and
    /// trees flat in place, in one color. Pads turn it on, change the color through a palette, and pick other subjects.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ArborCutoutFill : MonoBehaviour, IConsoleSettings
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
        private List<IWorldCutoutSubjects> _subjects;
        private float _amount;
        private int _pick;
        private MidiBindingManager _midiBindings;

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

        public string SettingsTitle => "Arbor Cutout Fill";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Fill", MidiPrefix + "Fill", "Fill On / Off"),
                ui.Toggle(_animals, "Small (animals, fish, cars, buckets)"),
                ui.Toggle(_trees, "Scenery (trees, buildings)"),
                ui.Row(ui.Slider(_share, "Share (of the subjects)", 0f, 1f), ui.Button("Pick Others", PickOthers, MidiPrefix + "Fill Pick", "Fill Pick Others")),
                ui.Row(ui.Slider(_colorIndex, "Color (palette)", 0, _palette.Length - 1),
                    ui.Button("Next Color", NextColor, MidiPrefix + "Fill Color", "Fill Next Color")),
                ui.Fold("Palette",
                    ui.Color(_palette[0], "1"),
                    ui.Color(_palette[1], "2"),
                    ui.Color(_palette[2], "3"),
                    ui.Color(_palette[3], "4")));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midiBindings = midi?.Bindings;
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

            _subjects ??= WorldCutoutSubjects.Find(gameObject, _fauna, _fauna ? _fauna.Forest : null);
            _pass.Setup(_subjects);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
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
