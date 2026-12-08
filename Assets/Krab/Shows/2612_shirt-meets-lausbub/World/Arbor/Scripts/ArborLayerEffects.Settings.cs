using System.Collections.Generic;
using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // The layers' looks, the palette, the outline color, feedback and stretch; the console settings and the MIDI pads.
    public sealed partial class ArborLayerEffects : IConsoleSettings
    {
        private const string MidiPrefix = "World.Arbor.";
        private const string Key = "Arbor Look ";

        private readonly PrefsColor _lineColor = new(Key + "Line Color", new Color(0.06f, 0.06f, 0.07f));

        private readonly PrefsBool _stretch = new(Key + "Stretch", false);
        private readonly PrefsFloat _stretchWidth = new(Key + "Stretch Width", 120f);
        private readonly PrefsFloat _stretchShare = new(Key + "Stretch Share", 0.7f);
        private readonly PrefsInt _stretchReach = new(Key + "Stretch Reach", 5);

        private readonly WorldMidiActions _midi = new();

        private int _stretchSeed;

        public string SettingsTitle => "Arbor Look";

        /// <summary>What is on, in a few words, for the show console.</summary>
        public string Summary
        {
            get
            {
                var on = Effects.Where(effect => effect.On.Get()).Select(effect => effect.Label).ToArray();
                var effects = on.Length == 0 ? "" : " ・ " + string.Join("・", on);
                return $"{CurrentPalette.Name} ・ {_background.Summary} ・ {_subjects.Summary}{effects} ・ コマ {FramesSummary}";
            }
        }

        private IEnumerable<(string Label, string Midi, PrefsBool On)> Effects
        {
            get
            {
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
            ("背景", LayerLive("Background")),
            ("被写体", LayerLive("Subjects")),
            ("残像・引き伸ばし", new[]
            {
                ("残像（被写体）", new[]
                {
                    Key + "Feedback|残像", Key + "Feedback Keep|残り", Key + "Feedback Clear Beats|拍で消す",
                    Key + "Feedback Zoom|ズーム", Key + "Feedback Turn|回転", Key + "Feedback Drift X|横へ",
                    Key + "Feedback Drift Y|縦へ"
                }),
                ("引き伸ばし（背景）", new[]
                {
                    Key + "Stretch|引き伸ばし", Key + "Stretch Width|帯の幅", Key + "Stretch Share|割合",
                    Key + "Stretch Reach|届く範囲"
                }),
                ("パッド（押すたびに）", new[]
                {
                    MidiPrefix + "Look Feedback Clear|残像を消す", MidiPrefix + "Look Stretch Shuffle|帯を選び直す"
                })
            }),
            ("パレット", new[]
            {
                ("パレット", new[] { Key + "Palette|パレット", Key + "Line Color|輪郭の色" }),
                ("パッド（押すたびに）", new[]
                {
                    MidiPrefix + "Look Palette|次のパレット", MidiPrefix + "Look Colors|色を選び直す",
                    MidiPrefix + "Look Off|全部オフ"
                })
            })
        };

        /// <summary>The held frames' keys for the show console, as <see cref="LiveTabs"/>.</summary>
        public static (string Group, string[] Keys)[] FramesLive => new[]
        {
            ("コマ落とし", new[] { Key + "Frames Rate|更新", Key + "Frames Target|対象" }),
            ("パッド（押すたびに）", new[]
            {
                MidiPrefix + "Frames Next|次の更新", MidiPrefix + "Frames Target|次の対象", MidiPrefix + "Frames Off|毎フレーム"
            })
        };

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Row(Effects.Select(effect => ui.Toggle(effect.On, effect.Label, MidiPrefix + "Look " + effect.Midi,
                    $"Look {effect.Midi} On / Off")).ToArray()),
                ui.Button("全部オフ", AllOff, MidiPrefix + "Look Off", "Look All Off"),
                ui.Section("パレット（塗りは物体ごとにパレットの色、idのないところは地の色）"),
                ui.Choice(_palette, "パレット", PaletteNames),
                ui.Row(
                    ui.Button("次のパレット", NextPalette, MidiPrefix + "Look Palette", "Look Next Palette"),
                    ui.Button("色を選び直す", ShuffleColors, MidiPrefix + "Look Colors", "Look Shuffle Colors")),
                ui.Color(_lineColor, "輪郭の色"),
                _background.CreateSettings(ui),
                _subjects.CreateSettings(ui),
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

        private void ShuffleStretch() => _stretchSeed = (_stretchSeed + 1) % 4096;

        private void AllOff()
        {
            foreach (var (_, _, on) in Effects) on.Set(false);
            foreach (var layer in Layers) layer.Off();
            FramesOff();
        }

        private void RegisterMidi()
        {
            foreach (var (_, id, on) in Effects)
                _midi.AddToggle(MidiPrefix + "Look " + id, () => on.Get(), value => on.Set(value));
            foreach (var layer in Layers) layer.RegisterMidi(_midi);
            _midi.Add(MidiPrefix + "Look Off", AllOff);
            _midi.Add(MidiPrefix + "Look Palette", NextPalette);
            _midi.Add(MidiPrefix + "Look Colors", ShuffleColors);
            _midi.Add(MidiPrefix + "Look Stretch Shuffle", ShuffleStretch);
            _midi.Add(MidiPrefix + "Look Feedback Clear", ClearFeedback);
            _midi.Add(MidiPrefix + "Frames Next", NextRate);
            _midi.Add(MidiPrefix + "Frames Target", NextTarget);
            _midi.Add(MidiPrefix + "Frames Off", FramesOff);
        }
    }
}
