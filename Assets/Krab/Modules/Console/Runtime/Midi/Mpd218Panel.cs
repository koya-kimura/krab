using System.Linq;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// The MPD218 as on the desk: 16 pads of one pad bank and 6 knobs of one knob bank, chosen apart because the
    /// hardware switches them apart. It follows the hardware to the bank that last sent, and with ✎ on a pad press
    /// renames the pad instead of firing it.
    /// </summary>
    public sealed class Mpd218Panel : IConsolePanel
    {
        private readonly ConsoleMidi _midi;
        private PadGrid _pads;
        private VisualElement _knobs;
        private SegmentedControl _padBanks;
        private SegmentedControl _knobBanks;
        private Button _editButton;
        private int _padBank;
        private int _knobBank;
        private bool _editing;

        public Mpd218Panel(ConsoleMidi midi)
        {
            _midi = midi;
        }

        public string Id => ConsoleMidi.PadsPanelId;
        public string Title => Mpd218.ProductName;
        public string Icon => "▦";
        public bool Scrollable => true;

        public VisualElement CreateContent()
        {
            _padBanks = new SegmentedControl(Enumerable.Range(0, Mpd218.PadBankCount)
                .Select(bank => (bank.ToString(), "Pad " + Mpd218.GetPadBankName(bank))), _padBank.ToString());
            _padBanks.ValueChanged += value => SetPadBank(int.Parse(value));
            _editButton = ConsoleUi.Button("✎ ラベル", ToggleEditing, "kc-button--small");
            _editButton.tooltip = "オンの間はパッドを押すとラベルを書き換える（Enterで確定、Escで取り消し）";
            _pads = new PadGrid(Mpd218.PadGridSize, Mpd218.PadGridSize);
            _pads.PadPressed += OnPadPressed;
            _knobBanks = new SegmentedControl(Enumerable.Range(0, Mpd218.KnobBankCount)
                .Select(bank => (bank.ToString(), $"Knob {bank + 1}")), _knobBank.ToString());
            _knobBanks.ValueChanged += value => SetKnobBank(int.Parse(value));
            _knobs = ConsoleUi.KnobRow();

            var padHeader = ConsoleUi.Row(_padBanks, ConsoleUi.Spacer(), _editButton);
            padHeader.style.marginBottom = 6;
            var knobHeader = ConsoleUi.Row(_knobBanks);
            knobHeader.style.marginTop = 8;
            knobHeader.style.marginBottom = 4;
            var root = ConsoleUi.Stack(padHeader, _pads, knobHeader, _knobs);
            root.RegisterCallback<AttachToPanelEvent>(_ => Follow(true));
            root.RegisterCallback<DetachFromPanelEvent>(_ => Follow(false));
            Refresh();
            return root;
        }

        private void Follow(bool follow)
        {
            _midi.Changed -= Refresh;
            _midi.Received -= OnReceived;
            if (!follow) return;

            _midi.Changed += Refresh;
            _midi.Received += OnReceived;
            Refresh();
        }

        private void Refresh()
        {
            if (_pads == null) return;

            for (var index = 0; index < _pads.Count; index++)
            {
                var note = Mpd218.GetPadNote(_padBank, index);
                var action = _midi.FindByNote(note);
                _pads[index].SetAssignment(action?.Label, action?.Color, note);
            }

            _knobs.Clear();
            for (var index = 0; index < Mpd218.KnobsPerBank; index++)
            {
                var action = _midi.FindByCc(Mpd218.GetKnobCc(_knobBank, index));
                var knob = action is { IsTrigger: false }
                    ? new Knob(action.Parameter, $"K{index + 1} {action.Label}")
                    : EmptyKnob(index);
                knob.AddToClassList("kc-knob--compact");
                _knobs.Add(knob);
            }
        }

        private static Knob EmptyKnob(int index)
        {
            var knob = new Knob(new ConsoleParameter($"empty{index}", "—", format: _ => "—"), $"K{index + 1}");
            knob.AddToClassList("kc-knob--empty");
            knob.SetEnabled(false);
            return knob;
        }

        private void SetPadBank(int bank)
        {
            if (bank == _padBank) return;

            _padBank = bank;
            _padBanks.SetValueWithoutNotify(bank.ToString());
            Refresh();
        }

        private void SetKnobBank(int bank)
        {
            if (bank == _knobBank) return;

            _knobBank = bank;
            _knobBanks.SetValueWithoutNotify(bank.ToString());
            Refresh();
        }

        private void ToggleEditing()
        {
            _editing = !_editing;
            ConsoleUi.SetOn(_editButton, _editing);
            _pads.EnableInClassList("kc-pad-grid--editing", _editing);
        }

        private void OnPadPressed(int index)
        {
            var note = Mpd218.GetPadNote(_padBank, index);
            if (!_editing)
            {
                _pads[index].Flash();
                _midi.PressNote(note);
                return;
            }

            var action = _midi.FindByNote(note);
            if (action != null) _pads[index].BeginEdit(action.Label, text => _midi.SetLabel(action, text));
        }

        // The hardware switches banks without telling; show the bank that just sent.
        private void OnReceived(ConsoleMidiAction action)
        {
            if (_midi.GetControl(action) is not { } control) return;

            if (action.IsTrigger && Mpd218.TryGetPad(control.Number, out var padBank, out var padIndex))
            {
                SetPadBank(padBank);
                _pads[padIndex].Flash();
            }
            else if (!action.IsTrigger && Mpd218.TryGetKnob(control.Number, out var knobBank, out _))
            {
                SetKnobBank(knobBank);
            }
        }
    }
}
