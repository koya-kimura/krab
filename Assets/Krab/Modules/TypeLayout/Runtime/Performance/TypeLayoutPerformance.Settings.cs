using System.Collections.Generic;
using Krab.Common.Views;
using Krab.TypeLayout.Unity.Fonts;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance
{
    /// <summary>Settings: the patterns with their parameters, the words they show, and the display.</summary>
    public sealed partial class TypeLayoutPerformance
    {
        public string SettingsTitle => "Type Layout";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Tabs(
                ("Patterns", () => CreatePatternsPage(ui)),
                ("Words", () => _words.CreateSettings(ui)),
                ("Display", () => CreateDisplayPage(ui)));
        }

        // Each pattern: its on/off toggle and a fold with its parameters.
        private VisualElement CreatePatternsPage(ISettingsUi ui)
        {
            var elements = new List<VisualElement>
            {
                ui.Row(
                    ui.Button("All Off", SetAllPatternsOff),
                    ui.Label(() => $"{CountEnabled()} / {_patterns.Count} on")),
                ui.Space()
            };
            foreach (var pattern in _patterns) elements.Add(pattern.CreateSettings(ui));

            return ui.Column(elements.ToArray());
        }

        private VisualElement CreateDisplayPage(ISettingsUi ui)
        {
            var fonts = new List<string>(TypeLayoutFont.ListFonts());
            var current = CurrentFontName();
            if (current.Length > 0 && !fonts.Contains(current)) fonts.Insert(0, current);

            return ui.Column(
                ui.Choice("Font", fonts, () => fonts.IndexOf(CurrentFontName()),
                    index => _fontName.Set(fonts[index])),
                ui.Color(_color, "Color"),
                ui.Choice(_logoMode, "並べるもの（ロゴは公演から渡されたときだけ）", LogoModeNames),
                ui.Slider(_logoSize, "ロゴの大きさ（大文字の高さに対して）", MinLogoSize, MaxLogoSize),
                ui.Slider(_margin, "Safe Area Margin", 0f, 300f),
                ui.Toggle(_showGuides, "Guides"),
                ui.Label("Guides: cyan = safe area, yellow = paths, magenta = glyph anchors."));
        }
    }
}
