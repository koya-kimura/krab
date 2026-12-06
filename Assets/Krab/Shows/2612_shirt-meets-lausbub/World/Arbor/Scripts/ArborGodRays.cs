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
    /// Shafts of light slanting down through the canopy along the main light: long additive quads standing in a box
    /// that follows the camera, each fading in and out on its own cycle, brightest when looking toward the light.
    /// The Rays pad fades them in and out over a few beats.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor God Rays")]
    public sealed class ArborGodRays : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborGodRays";
        private const string MidiPrefix = "World.Arbor.";
        private const int MaxRays = 400;
        private const float BoundsSize = 100000f;
        private const float FallbackBeatsPerSecond = 2f;

        private static readonly int RayParamsId = Shader.PropertyToID("_RayParams");
        private static readonly int RayLookId = Shader.PropertyToID("_RayLook");
        private static readonly int RayColorId = Shader.PropertyToID("_RayColor");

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

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;
        private double _lastBeat;
        private float _amount;
        private float _time;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborGodRays)} could not find the shader {ShaderName}.", this);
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
            _time += Time.deltaTime;

            var count = Mathf.Clamp(_count.Get(), 0, MaxRays);
            if (_amount <= 0f || count == 0) return;

            _material.SetVector(RayParamsId,
                new Vector4(Mathf.Max(5f, _box.Get()), _height.Get(), _width.Get(), _time));
            _material.SetVector(RayLookId,
                new Vector4(_intensity.Get() * _amount, _forwardScatter.Get(), _cycle.Get(), _streaks.Get()));
            _material.SetColor(RayColorId, _color.Get());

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

        public Element CreateElement()
        {
            return UI.Column(
                UI.Row(_on.CreateElement("Rays"), MidiButton("Rays", "Rays On / Off")),
                _fadeBeats.CreateSlider("Fade Beats (0 = cut)", 0f, 16f),
                _intensity.CreateSlider("Intensity", 0f, 2f),
                _count.CreateSlider("Count", 0, MaxRays),
                _box.CreateSlider("Box (around camera)", 10f, 300f),
                _height.CreateSlider("Height (top of shafts)", 5f, 80f),
                _width.CreateSlider("Width", 0.2f, 10f),
                _forwardScatter.CreateSlider("Forward Scatter (toward light)", 0f, 1f),
                _cycle.CreateSlider("Cycle (come and go)", 0f, 1f),
                _streaks.CreateSlider("Streaks", 0f, 1f),
                _color.CreateElement("Color"));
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

            const string id = MidiPrefix + "Rays";
            var pressed = new Param<bool>(false);

            // A press flips the setting, so the pad never disagrees with the checkbox.
            pressed.Changed += value =>
            {
                if (value) _on.Set(!_on.Get());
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
