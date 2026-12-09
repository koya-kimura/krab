using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A small window with a <see cref="ColorWheel"/>, opened beside what was pressed (a swatch) and closed with its
    /// close button or by opening another. One at a time on a panel.
    /// </summary>
    public static class ColorPopup
    {
        private const float Gap = 6f;

        private static FloatingWindow _window;

        /// <param name="anchor">What was pressed; the window opens beside it, on its panel.</param>
        /// <param name="key">Names the wheel's own settings (as for <see cref="ColorWheel"/>).</param>
        public static void Show(VisualElement anchor, string title, string key, Color color, Action<Color> changed)
        {
            var root = anchor?.panel?.visualTree;
            if (root == null) return;

            Close();
            var wheel = new ColorWheel(key, color);
            wheel.Changed += value => changed?.Invoke(value);
            var window = new FloatingWindow(title, true);
            window.SetBody(wheel);
            window.Closed += Close;
            root.Add(window);
            _window = window;

            // Right of the anchor, else left of it; kept on the screen once its size is known.
            var bound = anchor.worldBound;
            window.MoveTo(new Vector2(bound.xMax + Gap, bound.yMin));
            window.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                var size = window.layout.size;
                var area = root.layout;
                var x = bound.xMax + Gap + size.x <= area.width ? bound.xMax + Gap : bound.xMin - Gap - size.x;
                var y = Mathf.Clamp(bound.yMin, 0f, Mathf.Max(0f, area.height - size.y));
                window.MoveTo(new Vector2(Mathf.Max(0f, x), y));
            });
        }

        public static void Close()
        {
            _window?.RemoveFromHierarchy();
            _window = null;
        }
    }
}
