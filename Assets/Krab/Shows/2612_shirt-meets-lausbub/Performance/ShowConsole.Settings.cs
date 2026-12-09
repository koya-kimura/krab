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
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The settings worth touching during the show, each with what it is about: 塗り (each layer's pattern and colors and
    // the palette, under a line saying what is on), コマ (held frames), 文字 (Type Layout's patterns and words), 配置
    // (the world's objects floated in a layout), 照明 (stage lights and the time of day); the world's and the camera's
    // few live settings sit in their own panels. 保管庫: every setting, by group, searchable.
    public sealed partial class ShowConsole
    {
        private const string SelectedSettingsKey = "Krab.Shows.2612.Console.Settings";
        private const string PaintTabKey = "Krab.Shows.2612.Console.PaintTab";
        private const string PaintPanelId = "paint";
        private const string FramesPanelId = "frames";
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
            _console.Register(new ConsolePanel(PaintPanelId, "塗り", CreatePaint, "◐"));
            _console.Register(new ConsolePanel(FramesPanelId, "コマ", CreateFrames, "▦"));
            _console.Register(new ConsolePanel(TextPanelId, "文字", CreateTextPanel, "◇"));
            _console.Register(new ConsolePanel(ArrangementPanelId, "配置", CreateArrangement, "◌"));
            _console.Register(new ConsolePanel(LightsPanelId, "照明", CreateLights, "✦"));
            _settings.Register(_console);
        }

        private void BuildSettings()
        {
            _settings?.Build();
            RegisterTextMidi();
            RegisterTempoMidi();
        }

        // What is on the screen now, over the tabs.
        private VisualElement CreatePaint()
        {
            var summary = Summary(() => _effects ? _effects.Summary : "塗りがありません");
            var tabs = new ConsoleTabs(PaintTabKey);
            foreach (var (tab, groups) in WorldLayerEffects.LiveTabs)
                tabs.Page(tab, () => _settings.CreateLive(groups));
            tabs.Page("パレット", CreatePalette);

            return ConsoleUi.Stack(summary, tabs.Build());
        }

        private VisualElement CreateFrames()
        {
            var summary = Summary(() => _fill ? _fill.Summary : "被写体の層がありません");
            return ConsoleUi.Stack(_settings.CreateLive(WorldLayerEffects.FramesLive), summary);
        }

        private VisualElement CreateTextPanel() => ConsoleUi.Stack(_settings.CreateLive(TextSettings), CreateText());

        private VisualElement CreateArrangement()
        {
            var summary = Summary(() => _arrangement ? _arrangement.Summary : "配置がありません");
            return ConsoleUi.Stack(summary, _settings.CreateLive(WorldArrangement.Live));
        }

        private VisualElement CreateLights()
        {
            var summary = Summary(() => _spotlights ? _spotlights.Summary : "照明がありません");
            return ConsoleUi.Stack(summary, _settings.CreateLive(WorldSpotlights.Live),
                _settings.CreateLive(WorldAtmosphere.TimeLive));
        }

        private static Label Summary(Func<string> text)
        {
            var summary = ConsoleUi.Label(string.Empty);
            summary.style.color = ConsolePalette.Accent;
            summary.style.marginBottom = 4f;
            summary.schedule.Execute(() => summary.text = text()).Every(200);
            return summary;
        }
    }
}
