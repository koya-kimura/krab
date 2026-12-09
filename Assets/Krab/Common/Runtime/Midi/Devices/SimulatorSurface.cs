using System;
using Krab.Common.Views;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Midi.Devices
{
    /// <summary>Parts shared by the on-screen controllers: rows that keep their grid and buttons lit like pads.</summary>
    public static class SimulatorSurface
    {
        /// <summary>A row that keeps the surface's grid instead of wrapping.</summary>
        public static VisualElement Line(params VisualElement[] children)
        {
            var line = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0f } };
            foreach (var child in children) line.Add(child);
            return line;
        }

        /// <summary>A button of the given size lit with readColor (fallback when nearly black) while shown.</summary>
        public static Button Pad(ISettingsUi ui, string label, Action press, float width, float height,
            Func<Color> readColor, Color fallback)
        {
            var button = ui.Button(label, press);
            button.style.width = width;
            button.style.height = height;
            button.style.marginLeft = button.style.marginRight = 1f;
            button.style.paddingLeft = button.style.paddingRight = 0f;
            return ui.Every(button, () =>
            {
                var color = readColor();
                if (color.r + color.g + color.b < 0.03f) color = fallback;
                button.style.backgroundColor = color;
                button.style.color = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f > 0.55f
                    ? Color.black
                    : Color.white;
            });
        }
    }
}
