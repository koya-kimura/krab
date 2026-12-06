using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Depth of field for the forest through URP's Bokeh post-processing on this layer's camera. Focus sits at a
    /// near or a far distance; the rack pad pulls focus between them over a few beats.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArborFocus : MonoBehaviour, IShowSettings
    {
        private const string MidiPrefix = "World.Arbor.";
        private const float FallbackBeatsPerSecond = 2f;
        private const float DustBlurScale = 0.01f;

        private static readonly int FocusParamsId = Shader.PropertyToID("_ArborFocusParams");

        [SerializeField] private Volume _volume;

        private readonly PrefsBool _on = new("Arbor Focus", true);
        private readonly PrefsBool _focusFar = new("Arbor Focus Far", false);
        private readonly PrefsFloat _nearDistance = new("Arbor Focus Near Distance", 10f);
        private readonly PrefsFloat _farDistance = new("Arbor Focus Far Distance", 40f);
        private readonly PrefsFloat _rackBeats = new("Arbor Focus Rack Beats", 2f);
        private readonly PrefsFloat _aperture = new("Arbor Focus Aperture", 1.4f);
        private readonly PrefsFloat _focalLength = new("Arbor Focus Focal Length", 150f);

        private readonly List<string> _midiActionIds = new();

        private DepthOfField _depthOfField;
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private double _lastBeat;
        private float _rack;

        private void Start()
        {
            // The profile getter clones the shared asset, so edits here never touch the saved profile.
            if (!_volume || !_volume.profile.TryGet(out _depthOfField))
                Debug.LogError($"{nameof(ArborFocus)} requires a {nameof(Volume)} with {nameof(DepthOfField)}.", this);

            _lastBeat = CurrentBeat();
            _rack = _focusFar.Get() ? 1f : 0f;
            RegisterMidi();
        }

        private void Update()
        {
            var beat = CurrentBeat();
            var beatDelta = (float)Math.Max(0.0, beat - _lastBeat);
            _lastBeat = beat;

            var rackBeats = _rackBeats.Get();
            var target = _focusFar.Get() ? 1f : 0f;
            _rack = rackBeats <= 0f ? target : Mathf.MoveTowards(_rack, target, beatDelta / rackBeats);
            var distance = Mathf.Lerp(_nearDistance.Get(), _farDistance.Get(), Mathf.SmoothStep(0f, 1f, _rack));
            var aperture = Mathf.Max(0.1f, _aperture.Get());
            var focalLength = Mathf.Max(1f, _focalLength.Get());
            var on = _on.Get();

            Shader.SetGlobalVector(FocusParamsId,
                new Vector4(distance, focalLength / aperture * DustBlurScale, on ? 1f : 0f, 0f));
            if (_depthOfField == null) return;

            _depthOfField.active = on;
            _depthOfField.mode.Override(DepthOfFieldMode.Bokeh);
            _depthOfField.focusDistance.Override(distance);
            _depthOfField.aperture.Override(aperture);
            _depthOfField.focalLength.Override(focalLength);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
        }

        /// <summary>The f-number: lower blurs more outside the focus.</summary>
        public float Aperture
        {
            get => _aperture.Get();
            set => _aperture.Set(value);
        }

        public Volume Volume
        {
            get => _volume;
            set => _volume = value;
        }

        public string SettingsTitle => "Arbor Focus";

        public VisualElement CreateSettings(SettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Depth Of Field", MidiPrefix + "Focus", "Depth Of Field On / Off"),
                ui.Toggle(_focusFar, "Focus Far (rack)", MidiPrefix + "Rack", "Rack Focus"),
                ui.Slider(_nearDistance, "Near Distance", 0.5f, 50f),
                ui.Slider(_farDistance, "Far Distance", 1f, 300f),
                ui.Slider(_rackBeats, "Rack Beats (0 = cut)", 0f, 16f),
                ui.Slider(_aperture, "Aperture (f, low = blurrier)", 1f, 22f),
                ui.Slider(_focalLength, "Focal Length (mm)", 10f, 300f));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            // A press flips the setting, so the pad never disagrees with the checkbox.
            RegisterPress("Focus", () => _on.Set(!_on.Get()));
            RegisterPress("Rack", () => _focusFar.Set(!_focusFar.Get()));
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
