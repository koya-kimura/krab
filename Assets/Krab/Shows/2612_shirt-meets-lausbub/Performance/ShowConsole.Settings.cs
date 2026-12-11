using System;
using System.Collections.Generic;
using Krab.Common.Views;
using Krab.Console.Settings;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using Krab.Shows.ShirtMeetsLausbub.World.Shapes;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The settings worth touching during the show, each with what it is about: 塗り (each layer's pattern and colors and
    // the palette), 文字 (Type Layout's patterns and words), 配置
    // (the world's objects floated in a layout), 照明 (stage lights and the time of day); the world's and the camera's
    // few live settings sit in their own panels. 保管庫: every setting, by group, searchable.
    public sealed partial class ShowConsole
    {
        private const string SelectedSettingsKey = "Krab.Shows.2612.Console.Settings";
        private const string PaintTabKey = "Krab.Shows.2612.Console.PaintTab";
        private const string PaintPanelId = "paint";
        private const string TextPanelId = "text";
        private const string ArrangementPanelId = "arrangement";
        private const string LightsPanelId = "lights";

        // PrefsGUI keys (without the "World." prefix) or MIDI ids of buttons, by group, each optionally followed by
        // "|" and the name to show. Add or remove freely; the rest stays in 保管庫.

        private static readonly (string Group, string[] Keys)[] WorldSettings =
        {
            ("切り替え", new[] { "World Zone Fade Beats|フェード（拍、0でカット）", "World Zone Whiteout|白飛び" }),
            ("見え方", new[] { "Arbor Fog Density|霧", "Layers World Visible|世界を出す" })
        };

        private static readonly (string Group, string[] Keys)[] CameraSettings =
        {
            ("構図", new[] { "Arbor Camera Zoom|ズーム", "Arbor Camera Noise|揺れ" })
        };

        private static readonly (string Group, string[] Keys)[] TextSettings =
        {
            ("表示", new[] { "Layers Type Layout Visible|文字を出す" })
        };

        // How the 保管庫 lists the components: by what they are about, named in Japanese.
        private static readonly (string Title, string Group, string Name)[] VaultDirectory =
        {
            ("World Zones", "世界", "世界の切り替え"),
            ("World Arrangement", "世界", "配置"),
            ("World Shapes", "図形", "図形"),
            ("Performance", "図形", "ShapeSynthのプリセットとルーパー"),
            ("Skyline City", "世界", "街"),
            ("Skyline Traffic", "世界", "街の車"),
            ("Lake", "世界", "湖"),
            ("Arbor Forest", "世界", "森の木"),
            ("Arbor Grass", "世界", "森の草"),
            ("Arbor Fauna", "世界", "森の動物"),
            ("Arbor Path", "世界", "森の道"),
            ("Arbor Wind", "世界", "風"),
            ("Arbor Atmosphere", "空気と光", "空・霧・光・時刻"),
            ("World Spotlights", "空気と光", "スポットライト"),
            ("World Light Dots", "空気と光", "照明の丸"),
            ("Arbor God Rays", "空気と光", "光芒"),
            ("Arbor Dust", "空気と光", "塵"),
            ("Arbor Grade", "空気と光", "色調"),
            ("Arbor Focus", "空気と光", "ピント"),
            ("Arbor Look", "塗り", "塗り・パレット・コマ"),
            ("Arbor Subjects", "塗り", "被写体の種類"),
            ("Arbor Camera", "カメラ", "カメラ"),
            ("Type Layout", "文字", "文字"),
            ("BPM", "テンポと出力", "BPM"),
            ("Tap Tempo", "テンポと出力", "タップテンポ"),
            ("Frame Rate", "テンポと出力", "フレームレート"),
            ("Layers", "テンポと出力", "レイヤー"),
            ("Output Texture", "テンポと出力", "出力"),
            ("Syphon", "テンポと出力", "Syphon"),
            ("Spout", "テンポと出力", "Spout"),
            ("MPD218 Simulator", "MIDI", "MPD218"),
            ("APC mini mk2 Simulator", "MIDI", "APC mini mk2")
        };

        private ConsoleSettingsPanels _settings;
        private WorldCutoutFill _fill;
        private WorldLayerEffects _effects;
        private WorldArrangement _arrangement;
        private WorldSpotlights _spotlights;
        private IEnumerable<ISettingsTarget> _settingsTargets;

        private void RegisterSettings()
        {
            _settings = new ConsoleSettingsPanels(_ui, _settingsTargets, Array.Empty<(string, string[])>(),
                SelectedSettingsKey);
            _settings.SetDirectory(VaultDirectory);
            _console.Register(new ConsolePanel(PaintPanelId, "エフェクト", CreatePaint, "◐"));
            _console.Register(new ConsolePanel(TextPanelId, "文字", CreateTextPanel, "◇"));
            _console.Register(new ConsolePanel(ArrangementPanelId, "配置", CreateArrangement, "◌"));
            _console.Register(new ConsolePanel(ShapesPanelId, "図形", CreateShapes, "△"));
            _console.Register(new ConsolePanel(LightsPanelId, "照明", CreateLights, "✦"));
            _settings.Register(_console);
        }

        private void BuildSettings()
        {
            _settings?.Build();
            RegisterTextMidi();
            RegisterTempoMidi();
        }

        private VisualElement CreatePaint()
        {
            var tabs = new ConsoleTabs(PaintTabKey);
            foreach (var (tab, groups) in WorldLayerEffects.LiveTabs)
                tabs.Page(tab, () => _settings.CreateLive(groups));
            tabs.Page("パレット", CreatePalette);
            return tabs.Build();
        }

        private VisualElement CreateTextPanel() => ConsoleUi.Stack(_settings.CreateLive(TextSettings), CreateText());

        private VisualElement CreateArrangement() => _settings.CreateLive(WorldArrangement.Live);

        private VisualElement CreateLights() => ConsoleUi.Stack(_settings.CreateLive(WorldSpotlights.Live),
            _settings.CreateLive(WorldLightCircles.Live), _settings.CreateLive(WorldGodRays.Live),
            _settings.CreateLive(WorldAtmosphere.TimeLive));
    }
}
