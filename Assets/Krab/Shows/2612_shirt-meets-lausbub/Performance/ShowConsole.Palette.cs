using System.Collections.Generic;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The palette tab: each palette as a row of its colors (press to use it), the one in use with its colors to edit
    // on a color wheel, and the outlines' color picked from those colors (or black or white).
    public sealed partial class ShowConsole
    {
        private const float PaletteSwatchSize = 28f;

        private static readonly Color[] LineExtras = { Color.black, Color.white };

        private int _editedColor;

        private VisualElement CreatePalette()
        {
            if (!_effects) return ConsoleUi.Label("塗りがありません", "kc-dim");

            var root = ConsoleUi.Stack();
            var lastState = string.Empty;

            void Rebuild()
            {
                root.Clear();
                root.Add(ConsoleUi.Section("パレット（押すと使う）"));
                for (var p = 0; p < _effects.PaletteCount; p++) root.Add(PaletteRow(p, Rebuild));

                var selected = _effects.SelectedPalette;
                var colors = _effects.PaletteColors(selected);
                _editedColor = Mathf.Clamp(_editedColor, 0, colors.Length - 1);
                root.Add(ConsoleUi.Section($"色を編集：{_effects.PaletteName(selected)}（押した色をホイールで）"));
                var edit = new SwatchRow(colors, _editedColor);
                Size(edit);
                edit.SelectionChanged += index =>
                {
                    _editedColor = index;
                    Rebuild();
                };
                var counts = new[] { ("1", "1"), ("2", "2"), ("3", "3"), ("4", "4"), ("5", "5") };
                var count = new SegmentedControl(counts, _effects.PaletteColorCount(selected).ToString());
                count.ValueChanged += value =>
                {
                    _effects.SetPaletteColorCount(selected, int.Parse(value));
                    Rebuild();
                };
                root.Add(ConsoleUi.Field("色の数", count));
                root.Add(edit);
                var wheel = new ColorWheel("Show Palette", colors[_editedColor]);
                var edited = _editedColor;
                wheel.Changed += color =>
                {
                    _effects.SetPaletteColor(selected, edited, color);
                    edit.Swatch(edited).style.backgroundColor = color;
                };
                root.Add(wheel);

                root.Add(ConsoleUi.Section("輪郭の色"));
                var lineChoices = new List<Color>(colors);
                lineChoices.AddRange(LineExtras);
                var line = new SwatchRow(lineChoices, IndexOf(lineChoices, _effects.LineColor));
                Size(line);
                line.SelectionChanged += index => _effects.LineColor = lineChoices[index];
                root.Add(line);
                lastState = State();
            }

            // Rebuilt when the palette or its colors change elsewhere (a pad, the vault).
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

        // A palette as a card: its name and its colors; pressing it puts it in use.
        private VisualElement PaletteRow(int palette, System.Action changed)
        {
            var colors = _effects.PaletteColors(palette);
            var row = new SwatchRow(colors, -1);
            row.pickingMode = PickingMode.Ignore;
            foreach (var swatch in row.Children()) swatch.pickingMode = PickingMode.Ignore;
            var button = new Button(() =>
            {
                _effects.SelectedPalette = palette;
                changed();
            });
            button.AddToClassList("kc-button");
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.FlexStart;
            ConsoleUi.SetOn(button, palette == _effects.SelectedPalette);
            var name = ConsoleUi.Label($"{palette + 1} {_effects.PaletteName(palette)}");
            name.style.width = 110f;
            button.Add(name);
            button.Add(row);
            return button;
        }

        private static void Size(SwatchRow row)
        {
            foreach (var swatch in row.Children())
            {
                swatch.style.width = PaletteSwatchSize;
                swatch.style.height = PaletteSwatchSize;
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
