using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Core;
using Krab.Common.Views;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Labs.TimeSlice
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class TimeSliceLayer
    {
        private const float PatternButtonWidth = 80f;

        private static readonly List<string> Patterns = new() { "Gradient", "Odd / Even", "Mirror", "Random" };

        public string SettingsTitle => "Time Slice";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            // The sets on disk are listed once, when the page is built.
            var sets = CurrentSets();
            return ui.Column(
                ui.Label(StatusText),
                ui.Row(
                    ui.Choice("Set", sets, () => Math.Max(0, sets.IndexOf(_requestedSet)), SelectSet),
                    ui.Button("Restart", Restart),
                    MidiButton(ui, "Restart", "Restart")),
                ui.Fold("Slices",
                    ui.Slider(_slices, "Slices", 1, MaxSlices),
                    ui.Row(
                        ui.Button("Fewer", () => StepSlices(-1)),
                        ui.Button("More", () => StepSlices(1)),
                        MidiButton(ui, "Fewer", "Fewer Slices"),
                        MidiButton(ui, "More", "More Slices")),
                    ui.Slider(_angle, "Angle", -90f, 90f),
                    ui.Slider(_feather, "Feather", 0f, 1f),
                    ui.Toggle(_sliceStep, "Slice Step (double every bar)"),
                    ui.Slider(_sliceStepMax, "Slice Step Max", 2, MaxSlices)),
                ui.Fold("Offsets",
                    ui.Row(Enumerable.Range(0, Patterns.Count).Select(index => PatternButton(ui, index)).ToArray()),
                    ui.Slider(_spread, "Spread", 0f, 1f),
                    ui.Row(ui.Toggle(_reverseOffsets, "Reverse"), MidiButton(ui, "Reverse", "Reverse Offsets")),
                    ui.Row(ui.Slider(_seed, "Seed", 0, 999), ui.Button("Reseed", Reseed),
                        MidiButton(ui, "Reseed", "Reseed"))),
                ui.Fold("Playback",
                    ui.Slider(_playBeats, "Play Beats (0 = stop)", 0f, 64f),
                    ui.Slider(_rangeStart, "Range Start", 0f, 1f),
                    ui.Slider(_rangeEnd, "Range End", 0f, 1f),
                    ui.Toggle(_blendFrames, "Blend Frames"),
                    ui.Toggle(_cover, "Cover (off = fit inside)")));
        }

        private string StatusText()
        {
            if (_error != null) return _error;
            if (_loadProgress < 1f) return $"Loading {_requestedSet} {_loadProgress:P0}";
            if (_frames == null) return "No frames";

            return $"{_requestedSet}: {_frames.Count} frames {_frames.Width}x{_frames.Height} " +
                   $"{_frames.Texture.format}";
        }

        private static List<string> CurrentSets()
        {
            var sets = TimeSliceFrames.ListSets().ToList();
            return sets.Count > 0 ? sets : new List<string> { "(none)" };
        }

        private void SelectSet(int index)
        {
            var sets = TimeSliceFrames.ListSets();
            if (index >= 0 && index < sets.Count) _setName.Set(sets[index]);
        }

        private VisualElement PatternButton(ISettingsUi ui, int index)
        {
            var button = ui.Button(Patterns[index], () => _pattern.Set(index));
            button.style.width = PatternButtonWidth;
            return ui.Column(button, MidiButton(ui, $"Pattern.{index}", $"Pattern {Patterns[index]}"));
        }

        private void Restart() => _playhead = 0.0;

        private void StepSlices(int direction)
        {
            int slices = Mathf.Clamp(_slices.Get(), 1, MaxSlices);
            _slices.Set(Mathf.Clamp(direction > 0 ? slices * 2 : slices / 2, 1, MaxSlices));
        }

        private void Reseed() => _seed.Set(_seed.Get() + 1);

        private VisualElement MidiButton(ISettingsUi ui, string name, string displayName)
        {
            return _midiUi == null ? ui.Space() : _midiUi.CreateButton(ui, MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            for (var i = 0; i < Patterns.Count; i++)
            {
                var index = i;
                RegisterPress($"Pattern.{index}", () => _pattern.Set(index));
            }

            RegisterPress("Restart", Restart);
            RegisterPress("Fewer", () => StepSlices(-1));
            RegisterPress("More", () => StepSlices(1));
            RegisterPress("Reseed", Reseed);

            // A press flips the direction, so the pad never disagrees with the checkbox.
            RegisterPress("Reverse", () => _reverseOffsets.Set(!_reverseOffsets.Get()));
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
