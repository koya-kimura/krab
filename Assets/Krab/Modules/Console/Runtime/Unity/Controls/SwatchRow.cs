using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A row of colour swatches with one selected, e.g. for a fill colour.</summary>
    public sealed class SwatchRow : VisualElement
    {
        private readonly List<VisualElement> _swatches = new();

        public SwatchRow(IReadOnlyList<Color> colors, int selectedIndex = 0)
        {
            Colors = colors;
            AddToClassList("kc-wrap");

            for (var index = 0; index < colors.Count; index++)
            {
                var swatch = new VisualElement();
                swatch.AddToClassList("kc-swatch");
                swatch.style.backgroundColor = colors[index];
                var captured = index;
                swatch.RegisterCallback<ClickEvent>(_ => Select(captured));
                _swatches.Add(swatch);
                Add(swatch);
            }

            SetSelectedWithoutNotify(selectedIndex);
        }

        public event Action<int> SelectionChanged;

        /// <summary>Raised on every press of a swatch, the selected one too.</summary>
        public event Action<int> Pressed;

        public IReadOnlyList<Color> Colors { get; }
        public int SelectedIndex { get; private set; } = -1;
        public Color SelectedColor => SelectedIndex >= 0 ? Colors[SelectedIndex] : Color.clear;

        /// <summary>The swatch at an index, e.g. to recolor it while its color is edited.</summary>
        public VisualElement Swatch(int index) => _swatches[index];

        public void SetSelectedWithoutNotify(int index)
        {
            SelectedIndex = index >= 0 && index < _swatches.Count ? index : -1;
            for (var i = 0; i < _swatches.Count; i++) _swatches[i].EnableInClassList("kc-swatch--on", i == SelectedIndex);
        }

        private void Select(int index)
        {
            Pressed?.Invoke(index);
            if (index == SelectedIndex) return;

            SetSelectedWithoutNotify(index);
            SelectionChanged?.Invoke(index);
        }
    }
}
