using System.Linq;
using Krab.Common.Midi.Core;
using Krab.Common.Views;
using UnityEngine.UIElements;

namespace Krab.Labs.VideoPlayback
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class VideoPlaybackLayer
    {
        private const float CueButtonWidth = 40f;

        public string SettingsTitle => "Video Playback";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => _error ?? $"Clip: {(_openedPath == null ? "(none)" : ClipName(_openedPath))}"),
                ui.Label(() => _player && _player.isValid
                    ? $"{_player.frameWidth}x{_player.frameHeight} {_player.codecType} " +
                      $"{_position:0.00} / {_player.streamDuration:0.00} s"
                    : "Folders: StreamingAssets/Private/Labs/VideoPlayback, StreamingAssets/Krab/Labs/VideoPlayback"),
                ui.Row(
                    ui.Button("◀ Prev", () => Step(-1)),
                    ui.Button("Next ▶", () => Step(1)),
                    ui.Button("Rescan", Rescan),
                    MidiButton(ui, "Prev", "Prev Clip"),
                    MidiButton(ui, "Next", "Next Clip")),
                ui.Text(_externalFolder, "External Folder"),
                ui.Toggle(_syncToBeat, "Sync To Beat"),
                ui.Slider(_loopBeats, "Loop Beats (sync)", 1f, 64f),
                ui.Slider(_speed, "Speed (free)", 0f, 4f),
                ui.Row(ui.Toggle(_reverse, "Reverse"), MidiButton(ui, "Reverse", "Reverse")),
                ui.Row(Enumerable.Range(0, CueCount).Select(index => CueButton(ui, index)).ToArray()),
                ui.Toggle(_cover, "Cover (off = fit inside)"),
                ui.Slider(_opacity, "Opacity", 0f, 1f));
        }

        private VisualElement CueButton(ISettingsUi ui, int index)
        {
            var button = ui.Button($"{index + 1}", () => Cue(index));
            button.style.width = CueButtonWidth;
            return ui.Column(button, MidiButton(ui, $"Cue.{index + 1}", $"Cue {index + 1}"));
        }

        private VisualElement MidiButton(ISettingsUi ui, string name, string displayName)
        {
            return _midiUi == null ? ui.Space() : _midiUi.CreateButton(ui, MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            for (var i = 0; i < CueCount; i++)
            {
                var index = i;
                RegisterPress($"Cue.{index + 1}", () => Cue(index));
            }

            RegisterPress("Prev", () => Step(-1));
            RegisterPress("Next", () => Step(1));

            // A press flips the direction, so the pad never disagrees with the checkbox.
            RegisterPress("Reverse", () => _reverse.Set(!_reverse.Get()));
        }

        private void RegisterPress(string name, System.Action onPress)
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
