using System.Collections.Generic;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// Every ConsoleMidi action in a list: rename it, see its control, Learn a new one, clear it or go back to the
    /// default. Meant for the Edit layout rather than the show.
    /// </summary>
    public sealed class MidiBindingsPanel : IConsolePanel
    {
        private readonly ConsoleMidi _midi;
        private readonly List<BindingRow> _rows = new();
        private VisualElement _list;

        public MidiBindingsPanel(ConsoleMidi midi)
        {
            _midi = midi;
        }

        public string Id => ConsoleMidi.BindingsPanelId;
        public string Title => "MIDI Bindings";
        public string Icon => "⇄";
        public bool Scrollable => true;

        public VisualElement CreateContent()
        {
            var hint = ConsoleUi.Label(_midi.HasMidi
                ? "Learn を押してから MPD218 のパッドかつまみを動かす（画面のパッドでも可）"
                : "MIDI入力がないので割り当ては変えられない（SceneContainer と MidiInputManager が必要）", "kc-dim");
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginBottom = 6;
            _list = new VisualElement();
            var root = ConsoleUi.Stack(hint, _list);
            root.RegisterCallback<AttachToPanelEvent>(_ => Follow(true));
            root.RegisterCallback<DetachFromPanelEvent>(_ => Follow(false));
            Rebuild();
            return root;
        }

        private void Follow(bool follow)
        {
            _midi.Changed -= Refresh;
            if (!follow) return;

            _midi.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            if (_rows.Count != _midi.Actions.Count)
            {
                Rebuild();
                return;
            }

            foreach (var row in _rows) row.Refresh();
        }

        private void Rebuild()
        {
            _list.Clear();
            _rows.Clear();
            AddSection("PADS", true);
            AddSection("KNOBS", false);
        }

        private void AddSection(string title, bool triggers)
        {
            _list.Add(ConsoleUi.Label(title, "kc-caps", "kc-section-title"));
            foreach (var action in _midi.Actions)
            {
                if (action.IsTrigger != triggers) continue;

                var row = new BindingRow(_midi, action);
                _rows.Add(row);
                _list.Add(row.Element);
            }
        }

        private sealed class BindingRow
        {
            private readonly ConsoleMidi _midi;
            private readonly ConsoleMidiAction _action;
            private readonly TextField _label;
            private readonly Label _control;
            private readonly Button _learn;

            public BindingRow(ConsoleMidi midi, ConsoleMidiAction action)
            {
                _midi = midi;
                _action = action;

                var mark = new VisualElement();
                mark.AddToClassList("kc-chip__mark");
                mark.style.backgroundColor = action.Color;
                _label = new TextField { isDelayed = true, tooltip = $"{action.Id}（空にすると「{action.DefaultLabel}」に戻る）" };
                _label.RegisterValueChangedCallback(evt => _midi.SetLabel(_action, evt.newValue));
                _control = ConsoleUi.Label(string.Empty, "kc-binding__control");
                _learn = ConsoleUi.Button("Learn", () => _midi.ToggleLearn(_action), "kc-button--small");
                var clear = ConsoleUi.Button("×", () => _midi.Unbind(_action), "kc-button--small");
                clear.tooltip = "割り当てを外す";
                var reset = ConsoleUi.Button("↺", () => _midi.ResetBinding(_action), "kc-button--small");
                reset.tooltip = "最初の割り当てに戻す";
                foreach (var button in new[] { _learn, clear, reset }) button.SetEnabled(midi.HasMidi);

                Element = new VisualElement();
                Element.AddToClassList("kc-binding");
                Element.Add(mark);
                Element.Add(_label);
                Element.Add(_control);
                Element.Add(_learn);
                Element.Add(clear);
                Element.Add(reset);
                Refresh();
            }

            public VisualElement Element { get; }

            public void Refresh()
            {
                // Leave the text alone while it is being typed.
                if (_label.focusController?.focusedElement is not VisualElement focused ||
                    (focused != _label && focused.GetFirstAncestorOfType<TextField>() != _label))
                {
                    _label.SetValueWithoutNotify(_action.Label);
                }

                var control = _midi.GetControl(_action);
                _control.text = ConsoleMidi.Describe(control);
                _control.EnableInClassList("kc-binding__control--none", !control.HasValue);
                var learning = _midi.IsLearning(_action);
                _learn.text = learning ? "押して…" : "Learn";
                _learn.EnableInClassList("kc-binding__learn--on", learning);
            }
        }
    }
}
