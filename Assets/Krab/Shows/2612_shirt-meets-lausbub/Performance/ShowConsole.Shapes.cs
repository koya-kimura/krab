using Krab.Common.Looping.Core;
using Krab.Common.Looping.Midi;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Shapes;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The shapes panel: whether ShapeSynth's shapes are shown, the four shapes (press to play one), and four
    // loopers (press: record, press again: play, again: stop and clear; × clears).
    public sealed partial class ShowConsole
    {
        private const string ShapesPanelId = "shapes";
        private const string ShapeLooperPrefix = "ShapeSynth.Looper";

        private static readonly (string Group, string[] Keys)[] ShapesSettings =
        {
            ("表示", new[] { "World Shapes Visible|図形を出す" })
        };

        private WorldShapes _shapes;
        private bool _shapesFound;

        private WorldShapes Shapes
        {
            get
            {
                if (_shapesFound) return _shapes;

                _shapes = FindFirstObjectByType<WorldShapes>();
                _shapesFound = true;
                return _shapes;
            }
        }

        private VisualElement CreateShapes()
        {
            var shapes = Shapes;
            if (!shapes) return ConsoleUi.Label("図形がありません", "kc-dim");

            var triggers = new VisualElement[WorldShapes.SlotCount];
            for (var slot = 0; slot < WorldShapes.SlotCount; slot++)
            {
                var captured = slot;
                var button = ConsoleUi.Button($"{slot + 1} {shapes.Name(slot)}", () => shapes.Trigger(captured));
                button.style.flexGrow = 1f;
                button.style.flexBasis = 90f;
                MarkTrigger(button, WorldShapes.MidiId(slot), $"Shape {slot + 1}");
                triggers[slot] = button;
            }

            var loops = ConsoleUi.Stack();
            var states = new Button[WorldShapes.SlotCount];
            var bank = shapes.Loopers;
            for (var slot = 0; slot < WorldShapes.SlotCount && bank != null && slot < bank.Count; slot++)
            {
                var captured = slot;
                var cycle = ConsoleUi.Button(string.Empty, () => bank.Cycle(captured), "kc-button--small");
                cycle.style.flexGrow = 1f;
                ConsoleBind.Trigger(cycle, LooperBankMidi.CycleActionId(ShapeLooperPrefix, slot));
                var clear = ConsoleUi.Button("×", () => bank.Clear(captured), "kc-button--small");
                clear.tooltip = "消す";
                clear.style.marginLeft = 4f;
                ConsoleBind.Trigger(clear, LooperBankMidi.ClearActionId(ShapeLooperPrefix, slot));
                var row = ConsoleUi.Row(cycle, clear);
                states[slot] = cycle;
                loops.Add(row);
            }

            var root = ConsoleUi.Stack(_settings.CreateLive(ShapesSettings),
                ConsoleUi.Fold("図形（押すと出る）", "Show Shapes Triggers", ConsoleUi.Wrap(triggers)),
                ConsoleUi.Fold("ルーパー（押す：録音 → 再生 → 消す）", "Show Shapes Loopers", loops));
            root.schedule.Execute(() =>
            {
                for (var slot = 0; slot < states.Length && states[slot] != null; slot++)
                    ShowLoop(states[slot], bank, slot);
            }).Every(150);
            return root;
        }

        private static void ShowLoop(Button button, ILooperBank bank, int slot)
        {
            var state = bank.GetState(slot);
            var text = state switch
            {
                EventLooperState.Recording => $"Loop {slot + 1}  ● 録音中（押すと再生）",
                EventLooperState.Playing => $"Loop {slot + 1}  ▶ 再生中 {bank.GetEventCount(slot)}回・{bank.GetDuration(slot):0.#}拍",
                _ => $"Loop {slot + 1}  ○ 押すと録音"
            };
            if (button.text != text) button.text = text;
            button.style.color = state == EventLooperState.Recording ? new Color(1f, 0.45f, 0.4f) :
                state == EventLooperState.Playing ? ConsolePalette.Accent : new StyleColor(StyleKeyword.Null);
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
        }
    }
}
