using System;
using Krab.Common.Looping.Core;
using Krab.Common.Looping.Midi;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using UnityEngine.UIElements;

namespace Krab.Common.Looping.Views
{
    /// <summary>
    /// Settings rows for a looper bank: Cycle and Clear per slot, with the slot's state. Given the MIDI action prefix
    /// (<see cref="LooperBankMidi"/>), the buttons can be learned onto pads; given an <see cref="IMidiBindingUi"/>, each
    /// also gets a MIDI settings button.
    /// </summary>
    public static class LooperBankUi
    {
        /// <param name="durationUnit">The unit shown after a slot's length; slots may use different clocks.</param>
        /// <param name="settingsAccessory">Per-slot settings placed after the status, e.g. a clock switch.</param>
        public static VisualElement Create(ISettingsUi ui, ILooperBank bank, Func<int, string> durationUnit,
            string midiPrefix = null, IMidiBindingUi midiUi = null, Func<int, VisualElement> settingsAccessory = null)
        {
            if (ui == null) throw new ArgumentNullException(nameof(ui));
            if (bank == null) throw new ArgumentNullException(nameof(bank));
            if (durationUnit == null) throw new ArgumentNullException(nameof(durationUnit));

            var rows = new VisualElement[bank.Count];
            for (var slot = 0; slot < bank.Count; slot++)
            {
                var index = slot;
                var name = $"Loop {index + 1}";
                var cycleId = midiPrefix == null ? null : LooperBankMidi.CycleActionId(midiPrefix, index);
                var clearId = midiPrefix == null ? null : LooperBankMidi.ClearActionId(midiPrefix, index);
                var cycle = ui.Button(ButtonTitle(bank.GetState(index)), () => bank.Cycle(index), cycleId, name);
                ui.Every(cycle, () => cycle.text = ButtonTitle(bank.GetState(index)));
                rows[slot] = ui.Row(
                    ui.Label(name),
                    cycle,
                    MidiButton(ui, midiUi, cycleId, name),
                    ui.Button("Clear", () => bank.Clear(index), clearId, $"Clear {name}"),
                    MidiButton(ui, midiUi, clearId, $"Clear {name}"),
                    ui.Label(() => Status(bank, index, durationUnit(index))),
                    settingsAccessory?.Invoke(index) ?? ui.Space());
            }

            return ui.Fold("Loopers", rows);
        }

        private static VisualElement MidiButton(ISettingsUi ui, IMidiBindingUi midiUi, string id, string name) =>
            midiUi == null || id == null ? ui.Space() : midiUi.CreateButton(ui, id, name);

        private static string ButtonTitle(EventLooperState state)
        {
            return state switch
            {
                EventLooperState.Recording => "Recording → Play",
                EventLooperState.Playing => "Playing → Clear",
                _ => "Record"
            };
        }

        private static string Status(ILooperBank bank, int slot, string durationUnit)
        {
            return bank.GetState(slot) == EventLooperState.Recording
                ? $"{bank.GetEventCount(slot)} events · recording"
                : $"{bank.GetEventCount(slot)} events · {bank.GetDuration(slot):0.###} {durationUnit}";
        }
    }
}
