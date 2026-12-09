using Krab.Common.Views;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Midi.Devices.Mpd218
{
    /// <summary>
    /// An on-screen MPD218 using the same adapter as the hardware, including MIDI Learn.
    /// The bank selectors only mirror the hardware's Pad Bank / Ctrl Bank buttons, which send no MIDI.
    /// </summary>
    [SettingsCategory("MIDI/Devices", 101)]
    public sealed class Mpd218Simulator : MonoBehaviour, ISettingsTarget
    {
        private const float PadWidth = 64f;
        private const float PadHeight = 48f;

        private static readonly Color OffPadColor = new(0.13f, 0.13f, 0.13f);
        private static readonly Color PressedPadColor = new(0.85f, 0.15f, 0.12f);

        private IMpd218Surface _surface;
        private int _padBank;
        private int _knobBank;

        [Inject]
        public void Construct(IMpd218Surface surface)
        {
            _surface = surface;
        }

        public string SettingsTitle => "MPD218 Simulator";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            if (_surface == null) return ui.Label("MPD218 simulator: MIDI surface unavailable");

            var padBanks = new string[Mpd218.PadBankCount];
            for (var i = 0; i < padBanks.Length; i++) padBanks[i] = Mpd218.GetPadBankName(i);
            var knobBanks = new string[Mpd218.KnobBankCount];
            for (var i = 0; i < knobBanks.Length; i++) knobBanks[i] = (i + 1).ToString();

            return ui.Column(
                ui.Choice("Pad Bank", padBanks, () => _padBank, bank => _padBank = bank),
                ui.Dynamic(() => _padBank, () => CreatePads(ui, _padBank)),
                ui.Choice("Ctrl Bank", knobBanks, () => _knobBank, bank => _knobBank = bank),
                ui.Dynamic(() => _knobBank, () => CreateKnobs(ui, _knobBank)),
                ui.Label("Pad LED colors are shown here only; the hardware lights pads by itself."));
        }

        private VisualElement CreatePads(ISettingsUi ui, int bank)
        {
            var rows = new VisualElement[Mpd218.PadGridSize];
            for (var row = 0; row < Mpd218.PadGridSize; row++)
            {
                var y = Mpd218.PadGridSize - 1 - row;
                var pads = new VisualElement[Mpd218.PadGridSize];
                for (var x = 0; x < Mpd218.PadGridSize; x++)
                {
                    var index = y * Mpd218.PadGridSize + x;
                    var note = Mpd218.GetPadNote(bank, index);
                    pads[x] = SimulatorSurface.Pad(ui, $"{Mpd218.GetPadBankName(bank)}{index + 1}", () =>
                        {
                            _surface.Adapter.OnNoteOn(note, 1f);
                            _surface.Adapter.OnNoteOff(note);
                        }, PadWidth, PadHeight,
                        () => _surface.Adapter.IsNotePressed(note) ? PressedPadColor : _surface.GetPadColor(note),
                        OffPadColor);
                }

                rows[row] = SimulatorSurface.Line(pads);
            }

            return ui.Column(rows);
        }

        private VisualElement CreateKnobs(ISettingsUi ui, int bank)
        {
            var knobs = new VisualElement[Mpd218.KnobsPerBank];
            for (var i = 0; i < knobs.Length; i++)
            {
                var cc = Mpd218.GetKnobCc(bank, i);
                knobs[i] = ui.Slider($"K{i + 1} (CC {cc})", () => _surface.Adapter.GetCcValue(cc),
                    value => _surface.Adapter.OnControlChange(cc, value), 0f, 1f);
            }

            return ui.Column(knobs);
        }
    }
}
