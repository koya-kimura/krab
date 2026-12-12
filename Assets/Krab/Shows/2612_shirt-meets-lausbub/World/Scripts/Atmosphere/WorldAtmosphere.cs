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
    /// Sky, fog and light for the forest. Draws a gradient sky behind the trees on this camera and shares its colors
    /// with the tree shader, so fog and ambient match the sky. The fog pad fades fog in and out over a few beats.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class WorldAtmosphere : MonoBehaviour, ISettingsTarget
    {
        private const string SkyShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldSky";
        private const string MidiPrefix = "World.Arbor.";
        private const float SkyBoundsSize = 100000f;

        private static readonly int SkyZenithId = Shader.PropertyToID("_ArborSkyZenith");
        private static readonly int SkyHorizonId = Shader.PropertyToID("_ArborSkyHorizon");
        private static readonly int SkyGroundId = Shader.PropertyToID("_ArborSkyGround");
        private static readonly int SkyParamsId = Shader.PropertyToID("_ArborSkyParams");
        private static readonly int FogParamsId = Shader.PropertyToID("_ArborFogParams");
        private static readonly int LightParamsId = Shader.PropertyToID("_ArborLightParams");
        private static readonly int AmbientColorId = Shader.PropertyToID("_ArborAmbientColor");
        private static readonly int GroundParamsId = Shader.PropertyToID("_ArborGroundParams");

        // Referenced so player builds include it.
        [SerializeField] private Shader _skyShader;
        [SerializeField] private Light _light;

        private readonly PrefsBool _sky = new("Arbor Sky", true);
        private readonly PrefsColor _zenith = new("Arbor Sky Zenith", new Color(0.05f, 0.05f, 0.055f));
        private readonly PrefsColor _horizon = new("Arbor Sky Horizon", new Color(0.78f, 0.78f, 0.76f));
        private readonly PrefsColor _ground = new("Arbor Sky Ground", new Color(0.2f, 0.2f, 0.2f));
        private readonly PrefsBool _groundPlane = new("Arbor Ground Plane", true);
        private readonly PrefsFloat _groundMottlingScale = new("Arbor Ground Mottling Scale", 0.05f);
        private readonly PrefsFloat _horizonSpread = new("Arbor Sky Horizon Spread", 0.45f);
        private readonly PrefsFloat _mottling = new("Arbor Sky Mottling", 0.12f);
        private readonly PrefsFloat _mottlingScale = new("Arbor Sky Mottling Scale", 2.5f);
        private readonly PrefsFloat _driftPerBeat = new("Arbor Sky Drift Per Beat", 0.01f);
        private readonly PrefsBool _fog = new("Arbor Fog", true);
        private readonly PrefsFloat _fogDensity = new("Arbor Fog Density", 0.015f);
        private readonly PrefsFloat _fogFalloff = new("Arbor Fog Height Falloff", 0.04f);
        private readonly PrefsFloat _fogBaseHeight = new("Arbor Fog Base Height", 0f);
        private readonly PrefsFloat _fogFadeBeats = new("Arbor Fog Fade Beats", 4f);
        private readonly PrefsBool _fogCull = new("Arbor Fog Cull", true);
        private readonly PrefsFloat _ambient = new("Arbor Ambient", 0.5f);
        private readonly PrefsColor _ambientColor = new("Arbor Ambient Color", new Color(1f, 0.95f, 0.85f));
        private readonly PrefsFloat _keyLight = new("Arbor Key Light", 0.8f);
        private readonly PrefsFloat _lightYaw = new("Arbor Light Yaw", 30f);
        private readonly PrefsFloat _lightPitch = new("Arbor Light Pitch", 40f);

        private readonly WorldMidiActions _midi = new();

        private Camera _camera;
        private WorldSpotlights _spotlights;
        private Material _skyMaterial;
        private IBPMManager _bpmManager;
        private double _lastBeat;
        private float _drift;
        private float _fogAmount;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _spotlights = GetComponent<WorldSpotlights>();
        }

        private void Start()
        {
            var shader = _skyShader ? _skyShader : Shader.Find(SkyShaderName);
            if (shader)
                _skyMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(WorldAtmosphere)} could not find the shader {SkyShaderName}.", this);

            if (!_light) Debug.LogWarning($"{nameof(WorldAtmosphere)} has no {nameof(Light)} to aim.", this);

            _lastBeat = CurrentBeat();
            _fogAmount = _fog.Get() ? 1f : 0f;
            RegisterMidi();
        }

        private void Update()
        {
            var beat = CurrentBeat();
            var beatDelta = (float)Math.Max(0.0, beat - _lastBeat);
            _lastBeat = beat;

            // Fade Beats 0 cuts the fog in and out at once.
            var fadeBeats = _fogFadeBeats.Get();
            var target = _fog.Get() ? 1f : 0f;
            _fogAmount = fadeBeats <= 0f ? target : Mathf.MoveTowards(_fogAmount, target, beatDelta / fadeBeats);
            _drift += beatDelta * _driftPerBeat.Get();

            // The time of day turns the world's own look (day) toward dusk, night or fog; the stage lights' dimming
            // takes the sky (and so the fog and the ambient) and the sun down with it.
            var time = TimeOfDay(beat);
            var day = new Sky(_zenith.Get(), _horizon.Get(), _ground.Get(), _ambientColor.Get(), 1f,
                _lightPitch.Get(), 1f);
            var sky = AtTime(day, time, out var yawTurn);
            var lit = 1f - (_spotlights ? _spotlights.Dim : 0f);
            Shader.SetGlobalColor(SkyZenithId, sky.Zenith * lit);
            Shader.SetGlobalColor(SkyHorizonId, sky.Horizon * lit);
            Shader.SetGlobalColor(SkyGroundId, sky.Ground * lit);
            Shader.SetGlobalVector(SkyParamsId,
                new Vector4(_horizonSpread.Get(), _mottling.Get(), _mottlingScale.Get(), _drift));
            Shader.SetGlobalVector(FogParamsId,
                new Vector4(_fogDensity.Get() * sky.Fog, _fogFalloff.Get(), _fogBaseHeight.Get(), _fogAmount));
            WorldCulling.FogCulling = _fogCull.Get() && _sky.Get();
            // z: how far the stage lights darken the world (0 none), for what has its own light (the sea's color).
            Shader.SetGlobalVector(LightParamsId,
                new Vector4(_ambient.Get(), _keyLight.Get() * sky.Key * lit, 1f - lit, 0f));
            Shader.SetGlobalColor(AmbientColorId, sky.Ambient);
            Shader.SetGlobalVector(GroundParamsId,
                new Vector4(_groundPlane.Get() ? 1f : 0f, _groundMottlingScale.Get(), 0f, 0f));
            if (_light) _light.transform.rotation = Quaternion.Euler(sky.Pitch, _lightYaw.Get() + yawTurn, 0f);

            if (!_sky.Get() || !_skyMaterial) return;

            var renderParams = new RenderParams(_skyMaterial)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * SkyBoundsSize)
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, 3);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Destroy(_skyMaterial);
        }

        public Shader SkyShader
        {
            get => _skyShader;
            set => _skyShader = value;
        }

        public Light Light
        {
            get => _light;
            set => _light = value;
        }

        public string SettingsTitle => "Arbor Atmosphere";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_fog, "Fog", MidiPrefix + "Fog", "Fog On / Off"),
                ui.Toggle(_sky, "Sky (off = see layers behind)", MidiPrefix + "Sky", "Sky On / Off"),
                ui.Fold("Fog",
                    ui.Slider(_fogDensity, "Density", 0f, 0.1f),
                    ui.Slider(_fogFalloff, "Height Falloff", 0f, 0.3f),
                    ui.Slider(_fogBaseHeight, "Base Height", -50f, 100f),
                    ui.Slider(_fogFadeBeats, "Fade Beats (0 = cut)", 0f, 16f),
                    ui.Toggle(_fogCull, "Cull (skip what the fog hides completely)")),
                ui.Fold("Sky",
                    ui.Color(_zenith, "Zenith"),
                    ui.Color(_horizon, "Horizon"),
                    ui.Color(_ground, "Ground"),
                    ui.Toggle(_groundPlane, "Ground Plane (y = 0)"),
                    ui.Slider(_groundMottlingScale, "Ground Mottling Scale", 0.005f, 0.3f),
                    ui.Slider(_horizonSpread, "Horizon Spread", 0.05f, 2f),
                    ui.Slider(_mottling, "Mottling", 0f, 0.5f),
                    ui.Slider(_mottlingScale, "Mottling Scale", 0.2f, 10f),
                    ui.Slider(_driftPerBeat, "Drift Per Beat", 0f, 0.1f)),
                ui.Fold("Time of Day",
                    ui.Slider(_timeOfDay, "時刻（0 昼・0.25 夕・0.5 夜・0.75 霧）", 0f, 1f),
                    ui.Choice(_timeCycle, "周回（1日の拍）", TimeCycleNames)),
                ui.Fold("Light",
                    ui.Slider(_ambient, "Ambient", 0f, 2f),
                    ui.Color(_ambientColor, "Ambient Color"),
                    ui.Slider(_keyLight, "Key Light", 0f, 2f),
                    ui.Slider(_lightYaw, "Yaw", -180f, 180f),
                    ui.Slider(_lightPitch, "Pitch", 0f, 90f)));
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
            // A press flips the setting, so the pad never disagrees with the checkbox.
            _midi.AddToggle(MidiPrefix + "Fog", () => _fog.Get(), value => _fog.Set(value));
            _midi.AddToggle(MidiPrefix + "Sky", () => _sky.Get(), value => _sky.Set(value));
        }

        private void UnregisterMidi()
        {
            _midi.Clear();
        }
    }
}
