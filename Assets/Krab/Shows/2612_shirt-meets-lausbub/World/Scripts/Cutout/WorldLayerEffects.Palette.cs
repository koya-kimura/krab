using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cutout
{
    // The palettes the paint takes its colors from: five, of up to five colors each, all editable and saved.
    public sealed partial class WorldLayerEffects
    {
        private const int PaletteSize = 5;
        // The ground index that is black whatever the palette (one past its colors; WorldLayerEffects.shader).
        private const int BlackGround = PaletteSize;

        private readonly PrefsInt _palette = new("Arbor Look Palette", 0);

        private readonly Palette[] _palettes =
        {
            new(1, "accent5", "#F6AA00", "#FFF100", "#03AF7A", "#005AFF", "#4DC4FF"),
            new(2, "vivid5", "#FF4B00", "#FFF100", "#03AF7A", "#005AFF", "#990099"),
            new(3, "base4", "#FFCABF", "#FFFF80", "#BFE4FF", "#C9ACE6"),
            new(4, "warmBase4", "#FFCA80", "#FFFF80", "#BFE4FF", "#C9ACE6"),
            new(5, "mix5", "#000000", "#F6AA00", "#005AFF", "#FFFF80", "#BFE4FF")
        };

        private int _colorSeed;

        private Palette CurrentPalette => _palettes[Mathf.Abs(_palette.Get()) % _palettes.Length];

        private string[] PaletteNames => _palettes.Select(palette => palette.Name).ToArray();

        // The plain background's color, as an index into the palette in use.
        private void NextPalette() => _palette.Set((Mathf.Abs(_palette.Get()) + 1) % _palettes.Length);

        private readonly int[] _seededOrder = new int[PaletteSize];
        private int _seededFor = -1;
        private int _seededCount = -1;

        /// <summary>Deals the palette's colors out anew: to each object, and to the grounds and the ink too.</summary>
        public void ShuffleColors() => _colorSeed = (_colorSeed + 1) % 4096;

        // Which of the palette's colors place i gets under the color seed: a shuffle, the same for a seed.
        private int SeededPlace(int i, int count)
        {
            if (_seededFor != _colorSeed || _seededCount != count)
            {
                _seededFor = _colorSeed;
                _seededCount = count;
                for (var n = 0; n < count; n++) _seededOrder[n] = n;
                if (_colorSeed != 0)
                {
                    var random = new System.Random(_colorSeed * 7919 + 17);
                    for (var n = count - 1; n > 0; n--)
                    {
                        var k = random.Next(n + 1);
                        (_seededOrder[n], _seededOrder[k]) = (_seededOrder[k], _seededOrder[n]);
                    }
                }
            }

            return _seededOrder[i];
        }

        /// <summary>How many palettes there are.</summary>
        public int PaletteCount => _palettes.Length;

        /// <summary>The palette in use.</summary>
        public int SelectedPalette
        {
            get => Mathf.Abs(_palette.Get()) % _palettes.Length;
            set => _palette.Set(Mathf.Clamp(value, 0, _palettes.Length - 1));
        }

        public string PaletteName(int palette) => _palettes[palette].Name;

        /// <summary>The colors a palette uses (its count of them).</summary>
        public Color[] PaletteColors(int palette)
        {
            var source = _palettes[palette];
            var colors = new Color[source.Count];
            for (var i = 0; i < colors.Length; i++) colors[i] = source.Colors[i].Get();
            return colors;
        }

        /// <summary>The color at place in the palette in use, as the color seed deals them out.</summary>
        public Color SeededPaletteColor(int place)
        {
            var palette = CurrentPalette;
            var count = Mathf.Max(1, palette.Count);
            return palette.Colors[SeededPlace(Mathf.Clamp(place, 0, count - 1), count)].Get();
        }

        public void SetPaletteColor(int palette, int index, Color color) =>
            _palettes[palette].Colors[Mathf.Clamp(index, 0, PaletteSize - 1)].Set(color);

        /// <summary>How many colors a palette uses, 1 to 5.</summary>
        public int PaletteColorCount(int palette) => _palettes[palette].Count;

        public void SetPaletteColorCount(int palette, int count) =>
            _palettes[palette].CountPrefs.Set(Mathf.Clamp(count, 1, PaletteSize));

        /// <summary>The outlines' color.</summary>
        public Color LineColor
        {
            get => _lineColor.Get();
            set => _lineColor.Set(value);
        }

        private VisualElement CreatePaletteSettings(ISettingsUi ui)
        {
            return ui.Column(_palettes.Select(palette => ui.Fold($"パレット {palette.Number}：{palette.Name}",
                new[] { ui.Slider(palette.CountPrefs, "色の数", 1, PaletteSize) }
                    .Concat(palette.Colors.Select((color, i) => ui.Color(color, $"{i + 1}"))).ToArray())).ToArray());
        }

        private sealed class Palette
        {
            public Palette(int number, string name, params string[] colors)
            {
                Number = number;
                Name = name;
                CountPrefs = new PrefsInt($"Arbor Look Palette {number} Count", colors.Length);
                Colors = new PrefsColor[PaletteSize];
                for (var i = 0; i < PaletteSize; i++)
                {
                    var color = Color.white;
                    if (i < colors.Length) ColorUtility.TryParseHtmlString(colors[i], out color);
                    Colors[i] = new PrefsColor($"Arbor Look Palette {number} Color {i + 1}", color);
                }
            }

            public int Number { get; }

            public string Name { get; }

            public PrefsInt CountPrefs { get; }

            public PrefsColor[] Colors { get; }

            public int Count => Mathf.Clamp(CountPrefs.Get(), 1, PaletteSize);
        }
    }
}
