using System;
using System.Collections.Generic;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Prefs
{
    // Controls for values that are not a PrefsGUI setting (given as get / set), choices, text, tabs and parts that
    // rebuild when their state changes; and a plain editor for any PrefsGUI setting without a range.
    public sealed partial class ConsoleSettingsUi
    {
        public Label Section(string text) => ConsoleUi.Section(text);

        /// <summary>A fader on any value. id names it for MIDI learn and Live (defaults to owner + label).</summary>
        public VisualElement Slider(string label, Func<float> get, Action<float> set, float min, float max,
            string id = null) =>
            Slider(id ?? $"{_owner}.{label}", label, min, max, false, () => get(), value => set((float)value));

        public VisualElement Slider(string label, Func<int> get, Action<int> set, int min, int max, string id = null) =>
            Slider(id ?? $"{_owner}.{label}", label, min, max, true, () => get(),
                value => set((int)Math.Round(value)));

        public VisualElement Toggle(string label, Func<bool> get, Action<bool> set, string midiId = null,
            string midiLabel = null)
        {
            VisualElement Create()
            {
                var chip = new ToggleChip(label, ConsolePalette.Accent, value: get());
                chip.style.flexGrow = 0f;
                chip.style.alignSelf = Align.FlexStart;
                chip.ValueChanged += (_, value) => set(value);
                Every(chip, () =>
                {
                    if (chip.Value != get()) chip.SetValueWithoutNotify(get());
                });
                MarkTrigger(chip, midiId, midiLabel ?? label);
                return chip;
            }

            _views[midiId ?? $"{_owner}.{label}"] = Create;
            return Mark(Create(), label);
        }

        /// <summary>
        /// One of several options, as a row of buttons (wraps when long). Follows get while shown. id names it for
        /// Live (defaults to owner + label).
        /// </summary>
        public VisualElement Choice(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set,
            string id = null)
        {
            VisualElement Create()
            {
                var buttons = new List<Button>();
                var row = ConsoleUi.Wrap();
                for (var index = 0; index < options.Count; index++)
                {
                    var option = index;
                    var button = ConsoleUi.Button(options[index], () => set(option), "kc-button--small");
                    buttons.Add(button);
                    row.Add(button);
                }

                var shown = -1;
                Every(row, () =>
                {
                    var current = get();
                    if (current == shown) return;

                    shown = current;
                    for (var index = 0; index < buttons.Count; index++) ConsoleUi.SetOn(buttons[index], index == current);
                });
                return ConsoleUi.Stack(ConsoleUi.Label(label, "kc-dim", "kc-small"), row);
            }

            _views[id ?? $"{_owner}.{label}"] = Create;
            return Mark(Create(), label);
        }

        public VisualElement Choice(PrefsInt prefs, string label, IReadOnlyList<string> options) =>
            Choice(label, options, () => prefs.Get(), value => prefs.Set(value), Claim(prefs));

        /// <summary>One of several values of a PrefsGUI setting (not indices), as a row of buttons.</summary>
        public VisualElement Choice(PrefsInt prefs, string label, IReadOnlyList<int> values)
        {
            var names = new List<string>();
            foreach (var value in values) names.Add(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return Choice(label, names, () => IndexOf(values, prefs.Get()), index => prefs.Set(values[index]),
                Claim(prefs));
        }

        private static int IndexOf(IReadOnlyList<int> values, int value)
        {
            for (var index = 0; index < values.Count; index++)
            {
                if (values[index] == value) return index;
            }

            return -1;
        }

        /// <summary>A text field; set is called when the field loses focus or Enter is pressed.</summary>
        public VisualElement Text(string label, Func<string> get, Action<string> set)
        {
            var field = new TextField { value = get() ?? string.Empty, isDelayed = true };
            field.RegisterValueChangedCallback(evt => set(evt.newValue));
            Every(field, () =>
            {
                if (field.focusController?.focusedElement != field && field.value != (get() ?? string.Empty))
                    field.SetValueWithoutNotify(get() ?? string.Empty);
            });
            return Mark(Wide(ConsoleUi.Field(label, field)), label);
        }

        public VisualElement Text(PrefsString prefs, string label)
        {
            _claimed.Add(prefs.key);
            return Text(label, () => prefs.Get(), value => prefs.Set(value));
        }

        /// <summary>Pages switched by a row of buttons; each page is built the first time it is shown.</summary>
        public VisualElement Tabs(params (string Name, Func<VisualElement> Create)[] pages)
        {
            var body = new VisualElement();
            var built = new VisualElement[pages.Length];
            var buttons = new Button[pages.Length];
            var row = ConsoleUi.Wrap();

            void Show(int index)
            {
                built[index] ??= pages[index].Create();
                body.Clear();
                body.Add(built[index]);
                for (var i = 0; i < buttons.Length; i++) ConsoleUi.SetOn(buttons[i], i == index);
            }

            for (var index = 0; index < pages.Length; index++)
            {
                var page = index;
                buttons[index] = ConsoleUi.Button(pages[index].Name, () => Show(page), "kc-button--small");
                row.Add(buttons[index]);
            }

            if (pages.Length > 0) Show(0);
            return ConsoleUi.Stack(row, body);
        }

        /// <summary>Rebuilt whenever state() changes (compared with Equals), e.g. a list that grows.</summary>
        public VisualElement Dynamic(Func<object> state, Func<VisualElement> build)
        {
            var holder = new VisualElement();
            object shown = null;
            var first = true;

            void Refresh()
            {
                var current = state();
                if (!first && Equals(current, shown)) return;

                first = false;
                shown = current;
                holder.Clear();
                var content = build();
                if (content != null) holder.Add(content);
            }

            Refresh();
            Every(holder, Refresh);
            return holder;
        }

        /// <summary>A plain editor for a PrefsGUI setting nobody gave a control to: a number field, toggle, text or color.</summary>
        public VisualElement Plain(PrefsParam prefs, string label)
        {
            switch (prefs)
            {
                case PrefsBool value:
                    return Toggle(value, label);
                case PrefsColor value:
                    return Color(value, label);
                case PrefsFloat value:
                    return Number(label, () => value.Get(), number => value.Set(number), value.key);
                case PrefsInt value:
                    return Number(label, () => value.Get(), number => value.Set(Mathf.RoundToInt(number)), value.key);
                case PrefsString value when (value.Get()?.Length ?? 0) <= LongTextLength:
                    return Text(value, label);
                default:
                    _claimed.Add(prefs.key);
                    return Mark(Wide(ConsoleUi.Field(label, ConsoleUi.Label(Describe(prefs), "kc-dim", "kc-small"))),
                        label);
            }
        }

        private const int LongTextLength = 120;

        private VisualElement Number(string label, Func<float> get, Action<float> set, string key)
        {
            _claimed.Add(key);
            var field = new FloatField { value = get(), isDelayed = true };
            field.RegisterValueChangedCallback(evt => set(evt.newValue));
            Every(field, () =>
            {
                if (field.focusController?.focusedElement != field && !Mathf.Approximately(field.value, get()))
                    field.SetValueWithoutNotify(get());
            });
            return Mark(Wide(ConsoleUi.Field(label, field)), label);
        }

        private static string Describe(PrefsParam prefs) =>
            prefs is PrefsString text ? $"{text.Get()?.Length ?? 0} chars" : prefs.GetInnerType().Name;
    }
}
