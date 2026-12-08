using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // The palettes the paint takes its colors from: five, of up to five colors each, all editable and saved.
    public sealed partial class ArborLayerEffects
    {
        private const int PaletteSize = 5;

        private readonly PrefsInt _palette = new("Arbor Look Palette", 0);
        private readonly PrefsInt _backgroundPick = new("Arbor Look Background Color", 0);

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
        private int BackgroundIndex(int count) => count <= 0 ? -1 : Mathf.Abs(_backgroundPick.Get()) % count;

        private void NextPalette() => _palette.Set((Mathf.Abs(_palette.Get()) + 1) % _palettes.Length);

        private void ShuffleColors() => _colorSeed = (_colorSeed + 1) % 4096;

        private void NextBackground() => _backgroundPick.Set((Mathf.Abs(_backgroundPick.Get()) + 1) % PaletteSize);

        private VisualElement CreatePaletteSettings(ConsoleSettingsUi ui)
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
