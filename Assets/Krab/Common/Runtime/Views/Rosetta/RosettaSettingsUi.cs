using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Views;
using RosettaUI;
using RosettaUI.UIToolkit.Builder;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Views.Rosetta
{
    /// <summary>
    /// Builds the controls of a settings view with RosettaUI. Each control is built at once and returned as the
    /// UI Toolkit element RosettaUI makes, so callers can style it, hide it or put it in their own elements; columns,
    /// rows, folds, tabs and windows are RosettaUI groups around the elements they are given. Controls follow their
    /// value while shown. Buttons and toggles given a MIDI id get the MIDI button of an <see cref="IMidiBindingUi"/>
    /// beside them, if the scene has one.
    /// </summary>
    public sealed partial class RosettaSettingsUi : ISettingsUi
    {
        private const long RefreshMilliseconds = 50;
        private const float SectionMargin = 6f;

        private readonly IMidiBindingUi _midi;

        public RosettaSettingsUi(IMidiBindingUi midi)
        {
            _midi = midi;
            HostedElement.Register();
        }

        public VisualElement Column(params VisualElement[] children) => Build(UI.Column(Host(children)));

        public VisualElement Row(params VisualElement[] children)
        {
            var row = Build(UI.Row(Host(children)));
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }

        public VisualElement Space() => Build(UI.Space());

        public VisualElement Scroll(VisualElement content, float height = 0f, bool horizontal = false)
        {
            var hosted = new Element[] { new HostedElement(content) };
            float? maxHeight = height > 0f ? height : null;
            var scroll = Build(horizontal
                ? UI.ScrollViewVerticalAndHorizontal(null, maxHeight, hosted)
                : UI.ScrollViewVertical(maxHeight, hosted));
            if (height > 0f) scroll.style.height = height;
            else scroll.style.flexGrow = 1f;
            return scroll;
        }

        public VisualElement Fold(string title, params VisualElement[] children) => Fold(() => title, false, children);

        public VisualElement Fold(Func<string> title, bool open, params VisualElement[] children)
        {
            // One indent step instead of UI.Fold's two: folds inside folds stay readable in a narrow window.
            var fold = new FoldElement(UI.Label(title), new Element[] { UI.Indent(Host(children)) });
            fold.IsOpen = open;
            return Build(fold);
        }

        public Label Section(string text)
        {
            var label = Label(text);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginTop = SectionMargin;
            return label;
        }

        public Label Label(string text) => (Label)Build(UI.Label(text));

        public Label Label(Func<string> text) => (Label)Build(UI.Label(text));

        public Button Button(string text, Action onClick, string midiId = null, string midiLabel = null)
        {
            var button = (Button)Build(UI.Button(text, onClick));
            AddMidiButton(button, midiId, midiLabel ?? text);
            return button;
        }

        public ISettingsWindow Window(string title, Func<VisualElement> content) => new WindowHandle(this, title, content);

        public T Every<T>(T element, Action update) where T : VisualElement
        {
            element.schedule.Execute(update).Every(RefreshMilliseconds);
            return element;
        }

        /// <summary>Builds element now; it follows its values while it is in a panel.</summary>
        private VisualElement Build(Element element)
        {
            var view = UIToolkitBuilder.Build(element);
            view.schedule.Execute(element.Update).Every(RefreshMilliseconds);
            return view;
        }

        private static IEnumerable<Element> Host(IEnumerable<VisualElement> children) =>
            children.Where(child => child != null).Select(child => (Element)new HostedElement(child));

        // The holder RosettaUI puts around a hosted element shares its space in a row.
        private static void Grow(VisualElement hosted)
        {
            if (hosted.parent == null) return;

            hosted.parent.style.flexGrow = 1f;
            hosted.parent.style.flexShrink = 1f;
        }

        // The MIDI button goes beside the control once it is shown, so the control itself is still what is returned.
        private void AddMidiButton(VisualElement control, string midiId, string label)
        {
            if (_midi == null || string.IsNullOrEmpty(midiId)) return;

            control.RegisterCallbackOnce<AttachToPanelEvent>(_ =>
            {
                var parent = control.parent;
                if (parent == null) return;

                parent.Insert(parent.IndexOf(control) + 1, _midi.CreateButton(this, midiId, label));
            });
        }

        private sealed class WindowHandle : ISettingsWindow
        {
            private const float Gap = 8f;

            private readonly RosettaSettingsUi _ui;
            private readonly string _title;
            private readonly Func<VisualElement> _content;
            private RosettaUI.UIToolkit.Window _window;

            public WindowHandle(RosettaSettingsUi ui, string title, Func<VisualElement> content)
            {
                _ui = ui;
                _title = title;
                _content = content ?? throw new ArgumentNullException(nameof(content));
            }

            public bool IsOpen => _window?.panel != null;

            public void Open(VisualElement anchor)
            {
                if (anchor?.panel == null) return;

                if (IsOpen)
                {
                    _window.BringToFront();
                    return;
                }

                // Built again on each open: a closed window leaves the panel, so nothing in it keeps updating.
                var window = (RosettaUI.UIToolkit.Window)_ui.Build(UI.Window(_title, new HostedElement(_content())));
                window.onHide += _ =>
                {
                    window.RemoveFromHierarchy();
                    if (_window == window) _window = null;
                };
                _window = window;
                var bounds = anchor.worldBound;
                window.Show(new Vector2(bounds.xMax + Gap, bounds.yMin), anchor);
                window.RegisterCallbackOnce<GeometryChangedEvent>(_ => KeepInside(window));
            }

            // Beside the anchor may be off screen (a narrow Game view): move it back as far as it fits.
            private static void KeepInside(RosettaUI.UIToolkit.Window window)
            {
                var area = window.parent?.layout ?? default;
                if (area.width <= 0f || area.height <= 0f) return;

                var position = window.Position;
                window.Position = new Vector2(
                    Mathf.Clamp(position.x, 0f, Mathf.Max(0f, area.width - window.layout.width)),
                    Mathf.Clamp(position.y, 0f, Mathf.Max(0f, area.height - window.layout.height)));
            }

            public void Close() => _window?.Hide();
        }
    }
}
