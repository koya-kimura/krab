using System.Collections.Generic;
using Krab.Console.Prefs;
using Krab.TypeLayout.Unity.Fonts;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance
{
    public sealed partial class TypeLayoutPerformance
    {
        public string SettingsTitle => "Type Layout";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Tabs(
                ("Patterns", () => CreatePatternsPage(ui)),
                ("Display", () => CreateDisplayPage(ui)));
        }

        // Each pattern's parameters and the Words tab are built by RosettaUI-only code in other files, so only the
        // on/off toggles and the skip reason are offered here.
        private VisualElement CreatePatternsPage(ConsoleSettingsUi ui)
        {
            var elements = new List<VisualElement>
            {
                ui.Row(
                    ui.Button("All Off", SetAllPatternsOff),
                    ui.Label(() => $"{CountEnabled()} / {_patterns.Length} on")),
                ui.Space()
            };
            foreach (var pattern in _patterns)
            {
                var target = pattern;
                elements.Add(ui.Toggle(target.Name, () => target.Enabled, value => target.Enabled = value));
                elements.Add(ui.Dynamic(() => target.Error,
                    () => target.Error == null ? null : ui.Label($"{target.Name} skipped: {target.Error}")));
            }

            return ui.Column(elements.ToArray());
        }

        private VisualElement CreateDisplayPage(ConsoleSettingsUi ui)
        {
            var fonts = new List<string>(TypeLayoutFont.ListFonts());
            var current = CurrentFontName();
            if (current.Length > 0 && !fonts.Contains(current)) fonts.Insert(0, current);

            return ui.Column(
                ui.Choice("Font", fonts, () => fonts.IndexOf(CurrentFontName()),
                    index => _fontName.Set(fonts[index])),
                ui.Color(_color, "Color"),
                ui.Slider(_margin, "Safe Area Margin", 0f, 300f),
                ui.Toggle(_showGuides, "Guides"),
                ui.Label("Guides: cyan = safe area, yellow = paths, magenta = glyph anchors."));
        }
    }
}
