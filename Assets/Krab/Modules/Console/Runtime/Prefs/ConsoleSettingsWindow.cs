using Krab.Common.Views;
using Krab.Console.Midi;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Prefs
{
    /// <summary>
    /// Draws Common's <see cref="UiBuilder"/> with console controls: a floating panel in the console theme that scrolls
    /// and moves by its title bar. Used by the SettingsWindow prefab; a <see cref="ConsoleMidi"/>, if given, lets
    /// faders and pads be learned onto the MPD218.
    /// </summary>
    public sealed class ConsoleSettingsWindow : MonoBehaviour, ISettingsUiProvider
    {
        private const string ThemeResourcePath = "KrabConsole/ConsoleTheme";

        [SerializeField] private ConsoleMidi _midi;
        [SerializeField] private float _width = 380f;
        [SerializeField] private Vector2 _position = new(12f, 12f);

        public ISettingsUi CreateUi() => new ConsoleSettingsUi(_midi);

        public VisualElement CreateWindow(VisualElement root, string title, VisualElement body)
        {
            var sheet = Resources.Load<StyleSheet>(ThemeResourcePath);
            if (sheet) root.styleSheets.Add(sheet);
            else Debug.LogError($"{nameof(ConsoleSettingsWindow)}: theme '{ThemeResourcePath}' was not found.", this);

            var window = new VisualElement();
            window.AddToClassList("kc-root");
            window.style.position = Position.Absolute;
            window.style.left = _position.x;
            window.style.top = _position.y;
            window.style.width = _width;
            window.style.maxHeight = Length.Percent(95f);
            window.style.flexGrow = 0f;
            window.style.backgroundColor = new StyleColor(StyleKeyword.Null);

            var panel = new VisualElement();
            panel.AddToClassList("kc-panel");
            panel.style.flexBasis = StyleKeyword.Auto;
            var head = new VisualElement();
            head.AddToClassList("kc-panel__head");
            var label = new Label(title);
            label.AddToClassList("kc-panel__title");
            head.Add(label);
            Draggable(head, window);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("kc-panel__scroll");
            scroll.style.flexShrink = 1f;
            body.style.paddingLeft = body.style.paddingRight = 8f;
            body.style.paddingTop = body.style.paddingBottom = 6f;
            scroll.Add(body);

            panel.Add(head);
            panel.Add(scroll);
            window.Add(panel);
            return window;
        }

        // Dragging the title bar moves the window.
        private static void Draggable(VisualElement handle, VisualElement window)
        {
            Vector2? grab = null;
            handle.RegisterCallback<PointerDownEvent>(evt =>
            {
                grab = (Vector2)evt.position - new Vector2(window.resolvedStyle.left, window.resolvedStyle.top);
                handle.CapturePointer(evt.pointerId);
            });
            handle.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (grab is not { } offset || !handle.HasPointerCapture(evt.pointerId)) return;

                window.style.left = evt.position.x - offset.x;
                window.style.top = evt.position.y - offset.y;
            });
            handle.RegisterCallback<PointerUpEvent>(evt =>
            {
                grab = null;
                handle.ReleasePointer(evt.pointerId);
            });
        }
    }
}
