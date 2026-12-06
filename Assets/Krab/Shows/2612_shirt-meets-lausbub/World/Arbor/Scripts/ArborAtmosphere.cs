using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Sky, fog and light for the forest. Draws a gradient sky behind the trees on this camera and shares its colors
    /// with the tree shader, so fog and ambient match the sky. The fog pad fades fog in and out over a few beats.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Atmosphere")]
    public sealed class ArborAtmosphere : MonoBehaviour, IUiTarget
    {
        private const string SkyShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborSky";
        private const string MidiPrefix = "World.Arbor.";
        private const float FallbackBeatsPerSecond = 2f;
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
        private readonly PrefsFloat _ambient = new("Arbor Ambient", 0.5f);
        private readonly PrefsColor _ambientColor = new("Arbor Ambient Color", new Color(1f, 0.95f, 0.85f));
        private readonly PrefsFloat _keyLight = new("Arbor Key Light", 0.8f);
        private readonly PrefsFloat _lightYaw = new("Arbor Light Yaw", 30f);
        private readonly PrefsFloat _lightPitch = new("Arbor Light Pitch", 40f);

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _skyMaterial;
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;
        private double _lastBeat;
        private float _drift;
        private float _fogAmount;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _skyShader ? _skyShader : Shader.Find(SkyShaderName);
            if (shader)
                _skyMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(ArborAtmosphere)} could not find the shader {SkyShaderName}.", this);

            if (!_light) Debug.LogWarning($"{nameof(ArborAtmosphere)} has no {nameof(Light)} to aim.", this);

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

            Shader.SetGlobalColor(SkyZenithId, _zenith.Get());
            Shader.SetGlobalColor(SkyHorizonId, _horizon.Get());
            Shader.SetGlobalColor(SkyGroundId, _ground.Get());
            Shader.SetGlobalVector(SkyParamsId,
                new Vector4(_horizonSpread.Get(), _mottling.Get(), _mottlingScale.Get(), _drift));
            Shader.SetGlobalVector(FogParamsId,
                new Vector4(_fogDensity.Get(), _fogFalloff.Get(), _fogBaseHeight.Get(), _fogAmount));
            Shader.SetGlobalVector(LightParamsId, new Vector4(_ambient.Get(), _keyLight.Get(), 0f, 0f));
            Shader.SetGlobalColor(AmbientColorId, _ambientColor.Get());
            Shader.SetGlobalVector(GroundParamsId,
                new Vector4(_groundPlane.Get() ? 1f : 0f, _groundMottlingScale.Get(), 0f, 0f));
            if (_light) _light.transform.rotation = Quaternion.Euler(_lightPitch.Get(), _lightYaw.Get(), 0f);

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

        public Element CreateElement()
        {
            return UI.Column(
                UI.Row(_fog.CreateElement("Fog"), MidiButton("Fog", "Fog On / Off")),
                UI.Row(_sky.CreateElement("Sky (off = see layers behind)"), MidiButton("Sky", "Sky On / Off")),
                UI.Fold("Fog",
                    _fogDensity.CreateSlider("Density", 0f, 0.1f),
                    _fogFalloff.CreateSlider("Height Falloff", 0f, 0.3f),
                    _fogBaseHeight.CreateSlider("Base Height", -50f, 100f),
                    _fogFadeBeats.CreateSlider("Fade Beats (0 = cut)", 0f, 16f)),
                UI.Fold("Sky",
                    _zenith.CreateElement("Zenith"),
                    _horizon.CreateElement("Horizon"),
                    _ground.CreateElement("Ground"),
                    _groundPlane.CreateElement("Ground Plane (y = 0)"),
                    _groundMottlingScale.CreateSlider("Ground Mottling Scale", 0.005f, 0.3f),
                    _horizonSpread.CreateSlider("Horizon Spread", 0.05f, 2f),
                    _mottling.CreateSlider("Mottling", 0f, 0.5f),
                    _mottlingScale.CreateSlider("Mottling Scale", 0.2f, 10f),
                    _driftPerBeat.CreateSlider("Drift Per Beat", 0f, 0.1f)),
                UI.Fold("Light",
                    _ambient.CreateSlider("Ambient", 0f, 2f),
                    _ambientColor.CreateElement("Ambient Color"),
                    _keyLight.CreateSlider("Key Light", 0f, 2f),
                    _lightYaw.CreateSlider("Yaw", -180f, 180f),
                    _lightPitch.CreateSlider("Pitch", 0f, 90f)));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] IMidiBindingUi midiUi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            // A press flips the setting, so the pad never disagrees with the checkbox.
            RegisterPress("Fog", () => _fog.Set(!_fog.Get()));
            RegisterPress("Sky", () => _sky.Set(!_sky.Get()));
        }

        private void RegisterPress(string name, Action onPress)
        {
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) onPress();
            };
            _midiBindings.RegisterOneShot(MidiPrefix + name, pressed);
            _midiActionIds.Add(MidiPrefix + name);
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
