using System.Linq;
using Krab.Common.Midi.Core;
using PrefsGUI.RosettaUI;
using RosettaUI;

namespace Krab.Labs.VideoPlayback
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class VideoPlaybackLayer
    {
        private const float CueButtonWidth = 40f;

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(() => _error ?? $"Clip: {(_openedPath == null ? "(none)" : ClipName(_openedPath))}"),
                UI.Label(() => _player && _player.isValid
                    ? $"{_player.frameWidth}x{_player.frameHeight} {_player.codecType} " +
                      $"{_position:0.00} / {_player.streamDuration:0.00} s"
                    : "Folders: StreamingAssets/Private/Labs/VideoPlayback, StreamingAssets/Krab/Labs/VideoPlayback"),
                UI.Row(
                    UI.Button("◀ Prev", () => Step(-1)),
                    UI.Button("Next ▶", () => Step(1)),
                    UI.Button("Rescan", Rescan),
                    MidiButton("Prev", "Prev Clip"),
                    MidiButton("Next", "Next Clip")),
                _externalFolder.CreateElement("External Folder"),
                _syncToBeat.CreateElement("Sync To Beat"),
                _loopBeats.CreateSlider("Loop Beats (sync)", 1f, 64f),
                _speed.CreateSlider("Speed (free)", 0f, 4f),
                UI.Row(_reverse.CreateElement("Reverse"), MidiButton("Reverse", "Reverse")),
                UI.Row(Enumerable.Range(0, CueCount).Select(CueButton).ToArray()),
                _cover.CreateElement("Cover (off = fit inside)"),
                _opacity.CreateSlider("Opacity", 0f, 1f));
        }

        private Element CueButton(int index)
        {
            return UI.Column(
                UI.Button($"{index + 1}", () => Cue(index)).SetWidth(CueButtonWidth),
                MidiButton($"Cue.{index + 1}", $"Cue {index + 1}"));
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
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
