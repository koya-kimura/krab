using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using RosettaUI.Reactive;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Views.Rosetta
{
    // Value controls: PrefsGUI settings use PrefsGUI's own RosettaUI elements (with the reset-to-default button),
    // get / set pairs use RosettaUI fields. Text and number fields report when editing ends, not on every key.
    public sealed partial class RosettaSettingsUi
    {
        private static readonly Color SelectedColor = new(0.24f, 0.42f, 0.72f);

        public VisualElement Toggle(PrefsBool prefs, string label, string midiId = null, string midiLabel = null) =>
            WithMidi(Build(prefs.CreateElement(label)), midiId, midiLabel ?? label);

        public VisualElement Toggle(string label, Func<bool> get, Action<bool> set, string midiId = null,
            string midiLabel = null) =>
            WithMidi(Build(UI.Toggle(label, get, set)), midiId, midiLabel ?? label);

        public VisualElement Slider(PrefsFloat prefs, string label, float min, float max) =>
            Build(prefs.CreateSlider(label, min, max));

        public VisualElement Slider(PrefsInt prefs, string label, int min, int max) =>
            Build(prefs.CreateSlider(label, min, max));

        public VisualElement Slider(string label, Func<float> get, Action<float> set, float min, float max,
            string id = null) =>
            Build(UI.Slider(label, get, set, min, max));

        public VisualElement Slider(string label, Func<int> get, Action<int> set, int min, int max, string id = null) =>
            Build(UI.Slider(label, get, set, min, max));

        public VisualElement Color(PrefsColor prefs, string label) => Build(prefs.CreateElement(label));

        public VisualElement Color(string label, Func<Color> get, Action<Color> set) => Build(UI.Field(label, get, set));

        public VisualElement Choice(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set,
            string id = null)
        {
            var buttons = options.Select((option, index) => (Button)Build(UI.Button(option, () => set(index))))
                .ToArray();
            var row = Row(buttons.Cast<VisualElement>().ToArray());
            var choice = Build(UI.Row(UI.Label(label), new HostedElement(row)));
            Grow(row);
            var shown = int.MinValue;
            return Every(choice, () =>
            {
                var current = get();
                if (current == shown) return;

                shown = current;
                for (var index = 0; index < buttons.Length; index++)
                {
                    buttons[index].style.backgroundColor =
                        index == current ? SelectedColor : new StyleColor(StyleKeyword.Null);
                }
            });
        }

        public VisualElement Choice(PrefsInt prefs, string label, IReadOnlyList<string> options) =>
            Choice(label, options, () => prefs.Get(), value => prefs.Set(value));

        public VisualElement Choice(PrefsInt prefs, string label, IReadOnlyList<int> values)
        {
            var names = values.Select(value => value.ToString(CultureInfo.InvariantCulture)).ToList();
            return Choice(label, names, () => IndexOf(values, prefs.Get()), index => prefs.Set(values[index]));
        }

        public VisualElement Number(string label, Func<float> get, Action<float> set) =>
            Delayed<float>(Build(UI.Field(label, get, set)));

        public VisualElement Number(string label, Func<int> get, Action<int> set) =>
            Delayed<int>(Build(UI.Field(label, get, set)));

        public VisualElement Dropdown(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set) =>
            Build(UI.Dropdown(label, get, set, options));

        public VisualElement Text(string label, Func<string> get, Action<string> set) =>
            Delayed<string>(Build(UI.Field(label, () => get() ?? string.Empty, set)));

        public VisualElement Text(PrefsString prefs, string label) => Delayed<string>(Build(prefs.CreateElement(label)));

        public VisualElement Tabs(params (string Name, Func<VisualElement> Create)[] pages) => Tabs(null, null, pages);

        public VisualElement Tabs(string selected, Action<string> select,
            params (string Name, Func<VisualElement> Create)[] pages)
        {
            var tabs = UI.Tabs(pages.Select(page =>
                RosettaUI.Tab.Create(page.Name, () => (Element)new HostedElement(page.Create()))));
            var first = Array.FindIndex(pages, page => page.Name == selected);
            tabs.CurrentTabIndex = Math.Max(0, first);
            if (select != null && pages.Length > 0)
            {
                if (first < 0) select(pages[0].Name);
                tabs.currentTabIndex.Subscribe(index => select(pages[index].Name));
            }

            return Build(tabs);
        }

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
            return Every(holder, Refresh);
        }

        public VisualElement Plain(PrefsParam prefs, string label)
        {
            var view = Build(prefs.CreateElement(label));
            Delayed<string>(view);
            Delayed<float>(view);
            return Delayed<int>(view);
        }

        private VisualElement WithMidi(VisualElement control, string midiId, string label)
        {
            AddMidiButton(control, midiId, label);
            return control;
        }

        private static VisualElement Delayed<T>(VisualElement view)
        {
            view.Query<TextInputBaseField<T>>().ForEach(field => field.isDelayed = true);
            return view;
        }

        private static int IndexOf(IReadOnlyList<int> values, int value)
        {
            for (var index = 0; index < values.Count; index++)
            {
                if (values[index] == value) return index;
            }

            return -1;
        }
    }
}
