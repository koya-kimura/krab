using System.Linq;
using Krab.Common.Looping.Core;
using Krab.Common.Looping.Midi;
using Krab.Console.Prefs;
using Krab.ShapeSynth.Core.Presets;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.Performance
{
    /// <summary>The same loopers and preset triggers as <see cref="CreateElement"/>, built for the console.</summary>
    public sealed partial class ShapeSynthPerformance : IConsoleSettings
    {
        public string SettingsTitle => "Performance";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                BuildLoopersConsole(ui),
                ui.Dynamic(() => _looperError != null, () => ErrorLabel(ui, () => _looperError)),
                ui.Dynamic(() => _userPresetRevision, () => BuildUserPresetRowsConsole(ui)),
                ui.Dynamic(() => _error != null, () => ErrorLabel(ui, () => _error)));
        }

        private static VisualElement ErrorLabel(ConsoleSettingsUi ui, System.Func<string> text)
        {
            if (text() == null) return null;

            var label = ui.Label(() => text() ?? string.Empty);
            label.style.color = ErrorColor;
            return label;
        }

        private VisualElement BuildLoopersConsole(ConsoleSettingsUi ui)
        {
            var rows = new VisualElement[LooperCount];
            for (var slot = 0; slot < LooperCount; slot++) rows[slot] = BuildLooperRow(ui, slot);

            return ui.Fold("Loopers", rows);
        }

        private VisualElement BuildLooperRow(ConsoleSettingsUi ui, int slot)
        {
            var number = slot + 1;
            return ui.Row(
                ui.Label($"Loop {number}"),
                ui.Label(() => LooperStatus(slot)),
                ui.Button("Cycle", () => Loopers.Cycle(slot), LooperBankMidi.CycleActionId(LooperActionPrefix, slot),
                    $"Loop {number}"),
                ui.Button("Clear", () => Loopers.Clear(slot), LooperBankMidi.ClearActionId(LooperActionPrefix, slot),
                    $"Clear Loop {number}"),
                ui.Toggle($"Loop {number} BPM Sync", () => IsLoopBpmSynced(slot),
                    synced => SetLoopBpmSync(slot, synced)));
        }

        private string LooperStatus(int slot)
        {
            var state = Loopers.GetState(slot);
            var title = state switch
            {
                EventLooperState.Recording => "Recording → Play",
                EventLooperState.Playing => "Playing → Clear",
                _ => "Record"
            };
            var unit = IsLoopBpmSynced(slot) ? "beats" : "s";
            return state == EventLooperState.Recording
                ? $"{title} · {Loopers.GetEventCount(slot)} events"
                : $"{title} · {Loopers.GetEventCount(slot)} events · {Loopers.GetDuration(slot):0.###} {unit}";
        }

        /// <summary>One tab per group, as <see cref="BuildUserPresetRows"/>; rebuilt when presets or names change.</summary>
        private VisualElement BuildUserPresetRowsConsole(ConsoleSettingsUi ui)
        {
            if (_userPresets.Count == 0) return ui.Label("No presets yet. Save one in the Preset Editor.");

            var groups = _userPresets
                .Select(document => (Path: PresetPath.Parse(document.Name), Document: document))
                .GroupBy(entry => entry.Path.Group)
                .OrderBy(group => group.Key.Length == 0)
                .ThenBy(group => group.Key, System.StringComparer.Ordinal)
                .Select(group => (Name: group.Key.Length == 0 ? UngroupedTab : group.Key, Entries: group
                    .OrderBy(entry => entry.Path.Title, System.StringComparer.Ordinal)
                    .ThenBy(entry => entry.Document.Id, System.StringComparer.Ordinal)
                    .ToList()))
                .ToList();
            var pages = groups
                .Select(group => (group.Name, (System.Func<VisualElement>)(() => ui.Column(group.Entries
                    .Select(entry => PresetRowConsole(ui, entry.Document.Id, entry.Path))
                    .ToArray()))))
                .ToArray();
            return ui.Tabs(pages);
        }

        private VisualElement PresetRowConsole(ConsoleSettingsUi ui, string presetId, PresetPath path)
        {
            var name = path.ToString();
            return ui.Row(
                ui.Label(path.Title),
                ui.Button("Trigger", () => TriggerUserPreset(presetId), MidiActionId(presetId), name),
                ui.Toggle("Hold", () => IsHeld(presetId), held =>
                {
                    if (held)
                        StartHold(presetId);
                    else
                        EndHold(presetId);
                }, MidiHoldActionId(presetId), name + " (Hold)"));
        }
    }
}
