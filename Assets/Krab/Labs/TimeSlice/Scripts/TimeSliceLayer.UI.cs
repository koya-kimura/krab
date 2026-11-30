using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Krab.Common.Midi.Core;
using PrefsGUI.RosettaUI;
using RosettaUI;
using RosettaUI.UIToolkit.Builder;
using UnityEngine;

namespace Krab.Labs.TimeSlice
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class TimeSliceLayer
    {
        private const float PatternButtonWidth = 80f;

        private static readonly List<string> Patterns = new() { "Gradient", "Odd / Even", "Mirror", "Random" };

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(StatusText),
                UI.Row(
                    Choice("Set", () => Math.Max(0, CurrentSets().IndexOf(_requestedSet)),
                        index => SelectSet(index), CurrentSets()),
                    UI.Button("Restart", Restart),
                    MidiButton("Restart", "Restart")),
                UI.Fold("Slices",
                    _slices.CreateSlider("Slices", 1, MaxSlices),
                    UI.Row(
                        UI.Button("Fewer", () => StepSlices(-1)),
                        UI.Button("More", () => StepSlices(1)),
                        MidiButton("Fewer", "Fewer Slices"),
                        MidiButton("More", "More Slices")),
                    _angle.CreateSlider("Angle", -90f, 90f),
                    _feather.CreateSlider("Feather", 0f, 1f),
                    _sliceStep.CreateElement("Slice Step (double every bar)"),
                    _sliceStepMax.CreateSlider("Slice Step Max", 2, MaxSlices)),
                UI.Fold("Offsets",
                    UI.Row(Enumerable.Range(0, Patterns.Count).Select(PatternButton).ToArray()),
                    _spread.CreateSlider("Spread", 0f, 1f),
                    UI.Row(_reverseOffsets.CreateElement("Reverse"), MidiButton("Reverse", "Reverse Offsets")),
                    UI.Row(_seed.CreateSlider("Seed", 0, 999), UI.Button("Reseed", Reseed),
                        MidiButton("Reseed", "Reseed"))),
                UI.Fold("Playback",
                    _playBeats.CreateSlider("Play Beats (0 = stop)", 0f, 64f),
                    _rangeStart.CreateSlider("Range Start", 0f, 1f),
                    _rangeEnd.CreateSlider("Range End", 0f, 1f),
                    _blendFrames.CreateElement("Blend Frames"),
                    _cover.CreateElement("Cover (off = fit inside)")));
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

        private Element PatternButton(int index)
        {
            return UI.Column(
                UI.Button(Patterns[index], () => _pattern.Set(index)).SetWidth(PatternButtonWidth),
                MidiButton($"Pattern.{index}", $"Pattern {Patterns[index]}"));
        }

        private void Restart() => _playhead = 0.0;

        private void StepSlices(int direction)
        {
            int slices = Mathf.Clamp(_slices.Get(), 1, MaxSlices);
            _slices.Set(Mathf.Clamp(direction > 0 ? slices * 2 : slices / 2, 1, MaxSlices));
        }

        private void Reseed() => _seed.Set(_seed.Get() + 1);

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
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

        // RosettaUI's custom dropdown menu uses a Unity internal interface removed in this Unity version, so opening
        // it throws. Keep Rosetta's value binding and fall back to Unity's default runtime menu (same workaround as
        // ShapeSynthPresetEditor).
        private static DropdownElement Choice(string label, Func<int> read, Action<int> write, List<string> options)
        {
            var element = UI.Dropdown(label, read, write, options);
            element.RegisterUpdateCallback(_ => DisableCustomMenu(element));
            return element;
        }

        private static void DisableCustomMenu(Element element)
        {
            var view = UIToolkitBuilder.Instance.GetUIObj(element);
            if (view == null || view.userData is DropdownElement) return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var type = view.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField("createMenuCallback", flags);
                if (field == null) continue;

                field.SetValue(view, null);
                break;
            }

            // Marks the view as patched; RosettaUI does not use userData on dropdown views.
            view.userData = element;
        }
    }
}
