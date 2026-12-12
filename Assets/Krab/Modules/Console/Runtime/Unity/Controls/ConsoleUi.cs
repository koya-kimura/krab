using System;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>Small factories for themed buttons, labels and rows, so panels read as a list of parts.</summary>
    public static class ConsoleUi
    {
        public const string OnClass = "kc-button--on";

        public static Button Button(string text, Action onClick, params string[] classNames)
        {
            var button = new Button(onClick) { text = text };
            button.AddToClassList("kc-button");
            foreach (var className in classNames) button.AddToClassList(className);
            return button;
        }

        public static Button IconButton(string text, Action onClick, string tooltip = null)
        {
            var button = Button(text, onClick, "kc-button--icon");
            button.tooltip = tooltip;
            return button;
        }

        /// <summary>A large performance button that fills its row, e.g. BLACKOUT.</summary>
        public static Button BigButton(string text, Action onClick, params string[] classNames)
        {
            var button = Button(text, onClick, "kc-button--big");
            foreach (var className in classNames) button.AddToClassList(className);
            return button;
        }

        public static void SetOn(VisualElement button, bool on) => button.EnableInClassList(OnClass, on);

        public static Label Label(string text, params string[] classNames)
        {
            var label = new Label(text);
            foreach (var className in classNames) label.AddToClassList(className);
            return label;
        }

        /// <summary>A labelled line: fixed-width label, content that grows, optional trailing element (e.g. a value).</summary>
        public static VisualElement Field(string label, VisualElement content, VisualElement trailing = null)
        {
            var field = new VisualElement();
            field.AddToClassList("kc-field");
            var name = Label(label, "kc-field__label");
            // The label is cut with an ellipsis when long; the full text stays in the tooltip.
            name.tooltip = label;
            field.Add(name);
            var holder = new VisualElement();
            holder.AddToClassList("kc-field__content");
            holder.Add(content);
            field.Add(holder);
            if (trailing != null) field.Add(trailing);
            return field;
        }

        /// <summary>A small heading inside a panel, e.g. a group of settings.</summary>
        public static Label Section(string text) => Label(text, "kc-section");

        /// <summary>
        /// A heading that folds what is under it (▾ open, ▸ closed). With a key it starts closed and whether it is
        /// open is remembered (ConsoleStore), so a panel built again keeps it; without one it is open.
        /// </summary>
        public static VisualElement Fold(string title, string key, params VisualElement[] children)
        {
            var prefsKey = string.IsNullOrEmpty(key) ? null : "Krab.Console.Fold2." + key;
            var body = Stack(children);
            var header = Label(string.Empty, "kc-section", "kc-fold__head");

            void Set(bool open)
            {
                body.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                header.text = $"{(open ? "▾" : "▸")} {title}";
            }

            header.RegisterCallback<ClickEvent>(_ =>
            {
                var open = body.style.display == DisplayStyle.None;
                Set(open);
                if (prefsKey != null) ConsoleStore.SetInt(prefsKey, open ? 1 : 0);
            });
            // Closed until opened (and remembered open).
            Set(prefsKey == null || ConsoleStore.GetInt(prefsKey, 0) == 1);
            var fold = new VisualElement();
            fold.AddToClassList("kc-fold");
            fold.Add(header);
            fold.Add(body);
            return fold;
        }

        /// <summary>A text field that reports every edit, for filtering a list.</summary>
        public static TextField SearchField(Action<string> changed, string placeholder = "検索")
        {
            var field = new TextField();
            field.AddToClassList("kc-search");
            field.textEdition.placeholder = placeholder;
            field.RegisterValueChangedCallback(evt => changed?.Invoke(evt.newValue));
            return field;
        }

        public static VisualElement Row(params VisualElement[] children) => Container("kc-row", children);

        /// <summary>A row with a small gap between its children, for clusters such as − 128.0 BPM + TAP.</summary>
        public static VisualElement Group(params VisualElement[] children)
        {
            var group = Container("kc-group", children);
            if (children.Length > 0) children[^1].AddToClassList("kc-group__last");
            return group;
        }

        public static VisualElement Wrap(params VisualElement[] children) => Container("kc-wrap", children);

        public static VisualElement Stack(params VisualElement[] children) => Container("kc-stack", children);

        public static VisualElement KnobRow(params Knob[] knobs) => Container("kc-knob-row", knobs);

        /// <summary>Cards in a grid; their order can be changed by dragging while 並べ替え is on.</summary>
        public static VisualElement CardGrid(params SelectCard[] cards) =>
            ConsoleReorder.Enable(Container("kc-card-grid", cards));

        /// <summary>A large number with a small unit, e.g. 128.0 BPM.</summary>
        public static VisualElement Readout(out Label value, string unit = null)
        {
            value = Label(string.Empty, "kc-readout");
            var row = Container("kc-readout-row", new VisualElement[] { value });
            if (!string.IsNullOrEmpty(unit)) row.Add(Label(unit, "kc-readout__unit"));
            return row;
        }

        public static VisualElement Spacer()
        {
            var spacer = new VisualElement();
            spacer.AddToClassList("kc-grow");
            return spacer;
        }

        private static VisualElement Container(string className, VisualElement[] children)
        {
            var container = new VisualElement();
            container.AddToClassList(className);
            foreach (var child in children) container.Add(child);
            return container;
        }
    }
}
