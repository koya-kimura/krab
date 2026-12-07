using System;
using Krab.Console.Prefs;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The settings worth touching during the show, in three panels, each with tabs: 切り抜き (静, which subjects, colors,
    // under a line saying what is on the screen), レイヤー効果 (the background's and the subjects' effects) and 文字・演出
    // (Type Layout's patterns, the world's look). 保管庫: every setting, searchable.
    public sealed partial class ShowConsole
    {
        private const string SelectedSettingsKey = "Krab.Shows.2612.Console.Settings";
        private const string CutoutTabKey = "Krab.Shows.2612.Console.CutoutTab";
        private const string LayersTabKey = "Krab.Shows.2612.Console.LayersTab";
        private const string LookTabKey = "Krab.Shows.2612.Console.LookTab";
        private const string CutoutPanelId = "cutout";
        private const string LayersPanelId = "layers";
        private const string LookPanelId = "look";

        // PrefsGUI keys (without the "World." prefix) or MIDI ids of buttons, by group, each optionally followed by
        // "|" and the name to show. Add or remove freely.
        private static readonly (string Tab, (string Group, string[] Keys)[] Groups)[] CutoutTabs =
        {
            ("静", new[]
            {
                ("静", new[]
                {
                    "Arbor Still Screen", "World.Arbor.Still", "World.Arbor.Still Shift", "World.Arbor.Still Unshift",
                    "Arbor Still Scatter", "World.Arbor.Still Screen"
                }),
                ("ランダム静", new[] { "Arbor Still Random Chance", "Arbor Still Random Beats", "Arbor Still Random" })
            }),
            ("対象", new[]
            {
                ("動と静で共通", new[]
                {
                    "Arbor Cutout Animals", "Arbor Cutout Sea Life", "Arbor Cutout Cars", "Arbor Cutout Buckets",
                    "Arbor Cutout Buildings", "Arbor Cutout Trees", "Arbor Fill Share", "World.Arbor.Fill Pick"
                })
            }),
            ("色", new[]
            {
                ("色", new[]
                {
                    "Arbor Fill Color Mode", "Arbor Fill Color Index", "Arbor Fill Color Cycle Beats",
                    "World.Arbor.Fill Color", "Arbor Fill Color Cycle"
                })
            })
        };

        private static readonly (string Group, string[] Keys)[] LookSettings =
        {
            ("世界", new[] { "World Zone Fade Beats|切り替え（拍）", "World Zone Whiteout|白飛び" }),
            ("空気", new[] { "Arbor Fog Density|霧", "Arbor Ambient|環境光", "Arbor Key Light|主光" }),
            ("カメラ", new[] { "Arbor Camera Zoom|ズーム", "Arbor Camera Noise|揺れ" }),
            ("効果", new[] { "Arbor Grade|色調", "Arbor Dust|塵", "Arbor Rays|光芒", "Arbor Focus|ぼかし" }),
            ("森", new[] { "Arbor Wind|風", "World.Arbor.Gust|突風" }),
            ("レイヤー", new[] { "Layers Type Layout Visible|文字", "Layers World Visible|世界" })
        };

        private ConsoleSettingsPanels _settings;
        private ArborCutoutStill _still;
        private ArborCutoutFill _fill;
        private ArborLayerEffects _effects;

        private void RegisterSettings()
        {
            _settings = new ConsoleSettingsPanels(_ui, Array.Empty<(string, string[])>(), SelectedSettingsKey);
            _console.Register(new ConsolePanel(CutoutPanelId, "切り抜き", CreateCutout, "✂"));
            _console.Register(new ConsolePanel(LayersPanelId, "レイヤー効果", CreateLayers, "▤"));
            _console.Register(new ConsolePanel(LookPanelId, "文字・演出", CreateLook, "◇"));
            _settings.Register(_console);
        }

        private void BuildSettings()
        {
            _settings?.Build();
            RegisterTextMidi();
        }

        // What is on the screen now, over the tabs.
        private VisualElement CreateCutout()
        {
            if (!_still) _still = FindFirstObjectByType<ArborCutoutStill>();
            if (!_fill) _fill = FindFirstObjectByType<ArborCutoutFill>();
            var summary = ConsoleUi.Label(string.Empty);
            summary.style.color = ConsolePalette.Accent;
            summary.style.marginBottom = 4f;
            summary.schedule.Execute(() => summary.text = CutoutSummary()).Every(200);

            var tabs = new ConsoleTabs(CutoutTabKey);
            foreach (var (tab, groups) in CutoutTabs)
                tabs.Page(tab, () => _settings.CreateLive(groups));

            return ConsoleUi.Stack(summary, tabs.Build());
        }

        // The effects on, over a tab per layer.
        private VisualElement CreateLayers()
        {
            if (!_effects) _effects = FindFirstObjectByType<ArborLayerEffects>();
            var summary = ConsoleUi.Label(string.Empty);
            summary.style.color = ConsolePalette.Accent;
            summary.style.marginBottom = 4f;
            summary.schedule.Execute(() => summary.text = _effects ? _effects.Summary : "レイヤー効果がありません").Every(200);

            var tabs = new ConsoleTabs(LayersTabKey)
                .Page("背景", () => _settings.CreateLive(ArborLayerEffects.LiveGroups(false)))
                .Page("被写体", () => _settings.CreateLive(ArborLayerEffects.LiveGroups(true)));
            return ConsoleUi.Stack(summary, tabs.Build());
        }

        private VisualElement CreateLook()
        {
            return new ConsoleTabs(LookTabKey)
                .Page("文字", CreateText)
                .Page("演出", () => _settings.CreateLive(LookSettings))
                .Build();
        }

        private string CutoutSummary()
        {
            if (_still && _still.Frozen) return _still.Summary;

            var still = _still ? _still.Summary : "動";
            return _fill ? $"{still} ・ {_fill.Summary}" : still;
        }
    }
}
