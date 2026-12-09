using System;
using Krab.Console.Settings;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cutout;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The settings worth touching during the show, in four panels: 塗り (the look: each layer's pattern and colors,
    // feedback, stretch and the palette, under a line saying what is on), コマ (held frames and the subject layer they
    // may keep apart) and 文字・演出 (Type Layout's patterns, the world's few live settings), 配置 (the world's objects floated in a layout). 保管庫: every setting,
    // searchable.
    public sealed partial class ShowConsole
    {
        private const string SelectedSettingsKey = "Krab.Shows.2612.Console.Settings";
        private const string PaintTabKey = "Krab.Shows.2612.Console.PaintTab";
        private const string LookTabKey = "Krab.Shows.2612.Console.LookTab";
        private const string PaintPanelId = "paint";
        private const string FramesPanelId = "frames";
        private const string LookPanelId = "look";
        private const string ArrangementPanelId = "arrangement";

        // PrefsGUI keys (without the "World." prefix) or MIDI ids of buttons, by group, each optionally followed by
        // "|" and the name to show. Add or remove freely; the rest stays in 保管庫.
        private static readonly (string Group, string[] Keys)[] SubjectSettings =
        {
            ("被写体の層", new[] { "Arbor Fill Share|割合" }),
            ("パッド（押すたびに）", new[] { "World.Arbor.Fill Pick|被写体 seed" })
        };

        private static readonly (string Group, string[] Keys)[] LookSettings =
        {
            ("世界", new[] { "World Zone Fade Beats|切り替え（拍）", "World Zone Whiteout|白飛び", "Arbor Fog Density|霧" }),
            ("カメラ", new[] { "Arbor Camera Zoom|ズーム", "Arbor Camera Noise|揺れ" }),
            ("レイヤー", new[] { "Layers Type Layout Visible|文字", "Layers World Visible|世界" })
        };

        private ConsoleSettingsPanels _settings;
        private ArborCutoutFill _fill;
        private ArborLayerEffects _effects;
        private WorldArrangement _arrangement;

        private void RegisterSettings()
        {
            _settings = new ConsoleSettingsPanels(_ui, Array.Empty<(string, string[])>(), SelectedSettingsKey);
            _console.Register(new ConsolePanel(PaintPanelId, "塗り", CreatePaint, "◐"));
            _console.Register(new ConsolePanel(FramesPanelId, "コマ", CreateFrames, "▦"));
            _console.Register(new ConsolePanel(LookPanelId, "文字・演出", CreateLook, "◇"));
            _console.Register(new ConsolePanel(ArrangementPanelId, "配置", CreateArrangement, "◌"));
            _settings.Register(_console);
        }

        private void BuildSettings()
        {
            _settings?.Build();
            RegisterTextMidi();
        }

        // What is on the screen now, over the tabs.
        private VisualElement CreatePaint()
        {
            if (!_effects) _effects = FindFirstObjectByType<ArborLayerEffects>();
            var summary = Summary(() => _effects ? _effects.Summary : "塗りがありません");
            var tabs = new ConsoleTabs(PaintTabKey);
            foreach (var (tab, groups) in ArborLayerEffects.LiveTabs)
                tabs.Page(tab, () => _settings.CreateLive(groups));

            return ConsoleUi.Stack(summary, tabs.Build());
        }

        private VisualElement CreateFrames()
        {
            if (!_fill) _fill = FindFirstObjectByType<ArborCutoutFill>();
            var summary = Summary(() => _fill ? _fill.Summary : "被写体の層がありません");
            return ConsoleUi.Stack(_settings.CreateLive(ArborLayerEffects.FramesLive), summary,
                _settings.CreateLive(SubjectSettings));
        }

        private VisualElement CreateLook()
        {
            return new ConsoleTabs(LookTabKey)
                .Page("文字", CreateText)
                .Page("演出", () => _settings.CreateLive(LookSettings))
                .Build();
        }

        private VisualElement CreateArrangement()
        {
            if (!_arrangement) _arrangement = FindFirstObjectByType<WorldArrangement>();
            var summary = Summary(() => _arrangement ? _arrangement.Summary : "配置がありません");
            return ConsoleUi.Stack(summary, _settings.CreateLive(WorldArrangement.Live));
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
