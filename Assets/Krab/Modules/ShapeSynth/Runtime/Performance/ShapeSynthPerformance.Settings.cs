using System;
using System.Linq;
using Krab.Common.Looping.Views;
using Krab.Common.Views;
using Krab.ShapeSynth.Core.Presets;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.Performance
{
    /// <summary>
    /// Settings: the loopers and one Trigger / Hold row per user preset, in tabs by group. The buttons carry their
    /// MIDI action ids, so the console can learn them onto pads; a <see cref="Krab.Common.Midi.Views.IMidiBindingUi"/>
    /// in the scene adds a MIDI settings button to each.
    /// </summary>
    public sealed partial class ShapeSynthPerformance : ISettingsTarget
    {
        public string SettingsTitle => "Performance";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                LooperBankUi.Create(ui, Loopers, slot => IsLoopBpmSynced(slot) ? "beats" : "s", LooperActionPrefix,
                    _midiUi, slot => ui.Toggle($"Loop {slot + 1} BPM Sync", () => IsLoopBpmSynced(slot),
                        synced => SetLoopBpmSync(slot, synced))),
                ui.Dynamic(() => _looperError != null, () => ErrorLabel(ui, () => _looperError)),
                ui.Dynamic(() => _userPresetRevision, () => BuildUserPresetRows(ui)),
                ui.Dynamic(() => _error != null, () => ErrorLabel(ui, () => _error)));
        }

        private static VisualElement ErrorLabel(ISettingsUi ui, Func<string> text)
        {
            if (text() == null) return null;

            var label = ui.Label(() => text() ?? string.Empty);
            label.style.color = ErrorColor;
            return label;
        }

        /// <summary>One tab per group (see <see cref="GroupUserPresets"/>); rebuilt when presets or names change.</summary>
        private VisualElement BuildUserPresetRows(ISettingsUi ui)
        {
            if (_userPresets.Count == 0) return ui.Label("No presets yet. Save one in the Preset Editor.");

            var pages = GroupUserPresets()
                .Select(group => (group.Label, (Func<VisualElement>)(() => ui.Column(group.Entries
                    .Select(entry => PresetRow(ui, entry.Document.Id, entry.Path))
                    .ToArray()))))
                .ToArray();
            return ui.Tabs(pages);
        }

        private VisualElement PresetRow(ISettingsUi ui, string presetId, PresetPath path)
        {
            var name = path.ToString();
            return ui.Row(
                ui.Label(path.Title),
                ui.Button("Trigger", () => TriggerUserPreset(presetId), MidiActionId(presetId), name),
                MidiButton(ui, MidiActionId(presetId), name),
                ui.Toggle("Hold", () => IsHeld(presetId), held =>
                {
                    if (held)
                        StartHold(presetId);
                    else
                        EndHold(presetId);
                }, MidiHoldActionId(presetId), name + " (Hold)"),
                MidiButton(ui, MidiHoldActionId(presetId), name + " (Hold)"));
        }
    }
}
