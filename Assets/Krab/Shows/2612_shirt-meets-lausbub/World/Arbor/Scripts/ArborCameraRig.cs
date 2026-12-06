using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Serialization;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Picks one Cinemachine shot at a time and drives every shot from the beat. Dolly shots travel the forest path
    /// (each at its own height, angle and pace); the orbit shot circles the whole forest from outside.
    /// </summary>
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Camera")]
    public sealed class ArborCameraRig : MonoBehaviour, IUiTarget
    {
        private const string MidiPrefix = "World.Arbor.Camera.";
        private const float FallbackBeatsPerSecond = 2f;
        private const float BeatsPerBar = 4f;
        private const int ActivePriority = 10;
        private const float ShotButtonWidth = 80f;

        // Dolly shots first, in the order of the camera children; the last is the orbit.
        private static readonly ShotStyle[] Styles =
        {
            new("Walk", 2.5f, 0f, 0f, 55f, 1f),
            new("Low", 0.6f, -22f, 0f, 75f, 0.7f),
            new("Truck", 4f, 0f, 90f, 40f, 0.6f),
            new("Canopy", 32f, 30f, 0f, 50f, 0.5f),
            new("Orbit", 0f, 0f, 0f, 45f, 1f)
        };

        [SerializeField] private CinemachineBrain _brain;
        [Tooltip("The world being filmed: a component that is an IArborStage (the forest, the city).")]
        [FormerlySerializedAs("_forest")]
        [SerializeField] private MonoBehaviour _stage;
        [SerializeField] private CinemachineCamera[] _shots = Array.Empty<CinemachineCamera>();

        private readonly PrefsInt _shot = new("Arbor Camera Shot", 0);
        private readonly PrefsFloat _loopBeats = new("Arbor Camera Loop Beats", 256f);
        private readonly PrefsFloat _zoom = new("Arbor Camera Zoom", 1f);
        private readonly PrefsFloat _heightOffset = new("Arbor Camera Height Offset", 0f);
        private readonly PrefsFloat _tiltOffset = new("Arbor Camera Tilt Offset", 0f);
        private readonly PrefsFloat _dutch = new("Arbor Camera Dutch", 0f);
        private readonly PrefsFloat _noise = new("Arbor Camera Noise", 0.4f);
        private readonly PrefsFloat _blendSeconds = new("Arbor Camera Blend Seconds", 2f);
        private readonly PrefsInt _autoCutBars = new("Arbor Camera Auto Cut Bars", 0);
        private readonly PrefsFloat _orbitDistance = new("Arbor Camera Orbit Distance", 1.3f);
        private readonly PrefsFloat _orbitElevation = new("Arbor Camera Orbit Elevation", 12f);
        private readonly PrefsFloat _orbitDegreesPerBeat = new("Arbor Camera Orbit Degrees Per Beat", 1f);

        private readonly List<string> _midiActionIds = new();

        private float[] _pathPositions = Array.Empty<float>();
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;
        private double _lastBeat;
        private double _lastCutBeat;
        private float _orbitDegrees;

        private void Start()
        {
            if (!_brain || _stage is not IArborStage || _shots.Length != Styles.Length)
            {
                Debug.LogError($"{nameof(ArborCameraRig)} requires a {nameof(CinemachineBrain)}, an " +
                               $"{nameof(IArborStage)} and {Styles.Length} shots.", this);
                enabled = false;
                return;
            }

            _pathPositions = new float[_shots.Length];
            _lastBeat = CurrentBeat();
            _lastCutBeat = _lastBeat;
            RegisterMidi();
        }

        // Runs before the Brain's LateUpdate, so this frame's settings are what it blends.
        private void Update()
        {
            var beat = CurrentBeat();
            var beatDelta = (float)Math.Max(0.0, beat - _lastBeat);
            _lastBeat = beat;
            UpdateAutoCut(beat);

            var blendSeconds = _blendSeconds.Get();
            _brain.DefaultBlend = blendSeconds <= 0f
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendSeconds);

            var active = ActiveShot;
            var loopBeats = Mathf.Max(1f, _loopBeats.Get());
            for (var i = 0; i < _shots.Length; i++)
            {
                var shot = _shots[i];
                var style = Styles[i];
                shot.Priority = i == active ? ActivePriority : 0;
                shot.Lens.FieldOfView = style.FieldOfView;

                if (shot.TryGetComponent<CinemachineRecomposer>(out var recomposer))
                {
                    recomposer.Tilt = style.Tilt + _tiltOffset.Get();
                    recomposer.Pan = style.Pan;
                    recomposer.Dutch = _dutch.Get();
                    recomposer.ZoomScale = Mathf.Max(0.05f, _zoom.Get());
                }

                if (shot.TryGetComponent<CinemachineBasicMultiChannelPerlin>(out var noise))
                    noise.AmplitudeGain = _noise.Get();

                if (shot.TryGetComponent<CinemachineSplineDolly>(out var dolly))
                {
                    _pathPositions[i] = (_pathPositions[i] + beatDelta * style.Pace / loopBeats) % 1f;
                    dolly.CameraPosition = _pathPositions[i];
                    dolly.SplineOffset = new Vector3(0f, style.Height * HeightScale + _heightOffset.Get(), 0f);
                }

                if (shot.TryGetComponent<CinemachineOrbitalFollow>(out var orbit))
                {
                    _orbitDegrees = (_orbitDegrees + beatDelta * _orbitDegreesPerBeat.Get()) % 360f;
                    orbit.Radius = ((IArborStage)_stage).AreaRadius * _orbitDistance.Get();
                    orbit.HorizontalAxis.Value = Mathf.Repeat(_orbitDegrees + 180f, 360f) - 180f;
                    orbit.VerticalAxis.Value = _orbitElevation.Get();
                }
            }
        }

        private void OnDestroy()
        {
            UnregisterMidi();
        }

        public CinemachineBrain Brain
        {
            get => _brain;
            set => _brain = value;
        }

        /// <summary>The world being filmed; must be an <see cref="IArborStage"/>.</summary>
        public MonoBehaviour Stage
        {
            get => _stage;
            set => _stage = value;
        }

        public CinemachineCamera[] Shots
        {
            get => _shots;
            set => _shots = value;
        }

        public int ShotCount => Styles.Length;
        public int CurrentShot => ActiveShot;

        public float Zoom
        {
            get => _zoom.Get();
            set => _zoom.Set(value);
        }

        public float HeightOffset
        {
            get => _heightOffset.Get();
            set => _heightOffset.Set(value);
        }

        public float TiltOffset
        {
            get => _tiltOffset.Get();
            set => _tiltOffset.Set(value);
        }

        /// <summary>Scales each shot's own height above the path (0 keeps every shot on the path), per world.</summary>
        public float HeightScale { get; set; } = 1f;

        public float Dutch
        {
            get => _dutch.Get();
            set => _dutch.Set(value);
        }

        public float Noise
        {
            get => _noise.Get();
            set => _noise.Set(value);
        }

        public float BlendSeconds
        {
            get => _blendSeconds.Get();
            set => _blendSeconds.Set(value);
        }

        public float LoopBeats
        {
            get => _loopBeats.Get();
            set => _loopBeats.Set(value);
        }

        public string ShotName(int index) => Styles[index].Name;

        public void Select(int index) => SelectShot(Mathf.Clamp(index, 0, Styles.Length - 1));

        public void Next() => NextShot();

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(() => $"Shot: {Styles[ActiveShot].Name}"),
                UI.Row(Enumerable.Range(0, Styles.Length).Select(ShotButton).ToArray()),
                UI.Row(UI.Button("Next Shot", NextShot), MidiButton("Next", "Next Shot")),
                _zoom.CreateSlider("Zoom (< 1 close, > 1 wide)", 0.3f, 2.5f),
                _heightOffset.CreateSlider("Height Offset", -5f, 60f),
                _tiltOffset.CreateSlider("Tilt Offset (- up, + down)", -45f, 45f),
                _dutch.CreateSlider("Dutch (roll)", -45f, 45f),
                _noise.CreateSlider("Handheld Noise", 0f, 3f),
                _loopBeats.CreateSlider("Loop Beats (path once around)", 16f, 4096f),
                _blendSeconds.CreateSlider("Blend Seconds (0 = cut)", 0f, 8f),
                _autoCutBars.CreateSlider("Auto Cut Bars (0 = off)", 0, 32),
                UI.Fold("Orbit",
                    _orbitDistance.CreateSlider("Distance (x area)", 0.3f, 3f),
                    _orbitElevation.CreateSlider("Elevation", -10f, 80f),
                    _orbitDegreesPerBeat.CreateSlider("Degrees Per Beat", -10f, 10f)));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] IMidiBindingUi midiUi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private int ActiveShot => Mathf.Clamp(_shot.Get(), 0, Styles.Length - 1);

        private void UpdateAutoCut(double beat)
        {
            var bars = _autoCutBars.Get();
            if (bars <= 0 || beat - _lastCutBeat < bars * BeatsPerBar) return;

            NextShot();
        }

        private void SelectShot(int index)
        {
            _shot.Set(index);
            _lastCutBeat = CurrentBeat();
        }

        private void NextShot() => SelectShot((ActiveShot + 1) % Styles.Length);

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private Element ShotButton(int index)
        {
            return UI.Column(
                UI.Button(Styles[index].Name, () => SelectShot(index)).SetWidth(ShotButtonWidth),
                MidiButton($"Shot.{index}", $"Shot {Styles[index].Name}"));
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            for (var i = 0; i < Styles.Length; i++)
            {
                var index = i;
                RegisterPress($"Shot.{index}", () => SelectShot(index));
            }

            RegisterPress("Next", NextShot);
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

        /// <summary>A shot's framing: height above the path, tilt (+ down), pan (+ right), lens and pace.</summary>
        private readonly struct ShotStyle
        {
            public ShotStyle(string name, float height, float tilt, float pan, float fieldOfView, float pace)
            {
                Name = name;
                Height = height;
                Tilt = tilt;
                Pan = pan;
                FieldOfView = fieldOfView;
                Pace = pace;
            }

            public string Name { get; }

            public float Height { get; }

            public float Tilt { get; }

            public float Pan { get; }

            public float FieldOfView { get; }

            public float Pace { get; }
        }
    }
}
