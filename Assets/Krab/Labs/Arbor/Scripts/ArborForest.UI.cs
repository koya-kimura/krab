using System;
using System.Linq;
using Krab.Common.Midi.Core;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;

namespace Krab.Labs.Arbor
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class ArborTree
    {
        private const float PresetButtonWidth = 90f;
        private const int MaxIterations = 10;

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(StatusText),
                UI.Row(ArborPresets.All.Select((_, index) => PresetButton(index)).ToArray()),
                UI.Row(
                    UI.Button("Regrow", Regrow),
                    MidiButton("Regrow", "Regrow"),
                    UI.Button("Next Preset", NextPreset),
                    MidiButton("NextPreset", "Next Preset")),
                UI.Fold("Grammar",
                    _iterations.CreateSlider("Iterations", 0, MaxIterations),
                    _seed.CreateSlider("Seed", 0, 999),
                    _angle.CreateSlider("Angle", 0f, 90f),
                    _angleJitter.CreateSlider("Angle Jitter", 0f, 1f),
                    _twist.CreateSlider("Twist (roll each branch)", 0f, 1f),
                    _tropism.CreateSlider("Tropism (+ droop, - lift)", -0.3f, 0.3f)),
                UI.Fold("Shape",
                    _stepLength.CreateSlider("Step Length", 0.1f, 3f),
                    _baseRadius.CreateSlider("Base Radius", 0.01f, 1f),
                    _widthDecay.CreateSlider("Width Decay (!)", 0.3f, 1f),
                    _tipScale.CreateSlider("Tip Scale", 0f, 1f),
                    _sides.CreateSlider("Sides", MinSides, MaxSides),
                    _color.CreateElement("Color")),
                UI.Fold("Growth",
                    _growBeats.CreateSlider("Grow Beats (0 = full)", 0f, 128f),
                    _holdBeats.CreateSlider("Hold Beats", 0f, 64f),
                    _loop.CreateElement("Loop"),
                    _reseedOnRegrow.CreateElement("Reseed On Regrow")));
        }

        private string StatusText()
        {
            var preset = ArborPresets.All[Mathf.Clamp(_preset.Get(), 0, ArborPresets.All.Count - 1)];
            return $"{preset.Name}: {_segments.Count:N0} segments, growth {_growth:P0}";
        }

        private Element PresetButton(int index)
        {
            return UI.Button(ArborPresets.All[index].Name, () => SelectPreset(index)).SetWidth(PresetButtonWidth);
        }

        // A preset also loads its own iterations and angle, since grammars only look right near those.
        private void SelectPreset(int index)
        {
            var preset = ArborPresets.All[index];
            _preset.Set(index);
            _iterations.Set(preset.Iterations);
            _angle.Set(preset.AngleDegrees);
            Regrow();
        }

        private void NextPreset() => SelectPreset((Mathf.Clamp(_preset.Get(), 0, ArborPresets.All.Count - 1) + 1) %
                                                  ArborPresets.All.Count);

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            RegisterPress("Regrow", Regrow);
            RegisterPress("NextPreset", NextPreset);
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
