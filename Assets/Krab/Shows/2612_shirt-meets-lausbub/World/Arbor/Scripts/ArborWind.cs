using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Wind for the forest: trunks bend downwind and rock, limbs churn, leaves flutter, and gusts roll across the
    /// trees. Sets global shader parameters that the branch, leaf and grass shaders read (<c>ArborWind.hlsl</c>).
    /// A Gust pad blows a strong gust that dies down over a few beats.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArborWind : MonoBehaviour, IShowSettings
    {
        private const string MidiPrefix = "World.Arbor.";
        private const float FallbackBeatsPerSecond = 2f;

        private static readonly int WindParamsId = Shader.PropertyToID("_ArborWindParams");
        private static readonly int WindDirectionId = Shader.PropertyToID("_ArborWindDirection");
        private static readonly int WindStrengthId = Shader.PropertyToID("_ArborWindStrength");

        private readonly PrefsBool _on = new("Arbor Wind", true);
        private readonly PrefsFloat _fadeBeats = new("Arbor Wind Fade Beats", 4f);
        private readonly PrefsFloat _sway = new("Arbor Wind Sway", 2.5f);
        private readonly PrefsFloat _limbs = new("Arbor Wind Limbs", 1.2f);
        private readonly PrefsFloat _speed = new("Arbor Wind Speed", 1f);
        private readonly PrefsFloat _gustiness = new("Arbor Wind Gustiness", 0.7f);
        private readonly PrefsFloat _directionDegrees = new("Arbor Wind Direction", 30f);
        private readonly PrefsFloat _leafFlutter = new("Arbor Wind Leaf Flutter", 0.6f);
        private readonly PrefsFloat _treeHeight = new("Arbor Wind Tree Height", 20f);
        private readonly PrefsFloat _gustBoost = new("Arbor Wind Gust Boost", 2f);
        private readonly PrefsFloat _gustBeats = new("Arbor Wind Gust Beats", 4f);

        private readonly List<string> _midiActionIds = new();

        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private double _lastBeat;
        private float _amount;
        private float _gust;
        private float _time;

        private void Start()
        {
            _lastBeat = CurrentBeat();
            _amount = _on.Get() ? 1f : 0f;
            RegisterMidi();
        }

        private void Update()
        {
            var beat = CurrentBeat();
            var beatDelta = (float)Math.Max(0.0, beat - _lastBeat);
            _lastBeat = beat;

            // Fade Beats 0 starts and stops the wind at once.
            var fadeBeats = _fadeBeats.Get();
            var target = _on.Get() ? 1f : 0f;
            _amount = fadeBeats <= 0f ? target : Mathf.MoveTowards(_amount, target, beatDelta / fadeBeats);

            var gustBeats = _gustBeats.Get();
            _gust = gustBeats <= 0f ? 0f : Mathf.MoveTowards(_gust, 0f, beatDelta / gustBeats);

            // A gust also hurries the motion along, so it reads as a rush rather than a bigger lean.
            var strength = _amount * (1f + _gustBoost.Get() * _gust * _gust);
            _time += Time.deltaTime * _speed.Get() * (1f + _gust);

            var radians = _directionDegrees.Get() * Mathf.Deg2Rad;
            Shader.SetGlobalVector(WindParamsId,
                new Vector4(_sway.Get() * strength, _limbs.Get() * strength, _time, Mathf.Max(1f, _treeHeight.Get())));
            Shader.SetGlobalVector(WindDirectionId,
                new Vector4(Mathf.Sin(radians), Mathf.Cos(radians), _gustiness.Get(), _leafFlutter.Get() * strength));
            Shader.SetGlobalFloat(WindStrengthId, strength);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Shader.SetGlobalVector(WindParamsId, Vector4.zero);
            Shader.SetGlobalVector(WindDirectionId, Vector4.zero);
            Shader.SetGlobalFloat(WindStrengthId, 0f);
        }

        public string SettingsTitle => "Arbor Wind";

        public VisualElement CreateSettings(SettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Wind", MidiPrefix + "Wind", "Wind On / Off"),
                ui.Slider(_fadeBeats, "Fade Beats (0 = cut)", 0f, 16f),
                ui.Button("Gust", Gust, MidiPrefix + "Gust", "Gust"),
                ui.Slider(_gustBoost, "Gust Boost", 0f, 6f),
                ui.Slider(_gustBeats, "Gust Beats (dies down over)", 0f, 16f),
                ui.Slider(_sway, "Sway (treetop lean, m)", 0f, 10f),
                ui.Slider(_limbs, "Limbs (branch motion, m)", 0f, 5f),
                ui.Slider(_speed, "Speed", 0f, 4f),
                ui.Slider(_gustiness, "Gustiness (0 = steady)", 0f, 1f),
                ui.Slider(_directionDegrees, "Direction (degrees)", 0f, 360f),
                ui.Slider(_leafFlutter, "Leaf Flutter", 0f, 3f),
                ui.Slider(_treeHeight, "Tree Height (bend scale, m)", 5f, 60f));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
        }

        private void Gust() => _gust = 1f;

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            // A press flips the setting, so the pad never disagrees with the checkbox.
            Register("Wind", () => _on.Set(!_on.Get()));
            Register("Gust", Gust);
        }

        private void Register(string name, Action onPress)
        {
            var id = MidiPrefix + name;
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) onPress();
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
