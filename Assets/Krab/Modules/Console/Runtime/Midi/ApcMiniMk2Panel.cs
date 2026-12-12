using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// The APC mini mk2 as on the desk: the 8×8 pads of the page its side buttons chose, and its 9 faders. Pads are
    /// bound per page; the faders are bound once, the same on every page. It follows the hardware's page; the page
    /// buttons here turn it as the side buttons do. Under each channel fader its track button (the fader mode
    /// on/off, lit while on) and the mode it switches
    /// to. Each pad is filled as the hardware's LED is lit now (its color and brightness, dark where nothing is bound).
    /// Right-click a pad or a fader's name to rename it, learn it (then click the UI it should play) or clear it.
    /// </summary>
    public sealed class ApcMiniMk2Panel : IConsolePanel
    {
        private const long PollMs = 100;
        // Faster than the hardware's LEDs are sent (15 per second), so the pads keep up with them.
        private const long LedPollMs = 33;
        // Two lines of the small font: a fader's name is cut there (the whole name is its tooltip), so every column is
        // as tall as the others and the faders stay in line however long the names bound to them are.
        private const float FaderLabelHeight = 26f;

        private static readonly string[] ModeNames = { "ミュート", "ランダム" };

        private readonly ConsoleMidi _midi;
        private readonly ConsoleParameter[] _faderValues = new ConsoleParameter[ApcMiniMk2.FaderCount];
        private readonly Label[] _faderLabels = new Label[ApcMiniMk2.FaderCount];
        private readonly Button[] _trackButtons = new Button[ApcMiniMk2.ChannelFaderCount];
        private readonly Button[] _modeButtons = new Button[ApcMiniMk2.ChannelFaderCount];
        private readonly Color?[] _lights = new Color?[ApcMiniMk2.GridSize * ApcMiniMk2.GridSize];
        private PadGrid _pads;
        private SegmentedControl _pages;
        private StatusItem _input;
        private StatusItem _leds;
        private int _page = -1;

        public ApcMiniMk2Panel(ConsoleMidi midi)
        {
            _midi = midi;
        }

        public string Id => ConsoleMidi.ApcPanelId;
        public string Title => ApcMiniMk2.ProductName;
        public string Icon => "▦";
        public bool Scrollable => true;

        private int Page => _midi.Apc?.Adapter.CurrentPage ?? 0;

        public VisualElement CreateContent()
        {
            _input = new StatusItem("入力");
            _leds = new StatusItem("LED");
            var hint = ConsoleUi.Label("右クリックで名前・Learn", "kc-dim", "kc-small");
            hint.tooltip = hint.text;
            hint.style.flexShrink = 1f;
            hint.style.minWidth = 0f;
            hint.style.overflow = Overflow.Hidden;
            hint.style.textOverflow = TextOverflow.Ellipsis;
            hint.style.whiteSpace = WhiteSpace.NoWrap;
            var status = ConsoleUi.Row(_input, _leds, ConsoleUi.Spacer(), hint, SwapToggle.Create());
            status.style.marginBottom = 4;

            // The side buttons: one page each, as on the hardware.
            _pages = new SegmentedControl(Enumerable.Range(0, ApcMiniMk2.PageCount)
                .Select(page => (page.ToString(), $"P{page + 1}")), Page.ToString());
            _pages.ValueChanged += value => _midi.SelectApcPage(int.Parse(value));
            var pageHeader = ConsoleUi.Row(_pages);
            pageHeader.style.marginBottom = 4;

            _pads = new PadGrid(ApcMiniMk2.GridSize, ApcMiniMk2.GridSize) { HeightRatio = 0.48f };
            _pads.PadPressed += OnPadPressed;
            _pads.PadContextRequested += OnPadContext;
            for (var index = 0; index < _pads.Count; index++)
            {
                var pad = index;
                MidiSwapDrag.Attach(_midi, _pads[index], "apc-pad", () => PadControl(pad));
            }

            var faders = ConsoleUi.Row(Enumerable.Range(0, ApcMiniMk2.FaderCount).Select(CreateFader).ToArray());
            faders.style.marginTop = 8;
            faders.style.alignItems = Align.FlexEnd;

            var root = ConsoleUi.Stack(status, pageHeader, _pads, faders);
            root.RegisterCallback<AttachToPanelEvent>(_ => Follow(true));
            root.RegisterCallback<DetachFromPanelEvent>(_ => Follow(false));
            root.schedule.Execute(Poll).Every(PollMs);
            root.schedule.Execute(ShowLeds).Every(LedPollMs);
            Refresh();
            return root;
        }

        private VisualElement CreateFader(int index)
        {
            var value = new ConsoleParameter($"apc.fader{index}", $"F{index + 1}");
            value.SetNormalized(_midi.Apc?.Adapter.GetRawFaderValue(index) ?? 0f, ParameterSource.Code);
            value.Changed += (parameter, source) =>
            {
                if (source == ParameterSource.Ui) _midi.MoveApcFader(index, (float)parameter.Normalized);
            };
            _faderValues[index] = value;

            // Moves the hardware's fader, not a setting: Learn reads its name below, not the fader.
            var fader = new Fader(value, true);
            ConsoleBind.Clear(fader);
            var label = ConsoleUi.Label(string.Empty, "kc-small");
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.height = FaderLabelHeight;
            label.style.flexShrink = 0f;
            label.style.overflow = Overflow.Hidden;
            label.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 1) return;

                var control = ApcMiniMk2.CreateFaderControl(Page, index);
                var action = _midi.Find(control);
                ShowMenu(label, evt.position, control, action, text =>
                    InlineEdit.Begin(label, text, renamed => _midi.SetLabel(action, renamed)));
                evt.StopPropagation();
            });
            _faderLabels[index] = label;

            var column = ConsoleUi.Stack(fader, label);
            MidiSwapDrag.Attach(_midi, column, "apc-fader", () => ApcMiniMk2.CreateFaderControl(Page, index));
            column.style.flexGrow = 1f;
            column.style.flexBasis = 0f;
            column.style.minWidth = 0f;
            column.style.alignItems = Align.Stretch;
            if (index >= ApcMiniMk2.ChannelFaderCount) return column;

            // The track button turns the fader's mode on and off; the mode is chosen under it.
            var surface = _midi.Apc;
            _trackButtons[index] = ConsoleUi.Button($"T{index + 1}", () => surface?.FaderModes.ToggleAssignedMode(index),
                "kc-button--small");
            _modeButtons[index] = ConsoleUi.Button(string.Empty, () =>
            {
                if (surface == null) return;

                var next = (FaderModeAssignment)(((int)surface.FaderModes.GetAssignment(index) + 1) % ModeNames.Length);
                surface.FaderModes.SetAssignment(index, next);
            }, "kc-button--small");
            column.Add(_trackButtons[index]);
            column.Add(_modeButtons[index]);
            return column;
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

        // The hardware turns pages, moves faders and switches modes without the console; catch up here.
        private void Poll()
        {
            var surface = _midi.Apc;
            for (var index = 0; index < ApcMiniMk2.FaderCount; index++)
            {
                var raw = surface?.Adapter.GetRawFaderValue(index) ?? 0f;
                if (Mathf.Abs((float)_faderValues[index].Normalized - raw) > 0.001f)
                    _faderValues[index].SetNormalized(raw, ParameterSource.Code);
            }

            for (var index = 0; index < ApcMiniMk2.ChannelFaderCount; index++)
            {
                var assignment = surface?.FaderModes.GetAssignment(index) ?? FaderModeAssignment.Mute;
                _modeButtons[index].text = ModeNames[(int)assignment];
                ConsoleUi.SetOn(_trackButtons[index], surface != null && surface.FaderModes.IsAssignedModeActive(index));
            }

            SetStatus();
        }

        // The pads lit as the hardware's LEDs are: the colors and brightness it is sent (toggles and choices at 100%
        // while on, 25% while off), dark where nothing is bound. A pad being learnt keeps the console's look.
        private void ShowLeds()
        {
            if (Page != _page) Refresh();

            var surface = _midi.Apc;
            for (var index = 0; index < _pads.Count; index++)
            {
                var control = PadControl(index);
                Color? light = surface == null || _midi.LearningControl == control
                    ? null
                    : ApcMiniMk2LedPalette.ToLitColor(surface.GetPadColor(control.Number));
                if (_lights[index] == light) continue;

                _lights[index] = light;
                _pads[index].SetLight(light);
            }
        }

        private void SetStatus()
        {
            var input = _midi.IsConnected(MidiDeviceKind.ApcMiniMk2);
            _input.Text = input ? "入力 接続中" : "入力 未接続";
            _input.SetState(input ? StatusState.Ok : StatusState.Off);
            var leds = _midi.IsApcLedConnected;
            _leds.Text = leds ? "LED 接続中" : "LED 未接続";
            _leds.SetState(leds ? StatusState.Ok : StatusState.Off);
        }

        private void Refresh()
        {
            if (_pads == null) return;

            _page = Page;
            _pages.SetValueWithoutNotify(_page.ToString());
            for (var index = 0; index < _pads.Count; index++)
            {
                var control = PadControl(index);
                var action = _midi.Find(control);
                _pads[index].SetAssignment(action?.Label, action != null ? _midi.PadColor(action) : null);
                _pads[index].EnableInClassList("kc-pad--learning", _midi.LearningControl == control);
            }

            for (var index = 0; index < ApcMiniMk2.FaderCount; index++)
            {
                var control = ApcMiniMk2.CreateFaderControl(_page, index);
                var action = _midi.Find(control);
                var name = index == ApcMiniMk2.MasterFaderIndex ? "M" : $"F{index + 1}";
                _faderLabels[index].text = action != null ? $"{name} {action.Label}" : name;
                _faderLabels[index].tooltip = _faderLabels[index].text;
                _faderLabels[index].EnableInClassList("kc-dim", action == null);
                _faderLabels[index].EnableInClassList("kc-pad--learning", _midi.LearningControl == control);
            }

            SetStatus();
        }

        // Pads count from the top left on screen, and the rows go down the screen as the hardware's rows go up from
        // its first: laid out as the controller is seen by the show (the other way up was the wrong way round).
        private MidiControl PadControl(int index)
        {
            var x = index % ApcMiniMk2.GridSize;
            var y = index / ApcMiniMk2.GridSize;
            return ApcMiniMk2.CreatePadControl(_page, x, y);
        }

        private void OnPadPressed(int index)
        {
            _pads[index].Flash();
            var control = PadControl(index);
            ApcMiniMk2.TryGetPadPosition(control.Number, out var x, out var y);
            _midi.PressApcPad(x, y);
        }

        private void OnPadContext(int index, Vector2 position)
        {
            var control = PadControl(index);
            ShowPadMenu(_pads[index], position, control, _midi.Find(control) != null);
        }

        // A pad's name, colors and order are in its editor; Learn stays here for speed.
        private void ShowPadMenu(VisualElement from, Vector2 position, MidiControl control, bool assigned)
        {
            ConsoleMenu.Show(from, position, new[]
            {
                new ConsoleMenu.Item("編集…（名前・色・並び）", () => PadEditor.Show(_midi, from, control), _midi.HasMidi),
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

        private void OnReceived(ConsoleMidiAction action)
        {
            if (!action.IsTrigger || _midi.GetControl(action, MidiDeviceKind.ApcMiniMk2) is not { } control ||
                control.Page != _page || !ApcMiniMk2.TryGetPadPosition(control.Number, out var x, out var y))
                return;

            _pads[y * ApcMiniMk2.GridSize + x].Flash();
        }
    }
}
