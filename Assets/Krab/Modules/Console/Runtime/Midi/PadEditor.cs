using System;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// A small window for one pad, opened from its right-click menu (編集…): its name, and a card for each thing it
    /// plays in order (a row from 続けて覚える) with where its button is, ▲▼ and ×, and its APC mini mk2 LED color.
    /// Follows the pad live;
    /// closed with its close button, Esc (the show's console) or by opening another. One at a time.
    /// </summary>
    public static class PadEditor
    {
        private const float Gap = 6f;
        private const float WindowWidth = 340f;
        private const float SwatchSize = 18f;

        private static FloatingWindow _window;
        private static ConsoleMidi _midi;
        private static MidiControl _control;
        private static VisualElement _steps;
        private static TextField _name;
        private static Label _defaultName;

        /// <param name="anchor">The pad pressed; the window opens beside it, on its panel.</param>
        public static void Show(ConsoleMidi midi, VisualElement anchor, MidiControl control)
        {
            var root = anchor?.panel?.visualTree;
            if (root == null || !midi) return;

            Close();
            _midi = midi;
            _control = control;
            _window = new FloatingWindow($"{ConsoleMidi.Describe(control)} の編集", true);
            _window.style.width = WindowWidth;
            _window.SetBody(CreateBody());
            _window.Closed += Close;
            _window.RegisterCallback<DetachFromPanelEvent>(_ => Unsubscribe());
            root.Add(_window);
            _midi.Changed += Refresh;
            Refresh();
            Place(_window, anchor, root);
        }

        public static void Close()
        {
            Unsubscribe();
            _window?.RemoveFromHierarchy();
            _window = null;
        }

        private static void Unsubscribe()
        {
            if (_midi) _midi.Changed -= Refresh;
            _midi = null;
        }

        private static VisualElement CreateBody()
        {
            _name = new TextField { isDelayed = true };
            _name.RegisterValueChangedCallback(evt => _midi?.SetPadName(_control, evt.newValue));
            _defaultName = ConsoleUi.Label(string.Empty, "kc-dim", "kc-small");
            _defaultName.style.whiteSpace = WhiteSpace.Normal;
            _steps = ConsoleUi.Stack();

            var buttons = ConsoleUi.Wrap(
                ConsoleUi.Button("＋ 続けて覚える", () => _midi?.BeginLearn(_control, true), "kc-button--small"),
                ConsoleUi.Button("割り当てを外す", () => _midi?.Unbind(_control), "kc-button--small"));
            return ConsoleUi.Stack(ConsoleUi.Field("名前", _name), _defaultName, ConsoleUi.Section("並び"), _steps,
                buttons);
        }

        // The name (unless being typed) and the list, as the pad is now.
        private static void Refresh()
        {
            if (_window == null || !_midi) return;

            if (_name.focusController?.focusedElement != _name)
                _name.SetValueWithoutNotify(_midi.GetPadName(_control));
            var defaultName = _midi.GetPadDefaultName(_control);
            var chain = _midi.GetChain(_control) != null;
            _defaultName.text = chain
                ? $"空なら：{defaultName}"
                : string.IsNullOrEmpty(defaultName) ? string.Empty : $"操作の名前（ほかのパッドでも同じ）。空なら：{defaultName}";

            _steps.Clear();
            var steps = _midi.GetPadSteps(_control);
            _name.SetEnabled(steps.Count > 0);
            if (steps.Count == 0)
            {
                _steps.Add(ConsoleUi.Label("未割り当て。右クリックの Learn で割り当てる", "kc-dim", "kc-small"));
                return;
            }

            for (var i = 0; i < steps.Count; i++) _steps.Add(CreateStep(steps[i], i, steps.Count, chain));
        }

        // One card per action: its number in the row, name and where its button is, the order buttons, its colors.
        private static VisualElement CreateStep(PadStep step, int index, int count, bool chain)
        {
            var number = ConsoleUi.Label(chain ? $"{index + 1}" : string.Empty, "kc-dim");
            number.style.width = 16f;
            var name = ConsoleUi.Label((chain && step.IsCurrent ? "▸ " : string.Empty) + step.Label);
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.whiteSpace = WhiteSpace.Normal;
            var place = ConsoleUi.Label(string.IsNullOrEmpty(step.Place) ? "（場所は Learn し直すと出る）" : step.Place,
                "kc-dim", "kc-small");
            place.style.whiteSpace = WhiteSpace.Normal;
            var text = ConsoleUi.Stack(name, place);
            text.style.flexGrow = 1f;
            text.style.flexShrink = 1f;
            var head = ConsoleUi.Row(number, text);
            head.style.alignItems = Align.FlexStart;
            if (chain)
            {
                var up = ConsoleUi.IconButton("▲", () => _midi?.MovePadStep(_control, index, -1), "前へ");
                var down = ConsoleUi.IconButton("▼", () => _midi?.MovePadStep(_control, index, 1), "後ろへ");
                up.SetEnabled(index > 0);
                down.SetEnabled(index < count - 1);
                head.Add(up);
                head.Add(down);
            }

            head.Add(ConsoleUi.IconButton("×", () => _midi?.RemovePadStep(_control, index), "外す"));
            var card = ConsoleUi.Stack(head);
            // Only the APC mini mk2 lights its pads in colors.
            if (_control.Device == MidiDeviceKind.ApcMiniMk2) card.Add(CreateSwatches(step, index));
            Frame(card, chain && step.IsCurrent);
            return card;
        }

        // A card: a box of its own, its edge in the accent while it is the one on.
        private static void Frame(VisualElement card, bool current)
        {
            card.style.backgroundColor = ConsolePalette.Panel2;
            var edge = current ? ConsolePalette.Accent : ConsolePalette.Line;
            card.style.borderTopColor = card.style.borderBottomColor = edge;
            card.style.borderLeftColor = card.style.borderRightColor = edge;
            card.style.borderTopWidth = card.style.borderBottomWidth = 1f;
            card.style.borderLeftWidth = card.style.borderRightWidth = 1f;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = 4f;
            card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 4f;
            card.style.paddingLeft = card.style.paddingRight = 6f;
            card.style.paddingTop = card.style.paddingBottom = 5f;
            card.style.marginBottom = 6f;
        }

        // The APC mini mk2's fixed colors; the one the pad shows framed (the nearest when the action's own is used).
        private static VisualElement CreateSwatches(PadStep step, int index)
        {
            var row = ConsoleUi.Row();
            row.style.alignItems = Align.Center;
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = 4f;
            row.style.marginLeft = 16f;
            var picked = step.LedChoice >= 0 ? step.LedChoice : ApcMiniMk2LedPalette.Nearest(step.Color);
            var entries = ApcMiniMk2LedPalette.Entries;
            for (var i = 0; i < entries.Count; i++)
            {
                var choice = i;
                row.Add(Swatch(entries[i].Color, entries[i].Name, picked == i,
                    () => _midi?.SetPadStepLed(_control, index, choice)));
            }

            return row;
        }

        private static VisualElement Swatch(Color color, string tooltip, bool picked, Action pick)
        {
            var swatch = new VisualElement { tooltip = tooltip };
            swatch.style.width = swatch.style.height = SwatchSize;
            swatch.style.marginLeft = 3f;
            swatch.style.backgroundColor = color;
            var border = picked ? 2f : 1f;
            swatch.style.borderTopWidth = swatch.style.borderBottomWidth = border;
            swatch.style.borderLeftWidth = swatch.style.borderRightWidth = border;
            var edge = picked ? Color.white : new Color(0f, 0f, 0f, 0.5f);
            swatch.style.borderTopColor = swatch.style.borderBottomColor = edge;
            swatch.style.borderLeftColor = swatch.style.borderRightColor = edge;
            swatch.RegisterCallback<ClickEvent>(_ => pick());
            return swatch;
        }

        // Right of the pad, else left of it; kept on the screen once its size is known.
        private static void Place(FloatingWindow window, VisualElement anchor, VisualElement root)
        {
            var bound = anchor.worldBound;
            window.MoveTo(new Vector2(bound.xMax + Gap, bound.yMin));
            window.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                var size = window.layout.size;
                var area = root.layout;
                var x = bound.xMax + Gap + size.x <= area.width ? bound.xMax + Gap : bound.xMin - Gap - size.x;
                var y = Mathf.Clamp(bound.yMin, 0f, Mathf.Max(0f, area.height - size.y));
                window.MoveTo(new Vector2(Mathf.Max(0f, x), y));
            });
        }
    }
}
