using Krab.Console.Unity.Controls;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    /// <summary>
    /// The 入れ替え switch on the MIDI panels: the same as View's 並べ替え・入れ替え (<see cref="ConsoleReorder"/>), lit
    /// while on. While on, a pad, fader or knob is dragged onto another to trade them (<see cref="MidiSwapDrag"/>).
    /// </summary>
    internal static class SwapToggle
    {
        public static VisualElement Create()
        {
            var button = ConsoleUi.Button("入れ替え", () => ConsoleReorder.SetEditing(!ConsoleReorder.Editing),
                "kc-button--small");
            button.tooltip = "オンの間、パッド・フェーダー・つまみを別のものへドラッグすると割り当てを入れ替える";
            button.style.marginLeft = 6f;
            button.style.flexShrink = 0f;

            void Show() => ConsoleUi.SetOn(button, ConsoleReorder.Editing);
            button.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                ConsoleReorder.EditingChanged += Show;
                Show();
            });
            button.RegisterCallback<DetachFromPanelEvent>(_ => ConsoleReorder.EditingChanged -= Show);
            return button;
        }
    }
}
