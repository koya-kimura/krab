using System.Collections.Generic;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The palette tab: a line for each palette, its name (press to use it, lit while in use), its colors (press one
    // to edit it on a color wheel in a small window) and how many colors it has; then the outlines' color picked from
    // the colors in use (or black or white).
    public sealed partial class ShowConsole
    {
        private const float PaletteSwatchSize = 24f;
        private const int MaxPaletteColors = 5;

        private static readonly Color[] LineExtras = { Color.black, Color.white };

        private VisualElement CreatePalette()
        {
            if (!_effects) return ConsoleUi.Label("塗りがありません", "kc-dim");

            var root = ConsoleUi.Stack();
            var lastState = string.Empty;

            void Rebuild()
            {
                ColorPopup.Close();
                root.Clear();
                var palettes = new List<VisualElement>();
                for (var p = 0; p < _effects.PaletteCount; p++) palettes.Add(PaletteLine(p, Rebuild));
                root.Add(ConsoleUi.Fold("パレット（名前で使う・色を押して編集）", "Show Palette List", palettes.ToArray()));

                var lineChoices = new List<Color>(_effects.PaletteColors(_effects.SelectedPalette));
                lineChoices.AddRange(LineExtras);
                var line = new SwatchRow(lineChoices, IndexOf(lineChoices, _effects.LineColor));
                Size(line);
                line.SelectionChanged += index => _effects.LineColor = lineChoices[index];
                root.Add(ConsoleUi.Fold("輪郭の色", "Show Palette Line", line));
                lastState = State();
            }

            // Rebuilt when the palette in use or the outline changes elsewhere (a pad, the vault).
            string State()
            {
                var selected = _effects.SelectedPalette;
                return $"{selected}:{_effects.PaletteColorCount(selected)}:{_effects.LineColor}";
            }

            Rebuild();
            root.schedule.Execute(() =>
            {
                if (State() != lastState) Rebuild();
            }).Every(300);
            return ConsoleUi.Stack(root, _settings.CreateLive(WorldLayerEffects.PaletteLive));
        }

        // One palette: its name to use it, its colors to edit, − / + for how many.
        private VisualElement PaletteLine(int palette, System.Action changed)
        {
            var selected = palette == _effects.SelectedPalette;
            var use = ConsoleUi.Button($"{palette + 1} {_effects.PaletteName(palette)}", () =>
            {
                _effects.SelectedPalette = palette;
                changed();
            }, "kc-button--small");
            Learnable(use, "Palette.Use " + (palette + 1), $"パレット {palette + 1}", () =>
            {
                _effects.SelectedPalette = palette;
                changed();
            }, () => _effects.SelectedPalette == palette);
            use.style.width = 96f;
            use.style.height = PaletteSwatchSize;
            use.style.unityTextAlign = TextAnchor.MiddleLeft;
            ConsoleUi.SetOn(use, selected);

            var colors = _effects.PaletteColors(palette);
            var swatches = new SwatchRow(colors, -1);
            Size(swatches);
            swatches.style.flexWrap = Wrap.NoWrap;
            swatches.style.marginLeft = 10f;
            swatches.Pressed += index => ColorPopup.Show(swatches.Swatch(index),
                $"{_effects.PaletteName(palette)} の {index + 1} 色目", "Show Palette", colors[index], color =>
                {
                    _effects.SetPaletteColor(palette, index, color);
                    colors[index] = color;
                    swatches.Swatch(index).style.backgroundColor = color;
                });

            var count = _effects.PaletteColorCount(palette);
            var fewer = ConsoleUi.Button("−", () =>
            {
                _effects.SetPaletteColorCount(palette, Mathf.Max(1, count - 1));
                changed();
            }, "kc-button--small");
            var more = ConsoleUi.Button("+", () =>
            {
                _effects.SetPaletteColorCount(palette, Mathf.Min(MaxPaletteColors, count + 1));
                changed();
            }, "kc-button--small");
            fewer.SetEnabled(count > 1);
            more.SetEnabled(count < MaxPaletteColors);
            fewer.tooltip = "色を減らす";
            more.tooltip = "色を増やす";

            var spacer = new VisualElement();
            spacer.style.flexGrow = 1f;
            fewer.style.marginRight = 4f;
            var line = ConsoleUi.Row(use, swatches, spacer, fewer, more);
            line.style.alignItems = Align.Center;
            line.style.paddingLeft = 4f;
            line.style.paddingRight = 2f;
            line.style.paddingTop = line.style.paddingBottom = 3f;
            line.style.borderLeftWidth = 2f;
            line.style.borderLeftColor = selected ? ConsolePalette.Accent : Color.clear;
            return line;
        }

        private static void Size(SwatchRow row)
        {
            foreach (var swatch in row.Children())
            {
                swatch.style.width = PaletteSwatchSize;
                swatch.style.height = PaletteSwatchSize;
                swatch.style.flexShrink = 0f;
            }
        }

        private static int IndexOf(IReadOnlyList<Color> colors, Color color)
        {
            for (var i = 0; i < colors.Count; i++)
            {
                var c = colors[i];
                if (Mathf.Abs(c.r - color.r) + Mathf.Abs(c.g - color.g) + Mathf.Abs(c.b - color.b) < 0.01f) return i;
            }

            return -1;
        }
    }
}
