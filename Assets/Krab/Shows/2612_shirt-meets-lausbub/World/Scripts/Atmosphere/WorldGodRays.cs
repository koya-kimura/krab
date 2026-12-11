using System;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    /// <summary>
    /// Shafts of light slanting down through the canopy along the main light: long additive quads standing in a box
    /// that follows the camera, each fading in and out on its own cycle, brightest when looking toward the light.
    /// The Rays pad fades them in and out over a few beats.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class WorldGodRays : MonoBehaviour, ISettingsTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldGodRays";
        private const string MidiPrefix = "World.Arbor.";
        private const int MaxRays = 400;
        private const float BoundsSize = 100000f;

        private static readonly int RayParamsId = Shader.PropertyToID("_RayParams");
        private static readonly int RayLookId = Shader.PropertyToID("_RayLook");
        private static readonly int RayColorId = Shader.PropertyToID("_RayColor");
        private static readonly int RayFadeId = Shader.PropertyToID("_RayFade");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _on = new("Arbor Rays", true);
        private readonly PrefsFloat _fadeBeats = new("Arbor Rays Fade Beats", 4f);
        private readonly PrefsInt _count = new("Arbor Rays Count", 60);
        private readonly PrefsFloat _box = new("Arbor Rays Box", 80f);
        private readonly PrefsFloat _height = new("Arbor Rays Height", 30f);
        private readonly PrefsFloat _width = new("Arbor Rays Width", 3.5f);
        private readonly PrefsFloat _intensity = new("Arbor Rays Intensity", 1f);
        private readonly PrefsFloat _forwardScatter = new("Arbor Rays Forward Scatter", 0.6f);
        private readonly PrefsFloat _cycle = new("Arbor Rays Cycle", 0.15f);
        private readonly PrefsFloat _streaks = new("Arbor Rays Streaks", 0.6f);
        private readonly PrefsColor _color = new("Arbor Rays Color", new Color(1f, 0.9f, 0.72f));
        // Where up the shafts (a part of their height) they start fading out, so their tops are never seen.
        private readonly PrefsFloat _topFade = new("Arbor Rays Top Fade", 0.35f);

        private readonly WorldMidiActions _midi = new();

        private Camera _camera;
        private WorldSpotlights _spotlights;
        private Material _material;
        private IBPMManager _bpmManager;
        private double _lastBeat;
        private float _amount;
        private float _time;

        // The sun's rays go down with the rest of the sun while the spotlights darken the world (their Dim), or they
        // read as the spotlights' own beams in the dark.
        private float Lit => 1f - (_spotlights ? _spotlights.Dim : 0f);

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _spotlights = GetComponent<WorldSpotlights>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(WorldGodRays)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _lastBeat = CurrentBeat();
            _amount = _on.Get() ? 1f : 0f;
            RegisterMidi();
        }

        private void Update()
        {
            var beat = CurrentBeat();
            var beatDelta = (float)Math.Max(0.0, beat - _lastBeat);
            _lastBeat = beat;

            // Fade Beats 0 cuts the light in and out at once.
            var fadeBeats = _fadeBeats.Get();
            var target = _on.Get() ? 1f : 0f;
            _amount = fadeBeats <= 0f ? target : Mathf.MoveTowards(_amount, target, beatDelta / fadeBeats);
            _time += WorldClock.DeltaTime;

            var count = Mathf.Clamp(_count.Get(), 0, MaxRays);
            if (_amount <= 0f || count == 0) return;

            _material.SetVector(RayParamsId,
                new Vector4(Mathf.Max(5f, _box.Get()), _height.Get(), _width.Get(), _time));
            _material.SetVector(RayLookId,
                new Vector4(_intensity.Get() * _amount * Lit, _forwardScatter.Get(), _cycle.Get(), _streaks.Get()));
            _material.SetColor(RayColorId, _color.Get());
            _material.SetVector(RayFadeId, new Vector4(Mathf.Clamp01(_topFade.Get()), 0f, 0f, 0f));

            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize)
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, count * 6);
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

        public string SettingsTitle => "Arbor God Rays";

        /// <summary>The keys of the show console's lights panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("光芒", new[]
            {
                "Arbor Rays|光芒", "Arbor Rays Intensity|強さ", "Arbor Rays Count|数", "Arbor Rays Top Fade|上のぼかし"
            })
        };

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Rays", MidiPrefix + "Rays", "Rays On / Off"),
                ui.Slider(_fadeBeats, "Fade Beats (0 = cut)", 0f, 16f),
                ui.Slider(_intensity, "Intensity", 0f, 2f),
                ui.Slider(_count, "Count", 0, MaxRays),
                ui.Slider(_box, "Box (around camera)", 10f, 300f),
                ui.Slider(_height, "Height (top of shafts)", 5f, 80f),
                ui.Slider(_width, "Width", 0.2f, 10f),
                ui.Slider(_forwardScatter, "Forward Scatter (toward light)", 0f, 1f),
                ui.Slider(_cycle, "Cycle (come and go)", 0f, 1f),
                ui.Slider(_streaks, "Streaks", 0f, 1f),
                ui.Slider(_topFade, "Top Fade (where up they start fading)", 0f, 1f),
                ui.Color(_color, "Color"));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi)
        {
            _bpmManager = bpmManager;
            _midi.Bind(midi);
        }

        // The world's beat, which stops while the world is frozen.
        private double CurrentBeat() => WorldClock.Beat(_bpmManager);

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "Rays", () => _on.Get(), value => _on.Set(value));
        }

        private void UnregisterMidi()
        {
            _midi.Clear();
        }
    }
}
