using System.Linq;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// The MPD218 as on the desk: 16 pads of one pad bank and 6 knobs of one knob bank, chosen apart because the
    /// hardware switches them apart. It follows the hardware to the bank that last sent. Right-click a pad or knob to
    /// rename it, learn it (then click the UI it should play) or clear it.
    /// </summary>
    public sealed class Mpd218Panel : IConsolePanel
    {
        private readonly ConsoleMidi _midi;
        private PadGrid _pads;
        private VisualElement _knobs;
        private SegmentedControl _padBanks;
        private SegmentedControl _knobBanks;
        private StatusItem _input;
        private int _padBank;
        private int _knobBank;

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
            // Flat pads, just tall enough for their number, note and label.
            _pads = new PadGrid(Mpd218.PadGridSize, Mpd218.PadGridSize) { HeightRatio = 0.48f };
            _pads.PadPressed += OnPadPressed;
            _pads.PadContextRequested += OnPadContext;
            for (var index = 0; index < _pads.Count; index++)
            {
                var pad = index;
                MidiSwapDrag.Attach(_midi, _pads[index], "mpd-pad",
                    () => Mpd218.CreateNoteControl(Mpd218.GetPadNote(_padBank, pad)));
            }

            _knobBanks = new SegmentedControl(Enumerable.Range(0, Mpd218.KnobBankCount)
                .Select(bank => (bank.ToString(), $"Knob {bank + 1}")), _knobBank.ToString());
            _knobBanks.ValueChanged += value => SetKnobBank(int.Parse(value));
            _knobs = ConsoleUi.KnobRow();

            // The hint gives way (cut) when the panel is narrow; its full text is the tooltip.
            var hint = ConsoleUi.Label("右クリックで名前・Learn", "kc-dim", "kc-small");
            hint.tooltip = hint.text;
            hint.style.flexShrink = 1f;
            hint.style.minWidth = 0f;
            hint.style.overflow = Overflow.Hidden;
            hint.style.textOverflow = TextOverflow.Ellipsis;
            hint.style.whiteSpace = WhiteSpace.NoWrap;
            hint.style.marginLeft = 8f;
            _input = new StatusItem("入力");
            var status = ConsoleUi.Row(_input);
            status.style.marginBottom = 4;
            var padHeader = ConsoleUi.Row(_padBanks, ConsoleUi.Spacer(), hint, SwapToggle.Create());
            padHeader.style.marginBottom = 4;
            var knobHeader = ConsoleUi.Row(_knobBanks);
            knobHeader.style.marginTop = 8;
            knobHeader.style.marginBottom = 4;
            var root = ConsoleUi.Stack(status, padHeader, _pads, knobHeader, _knobs);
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

            var connected = _midi.IsConnected(MidiDeviceKind.Mpd218);
            _input.Text = connected ? "入力 接続中" : "入力 未接続";
            _input.SetState(connected ? StatusState.Ok : StatusState.Off);

            for (var index = 0; index < _pads.Count; index++)
            {
                var note = Mpd218.GetPadNote(_padBank, index);
                var action = _midi.FindByNote(note);
                _pads[index].SetAssignment(action?.Label, action?.Color, note);
                _pads[index].EnableInClassList("kc-pad--learning", _midi.LearningControl == Mpd218.CreateNoteControl(note));
            }

            _knobs.Clear();
            for (var index = 0; index < Mpd218.KnobsPerBank; index++)
            {
                var control = Mpd218.CreateCcControl(Mpd218.GetKnobCc(_knobBank, index));
                var action = _midi.Find(control);
                var knob = action is { IsTrigger: false }
                    ? new Knob(action.Parameter, $"K{index + 1} {action.Label}")
                    : EmptyKnob(index);
                knob.AddToClassList("kc-knob--compact");
                knob.EnableInClassList("kc-knob--learning", _midi.LearningControl == control);
                MidiSwapDrag.Attach(_midi, knob, "mpd-knob", () => control);
                knob.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 1) return;

                    ShowMenu(knob, evt.position, control, action, text => knob.BeginRename(text, label => _midi.SetLabel(action, label)));
                    evt.StopPropagation();
                });
                _knobs.Add(knob);
            }
        }

        private static Knob EmptyKnob(int index)
        {
            var knob = new Knob(new ConsoleParameter($"empty{index}", "—", format: _ => "—"), $"K{index + 1}");
            knob.AddToClassList("kc-knob--empty");
            knob.pickingMode = PickingMode.Position;
            ConsoleBind.Clear(knob);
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

        private void OnPadPressed(int index)
        {
            _pads[index].Flash();
            _midi.PressNote(Mpd218.GetPadNote(_padBank, index));
        }

        private void OnPadContext(int index, Vector2 position)
        {
            var control = Mpd218.CreateNoteControl(Mpd218.GetPadNote(_padBank, index));
            ShowPadMenu(_pads[index], position, control, _midi.Find(control) != null);
        }

        // A pad's name and order are in its editor; Learn stays here for speed.
        private void ShowPadMenu(VisualElement from, Vector2 position, MidiControl control, bool assigned)
        {
            ConsoleMenu.Show(from, position, new[]
            {
                new ConsoleMenu.Item("編集…（名前・並び）", () => PadEditor.Show(_midi, from, control), _midi.HasMidi),
                new ConsoleMenu.Item("Learn：次に押したUIを割り当てる", () => _midi.BeginLearn(control), _midi.HasMidi),
                new ConsoleMenu.Item("続けて覚える：押すごとに順に切り替える", () => _midi.BeginLearn(control, true),
                    _midi.HasMidi),
                new ConsoleMenu.Item("割り当てを外す", () => _midi.Unbind(control), assigned && _midi.HasMidi),
            });
        }

        private void ShowMenu(VisualElement from, Vector2 position, MidiControl control, ConsoleMidiAction action,
            System.Action<string> rename)
        {
            var assigned = action != null;
            ConsoleMenu.Show(from, position, new[]
            {
                new ConsoleMenu.Item(assigned ? $"名前を変える（{action.Label}）" : "名前を変える", () => rename(action.Label),
                    assigned),
                new ConsoleMenu.Item("Learn：次に押したUIを割り当てる", () => _midi.BeginLearn(control), _midi.HasMidi),
                new ConsoleMenu.Item("割り当てを外す", () => _midi.Unbind(control), assigned && _midi.HasMidi),
            });
        }

        // The hardware switches banks without telling; show the bank that just sent.
        private void OnReceived(ConsoleMidiAction action)
        {
            if (_midi.GetControl(action, MidiDeviceKind.Mpd218) is not { } control) return;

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
