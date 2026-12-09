using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A panel that floats over the screen in the console theme: a title bar that moves it, an optional close button,
    /// and a body that scrolls. It carries the theme itself, so it can be added to any panel's root.
    /// </summary>
    public sealed class FloatingWindow : VisualElement
    {
        public const string ThemeResourcePath = "KrabConsole/ConsoleTheme";

        private readonly ScrollView _scroll;
        private readonly Label _title;

        public FloatingWindow(string title, bool closable, bool horizontalScroll = false)
        {
            var theme = Resources.Load<StyleSheet>(ThemeResourcePath);
            if (theme) styleSheets.Add(theme);
            else Debug.LogError($"{nameof(FloatingWindow)}: theme '{ThemeResourcePath}' was not found.");

            AddToClassList("kc-root");
            style.position = Position.Absolute;
            style.maxHeight = Length.Percent(95f);
            style.flexGrow = 0f;
            style.backgroundColor = new StyleColor(StyleKeyword.Null);

            var panel = new VisualElement();
            panel.AddToClassList("kc-panel");
            panel.style.flexBasis = StyleKeyword.Auto;
            var head = new VisualElement();
            head.AddToClassList("kc-panel__head");
            _title = new Label(title);
            _title.AddToClassList("kc-panel__title");
            head.Add(_title);
            if (closable) head.Add(ConsoleUi.IconButton("×", () => Closed?.Invoke(), "Close"));
            Draggable(head);

            _scroll = new ScrollView(horizontalScroll ? ScrollViewMode.VerticalAndHorizontal : ScrollViewMode.Vertical);
            _scroll.AddToClassList("kc-panel__scroll");
            _scroll.style.flexShrink = 1f;
            panel.Add(head);
            panel.Add(_scroll);
            Add(panel);
        }

        /// <summary>Raised when the close button is pressed; the owner decides what closing means.</summary>
        public event Action Closed;

        public string Title
        {
            get => _title.text;
            set => _title.text = value;
        }

        /// <summary>Replaces what the window shows, with a little padding around it.</summary>
        public void SetBody(VisualElement body)
        {
            _scroll.Clear();
            if (body == null) return;

            body.style.paddingLeft = body.style.paddingRight = 8f;
            body.style.paddingTop = body.style.paddingBottom = 6f;
            _scroll.Add(body);
        }

        public void MoveTo(Vector2 position)
        {
            style.left = position.x;
            style.top = position.y;
        }

        private void Draggable(VisualElement handle)
        {
            Vector2? grab = null;
            handle.RegisterCallback<PointerDownEvent>(evt =>
            {
                BringToFront();
                grab = (Vector2)evt.position - new Vector2(resolvedStyle.left, resolvedStyle.top);
                handle.CapturePointer(evt.pointerId);
            });
            handle.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (grab is not { } offset || !handle.HasPointerCapture(evt.pointerId)) return;

                MoveTo((Vector2)evt.position - offset);
            });
            handle.RegisterCallback<PointerUpEvent>(evt =>
            {
                grab = null;
                handle.ReleasePointer(evt.pointerId);
            });
        }
    }
}
