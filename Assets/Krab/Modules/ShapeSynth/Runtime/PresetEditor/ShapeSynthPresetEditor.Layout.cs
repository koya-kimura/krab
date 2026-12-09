using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.ShapeSynth.PresetEditor.Drawing;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    /// <summary>
    /// Layout on plain UI Toolkit (fixed-width table cells, rows that do not wrap, colors), so the editor asks
    /// <see cref="ISettingsUi"/> only for controls and keeps working whichever look draws them.
    /// </summary>
    public sealed partial class ShapeSynthPresetEditor
    {
        private ISettingsUi _ui;

        /// <summary>A row that keeps its cells on one line, for tables.</summary>
        private static VisualElement Line(params VisualElement[] cells)
        {
            var line = new VisualElement();
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.flexShrink = 0;
            foreach (var cell in cells)
            {
                if (cell != null) line.Add(cell);
            }

            return line;
        }

        private static VisualElement Stack(params VisualElement[] children)
        {
            var stack = new VisualElement();
            stack.style.flexShrink = 0;
            foreach (var child in children)
            {
                if (child != null) stack.Add(child);
            }

            return stack;
        }

        private static VisualElement Gap(float width = 0, float height = 0)
        {
            var gap = new VisualElement();
            gap.style.width = width;
            gap.style.height = height;
            gap.style.flexShrink = 0;
            return gap;
        }

        /// <summary>Built while when() is true; rebuilt each time it becomes true again.</summary>
        private VisualElement Show(Func<bool> when, Func<VisualElement> build) =>
            _ui.Dynamic(() => when(), () => when() ? build() : null);

        /// <summary>A button whose text follows text(), left-aligned and cut with an ellipsis when long.</summary>
        private Button TextButton(Func<string> text, Action onClick)
        {
            var button = _ui.Button(text(), onClick);
            _ui.Every(button, () =>
            {
                var current = text();
                if (button.text != current) button.text = current;
            });
            return LeftAligned(button);
        }

        /// <summary>Colors the element while color() says so; null keeps the look's own color.</summary>
        private T TintWhile<T>(T element, Func<Color?> color, bool background = false) where T : VisualElement
        {
            _ui.Every(element, () =>
            {
                var current = color();
                var style = current is { } value ? new StyleColor(value) : new StyleColor(StyleKeyword.Null);
                if (background) element.style.backgroundColor = style;
                else element.style.color = style;
            });
            return element;
        }

        /// <summary>A drop-down of options; label null makes it a bare table cell.</summary>
        private VisualElement Choice(string label, Func<int> read, Action<int> write, IEnumerable<string> options) =>
            _ui.Dropdown(label, options.ToList(), read, write);

        private VisualElement PaneTitle(string title) => _ui.Label(title).Tint(PresetEditorPalette.Title);

        private static T LeftAligned<T>(T element) where T : VisualElement
        {
            element.style.unityTextAlign = TextAnchor.MiddleLeft;
            element.style.overflow = Overflow.Hidden;
            element.style.textOverflow = TextOverflow.Ellipsis;
            element.style.whiteSpace = WhiteSpace.NoWrap;
            return element;
        }

        /// <summary>A button without margins, padding or minimum width, for small icon-like buttons in a row.</summary>
        private static T Compact<T>(T element) where T : VisualElement
        {
            element.style.marginLeft = 0;
            element.style.marginRight = 0;
            element.style.paddingLeft = 0;
            element.style.paddingRight = 0;
            element.style.minWidth = 0;
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
            return element;
        }
    }

    internal static class PresetEditorStyle
    {
        /// <summary>A fixed width that neither grows nor shrinks, for table columns.</summary>
        public static T Width<T>(this T element, float width) where T : VisualElement
        {
            element.style.width = width;
            element.style.minWidth = width;
            element.style.maxWidth = width;
            element.style.flexShrink = 0;
            element.style.flexGrow = 0;
            return element;
        }

        public static T Height<T>(this T element, float height) where T : VisualElement
        {
            element.style.height = height;
            element.style.flexShrink = 0;
            return element;
        }

        /// <summary>Takes the room left in its row.</summary>
        public static T Grow<T>(this T element) where T : VisualElement
        {
            element.style.flexGrow = 1;
            element.style.flexShrink = 1;
            element.style.minWidth = 0;
            return element;
        }

        public static T Tint<T>(this T element, Color color) where T : VisualElement
        {
            element.style.color = color;
            return element;
        }
    }
}
