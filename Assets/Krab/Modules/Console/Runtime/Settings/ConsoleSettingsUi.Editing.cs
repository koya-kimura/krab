using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Settings
{
    // Controls for editors (number fields, drop-downs, scrolling, tabs that remember their page, floating windows):
    // what a tool such as the ShapeSynth Preset Editor needs beyond settings.
    public sealed partial class ConsoleSettingsUi
    {
        public VisualElement Scroll(VisualElement content, float height = 0f, bool horizontal = false)
        {
            var scroll = new ScrollView(horizontal ? ScrollViewMode.VerticalAndHorizontal : ScrollViewMode.Vertical);
            if (height > 0f) scroll.style.height = height;
            else scroll.style.flexGrow = 1f;
            if (content != null) scroll.Add(content);
            return scroll;
        }

        public VisualElement Number(string label, Func<float> get, Action<float> set)
        {
            var field = new FloatField { value = get(), isDelayed = true };
            field.RegisterValueChangedCallback(evt => set(evt.newValue));
            Every(field, () =>
            {
                if (field.focusController?.focusedElement != field && !Mathf.Approximately(field.value, get()))
                    field.SetValueWithoutNotify(get());
            });
            return Labeled(label, field);
        }

        public VisualElement Number(string label, Func<int> get, Action<int> set)
        {
            var field = new IntegerField { value = get(), isDelayed = true };
            field.RegisterValueChangedCallback(evt => set(evt.newValue));
            Every(field, () =>
            {
                if (field.focusController?.focusedElement != field && field.value != get())
                    field.SetValueWithoutNotify(get());
            });
            return Labeled(label, field);
        }

        public VisualElement Dropdown(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set)
        {
            var choices = options.ToList();
            string Shown() => choices.Count == 0 ? string.Empty : choices[Math.Clamp(get(), 0, choices.Count - 1)];

            var field = new DropdownField(choices, Shown());
            field.RegisterValueChangedCallback(evt =>
            {
                var index = choices.IndexOf(evt.newValue);
                if (index >= 0) set(index);
            });
            Every(field, () =>
            {
                if (field.value != Shown()) field.SetValueWithoutNotify(Shown());
            });
            return Labeled(label, field);
        }

        public VisualElement Tabs(string selected, Action<string> select,
            params (string Name, Func<VisualElement> Create)[] pages)
        {
            var body = new VisualElement();
            var built = new VisualElement[pages.Length];
            var buttons = new Button[pages.Length];
            var row = ConsoleUi.Wrap();

            void Show(int index, bool report)
            {
                built[index] ??= pages[index].Create();
                body.Clear();
                body.Add(built[index]);
                for (var i = 0; i < buttons.Length; i++) ConsoleUi.SetOn(buttons[i], i == index);
                if (report) select?.Invoke(pages[index].Name);
            }

            for (var index = 0; index < pages.Length; index++)
            {
                var page = index;
                buttons[index] = ConsoleUi.Button(pages[index].Name, () => Show(page, true), "kc-button--small");
                row.Add(buttons[index]);
            }

            var first = Array.FindIndex(pages, page => page.Name == selected);
            if (pages.Length > 0) Show(Math.Max(0, first), first < 0);
            return ConsoleUi.Stack(row, body);
        }

        public ISettingsWindow Window(string title, Func<VisualElement> content) => new WindowHandle(title, content);

        // A field with the usual label column, or the field alone (a table cell) when label is null.
        private VisualElement Labeled(string label, VisualElement field)
        {
            if (label == null) return field;

            return Mark(Wide(ConsoleUi.Field(label, field)), label);
        }

        private sealed class WindowHandle : ISettingsWindow
        {
            private const float Gap = 8f;

            private readonly string _title;
            private readonly Func<VisualElement> _content;
            private FloatingWindow _window;

            public WindowHandle(string title, Func<VisualElement> content)
            {
                _title = title;
                _content = content ?? throw new ArgumentNullException(nameof(content));
            }

            public bool IsOpen => _window?.panel != null;

            public void Open(VisualElement anchor)
            {
                var root = DocumentRoot(anchor);
                if (root == null) return;

                if (IsOpen)
                {
                    _window.BringToFront();
                    return;
                }

                // Built again on each open: a closed window is out of the panel, so nothing in it keeps updating.
                _window = new FloatingWindow(_title, true, true);
                _window.Closed += Close;
                _window.SetBody(_content());
                var bounds = anchor.worldBound;
                _window.MoveTo(new Vector2(bounds.xMax + Gap, bounds.yMin));
                root.Add(_window);
            }

            // The anchor's document root (the child of the panel's tree), so the window shows and hides with it.
            private static VisualElement DocumentRoot(VisualElement anchor)
            {
                var tree = anchor?.panel?.visualTree;
                if (tree == null) return null;

                var element = anchor;
                while (element.hierarchy.parent != null && element.hierarchy.parent != tree)
                    element = element.hierarchy.parent;
                return element;
            }

            public void Close()
            {
                _window?.RemoveFromHierarchy();
                _window = null;
            }
        }
    }
}
