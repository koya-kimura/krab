using System.Globalization;
using Krab.Console.Core.Parameters;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A small window for a slider's range (its right-click): the smallest and largest values, typed in, and back to
    /// the range it was made with. A value outside a new range is brought inside it. One at a time.
    /// </summary>
    public static class RangePopup
    {
        private const float Gap = 6f;

        private static FloatingWindow _window;

        public static void Show(VisualElement anchor, ConsoleParameter parameter)
        {
            var root = anchor?.panel?.visualTree;
            if (root == null || parameter == null) return;

            Close();
            var window = new FloatingWindow($"{parameter.Label} の範囲", true);
            window.SetBody(CreateBody(parameter));
            window.Closed += Close;
            root.Add(window);
            _window = window;

            var bound = anchor.worldBound;
            window.MoveTo(new Vector2(bound.xMin, bound.yMax + Gap));
            window.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                var size = window.layout.size;
                var area = root.layout;
                var x = Mathf.Clamp(bound.xMin, 0f, Mathf.Max(0f, area.width - size.x));
                var y = bound.yMax + Gap + size.y <= area.height ? bound.yMax + Gap : bound.yMin - Gap - size.y;
                window.MoveTo(new Vector2(x, Mathf.Max(0f, y)));
            });
        }

        public static void Close()
        {
            _window?.RemoveFromHierarchy();
            _window = null;
        }

        private static VisualElement CreateBody(ConsoleParameter parameter)
        {
            var min = new DoubleField { value = parameter.Min, isDelayed = true };
            var max = new DoubleField { value = parameter.Max, isDelayed = true };
            var note = ConsoleUi.Label(string.Empty, "kc-dim", "kc-small");
            note.style.whiteSpace = WhiteSpace.Normal;

            void Show()
            {
                min.SetValueWithoutNotify(parameter.Min);
                max.SetValueWithoutNotify(parameter.Max);
                var exponential = parameter.Curve == ParameterCurve.Exponential ? "（0 より大きく）" : string.Empty;
                note.text = $"元：{Text(parameter.BaseMin)} 〜 {Text(parameter.BaseMax)}{exponential}。" +
                            "今の値が外に出るときは範囲の端にする";
            }

            void Apply()
            {
                if (parameter.CanHaveRange(min.value, max.value)) ParameterRanges.Set(parameter, min.value, max.value);
                Show();
            }

            min.RegisterValueChangedCallback(_ => Apply());
            max.RegisterValueChangedCallback(_ => Apply());
            Show();
            var reset = ConsoleUi.Button("元に戻す", () =>
            {
                ParameterRanges.Reset(parameter);
                Show();
            }, "kc-button--small");
            var body = ConsoleUi.Stack(ConsoleUi.Field("最小", min), ConsoleUi.Field("最大", max), note,
                ConsoleUi.Wrap(reset));
            body.style.width = 260f;
            return body;
        }

        private static string Text(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
