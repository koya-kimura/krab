using System.Collections.Generic;
using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // Paint, lines, mosaic and stretch, the console settings and the MIDI pads.
    public sealed partial class ArborLayerEffects : IConsoleSettings
    {
        private const string MidiPrefix = "World.Arbor.";
        private const string Key = "Arbor Look ";

        private static readonly string[] LineModeNames = { "線の色", "物体の色" };

        private readonly PrefsBool _paint = new(Key + "Paint", false);
        private readonly PrefsFloat _paintAmount = new(Key + "Paint Amount", 1f);
        private readonly PrefsFloat _shade = new(Key + "Shade", 0.85f);
        private readonly PrefsFloat _paintDetail = new(Key + "Paint Detail", 0.6f);
        private readonly PrefsInt _shadeSteps = new(Key + "Shade Steps", 3);
        private readonly PrefsBool _plainBackground = new(Key + "Plain Background", false);

        private readonly PrefsBool _outline = new(Key + "Outline", false);
        private readonly PrefsFloat _outlineWidth = new(Key + "Outline Width", 2f);
        private readonly PrefsBool _edge = new(Key + "Edge", false);
        private readonly PrefsFloat _edgeThreshold = new(Key + "Edge Threshold", 0.12f);
        private readonly PrefsInt _lineMode = new(Key + "Line Mode", 0);
        private readonly PrefsColor _lineColor = new(Key + "Line Color", new Color(0.06f, 0.06f, 0.07f));

        private readonly PrefsBool _mosaic = new(Key + "Mosaic", false);
        private readonly PrefsFloat _mosaicSize = new(Key + "Mosaic Size", 16f);
        private readonly PrefsFloat _mosaicRandom = new(Key + "Mosaic Random", 8f);
        private readonly PrefsFloat _mosaicTone = new(Key + "Mosaic Tone", 0.35f);

        private readonly PrefsBool _stretch = new(Key + "Stretch", false);
        private readonly PrefsFloat _stretchWidth = new(Key + "Stretch Width", 120f);
        private readonly PrefsFloat _stretchShare = new(Key + "Stretch Share", 0.7f);
        private readonly PrefsInt _stretchReach = new(Key + "Stretch Reach", 5);

        private readonly WorldMidiActions _midi = new();

        private int _mosaicSeed;
        private int _stretchSeed;

        public string SettingsTitle => "Arbor Look";

        /// <summary>What is on, in a few words, for the show console.</summary>
        public string Summary
        {
            get
            {
                var on = Effects.Where(effect => effect.On.Get()).Select(effect => effect.Label).ToArray();
                var look = on.Length == 0 ? "そのまま" : string.Join("・", on);
                return $"{CurrentPalette.Name} ・ {look} ・ コマ {FramesSummary}";
            }
        }

        private IEnumerable<(string Label, string Midi, PrefsBool On)> Effects
        {
            get
            {
                yield return ("塗り", "Paint", _paint);
                yield return ("背景単色", "Plain Background", _plainBackground);
                yield return ("輪郭", "Outline", _outline);
                yield return ("線画", "Edge", _edge);
                yield return ("モザイク", "Mosaic", _mosaic);
                yield return ("残像", "Feedback", _feedback);
                yield return ("引き伸ばし", "Stretch", _stretch);
            }
        }

        /// <summary>
        /// The keys to show in the show console's look panel, by tab and group, as
        /// <see cref="Krab.Console.Prefs.ConsoleSettingsPanels"/> takes them.
        /// </summary>
        public static (string Tab, (string Group, string[] Keys)[] Groups)[] LiveTabs => new[]
        {
            ("塗り", new[]
            {
                ("塗り", new[]
                {
                    Key + "Paint|塗り", Key + "Plain Background|背景単色", MidiPrefix + "Look Colors|色を選び直す",
                    MidiPrefix + "Look Background|背景の色", Key + "Paint Amount|量", Key + "Shade|陰の濃さ",
                    Key + "Shade Steps|陰の段階", Key + "Paint Detail|元の明暗"
                }),
                ("パレット", new[] { Key + "Palette|パレット" })
            }),
            ("線・モザイク", new[]
            {
                ("線", new[]
                {
                    Key + "Outline|輪郭", Key + "Edge|線画", Key + "Outline Width|輪郭の太さ", Key + "Edge Threshold|線画のしきい値",
                    Key + "Line Mode|線の色"
                }),
                ("モザイク", new[]
                {
                    Key + "Mosaic|モザイク", MidiPrefix + "Look Mosaic Shuffle|選び直す", Key + "Mosaic Size|基準の大きさ",
                    Key + "Mosaic Random|ランダム幅", Key + "Mosaic Tone|セルの濃淡"
                }),
                ("", new[] { MidiPrefix + "Look Off|全部オフ" })
            }),
            ("残像・引き伸ばし", new[]
            {
                ("残像（被写体）", new[]
                {
                    Key + "Feedback|残像", MidiPrefix + "Look Feedback Clear|消す", Key + "Feedback Keep|残り",
                    Key + "Feedback Clear Beats|拍で消す",
                    Key + "Feedback Zoom|ズーム", Key + "Feedback Turn|回転", Key + "Feedback Drift X|横へ",
                    Key + "Feedback Drift Y|縦へ"
                }),
                ("引き伸ばし（背景）", new[]
                {
                    Key + "Stretch|引き伸ばし", MidiPrefix + "Look Stretch Shuffle|選び直す", Key + "Stretch Width|帯の幅",
                    Key + "Stretch Share|割合", Key + "Stretch Reach|届く範囲"
                })
            })
        };

        /// <summary>The held frames' keys for the show console, as <see cref="LiveTabs"/>.</summary>
        public static (string Group, string[] Keys)[] FramesLive => new[]
        {
            ("コマ落とし", new[]
            {
                Key + "Frames Rate|更新", Key + "Frames Target|対象", MidiPrefix + "Frames Next|次の更新",
                MidiPrefix + "Frames Target|次の対象", MidiPrefix + "Frames Off|毎フレーム"
            })
        };

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Row(Effects.Select(effect => ui.Toggle(effect.On, effect.Label, MidiPrefix + "Look " + effect.Midi,
                    $"Look {effect.Midi} On / Off")).ToArray()),
                ui.Button("全部オフ", AllOff, MidiPrefix + "Look Off", "Look All Off"),
                ui.Section("塗り（idを持つ物体をパレットの色で塗り、深度の傾きで陰を付ける）"),
                ui.Choice(_palette, "パレット", PaletteNames),
                ui.Row(
                    ui.Button("次のパレット", NextPalette, MidiPrefix + "Look Palette", "Look Next Palette"),
                    ui.Button("色を選び直す", ShuffleColors, MidiPrefix + "Look Colors", "Look Shuffle Colors"),
                    ui.Button("背景の色", NextBackground, MidiPrefix + "Look Background", "Look Next Background")),
                ui.Slider(_paintAmount, "塗り：量", 0f, 1f),
                ui.Slider(_shade, "塗り：陰の濃さ", 0f, 1f),
                ui.Slider(_shadeSteps, "塗り：陰の段階（0でなめらか）", 0, 6),
                ui.Slider(_paintDetail, "塗り：元の明暗（元の絵の光と質感を残す）", 0f, 1f),
                ui.Section("線"),
                ui.Slider(_outlineWidth, "輪郭：太さ（px）", 1f, 12f),
                ui.Slider(_edgeThreshold, "線画：しきい値", 0.01f, 1f),
                ui.Choice(_lineMode, "線の色", LineModeNames),
                ui.Color(_lineColor, "線の色"),
                ui.Section("モザイク（物体ごとに、基準の大きさ ± ランダム幅）"),
                ui.Slider(_mosaicSize, "基準の大きさ（px）", 2f, 128f),
                ui.Slider(_mosaicRandom, "ランダム幅（px）", 0f, 64f),
                ui.Slider(_mosaicTone, "セルの濃淡（塗りのとき、セルごとに明るさをばらす）", 0f, 1f),
                ui.Button("選び直す", ShuffleMosaic, MidiPrefix + "Look Mosaic Shuffle", "Look Mosaic Shuffle"),
                CreateFeedbackSettings(ui),
                ui.Section("引き伸ばし（背景の層、縦の帯ごとに1列を横へ）"),
                ui.Slider(_stretchWidth, "帯の幅（px）", 8f, 480f),
                ui.Slider(_stretchShare, "割合", 0f, 1f),
                ui.Slider(_stretchReach, "届く範囲（帯）", 0, 8),
                ui.Button("選び直す", ShuffleStretch, MidiPrefix + "Look Stretch Shuffle", "Look Stretch Shuffle"),
                CreateFramesSettings(ui),
                ui.Section("パレット（編集できる）"),
                CreatePaletteSettings(ui));
        }

        private void ShuffleMosaic() => _mosaicSeed = (_mosaicSeed + 1) % 4096;

        private void ShuffleStretch() => _stretchSeed = (_stretchSeed + 1) % 4096;

        private void AllOff()
        {
            foreach (var (_, _, on) in Effects) on.Set(false);
            FramesOff();
        }

        private void RegisterMidi()
        {
            foreach (var (_, id, on) in Effects)
                _midi.AddToggle(MidiPrefix + "Look " + id, () => on.Get(), value => on.Set(value));
            _midi.Add(MidiPrefix + "Look Off", AllOff);
            _midi.Add(MidiPrefix + "Look Palette", NextPalette);
            _midi.Add(MidiPrefix + "Look Colors", ShuffleColors);
            _midi.Add(MidiPrefix + "Look Background", NextBackground);
            _midi.Add(MidiPrefix + "Look Mosaic Shuffle", ShuffleMosaic);
            _midi.Add(MidiPrefix + "Look Stretch Shuffle", ShuffleStretch);
            _midi.Add(MidiPrefix + "Look Feedback Clear", ClearFeedback);
            _midi.Add(MidiPrefix + "Frames Next", NextRate);
            _midi.Add(MidiPrefix + "Frames Target", NextTarget);
            _midi.Add(MidiPrefix + "Frames Off", FramesOff);
        }
    }
}
