using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cutout
{
    // The layers' looks, the palette, the outline color, feedback and stretch; the console settings and the MIDI pads.
    public sealed partial class WorldLayerEffects : ISettingsTarget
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
                return $"{CurrentPalette.Name} ・ {_background.Summary} ・ {_subjects.Summary} ・ {_front.Summary}{effects} ・ コマ {FramesSummary}";
            }
        }

        private IEnumerable<(string Label, string Midi, PrefsBool On)> Effects
        {
            get
            {
                // 残像・引き伸ばし were retired; nothing here for now.
                yield break;
            }
        }

        /// <summary>
        /// The keys to show in the show console's look panel, by tab and group, as
        /// the show console's ConsoleSettingsPanels takes them.
        /// </summary>
        public static (string Tab, (string Group, string[] Keys)[] Groups)[] LiveTabs => new[]
        {
            ("背景", LayerLive("Background")),
            ("被写体", LayerLive("Subjects")),
            ("前面", LayerLive("Front")),
        };

        /// <summary>The palette tab's pads, under the console's own palette editor.</summary>
        public static (string Group, string[] Keys)[] PaletteLive => new[]
        {
            ("パッド（押すたびに）", new[] { MidiPrefix + "Look Colors|色 seed", MidiPrefix + "Look Off|全部オフ" })
        };

        /// <summary>The held frames' keys for the show console, as <see cref="LiveTabs"/>.</summary>
        public static (string Group, string[] Keys)[] FramesLive => new[]
        {
            ("コマ落とし", new[] { Key + "Frames Rate|更新", Key + "Frames Target|対象" })
        };

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Row(Effects.Select(effect => ui.Toggle(effect.On, effect.Label, MidiPrefix + "Look " + effect.Midi,
                    $"Look {effect.Midi} On / Off")).ToArray()),
                ui.Button("全部オフ", AllOff, MidiPrefix + "Look Off", "Look All Off"),
                ui.Section("パレット（塗りは物体ごとにパレットの色、idのないところは地の色）"),
                ui.Choice(_palette, "パレット", PaletteNames),
                ui.Button("色 seed", ShuffleColors, MidiPrefix + "Look Colors", "Look Color Seed"),
                ui.Color(_lineColor, "輪郭の色"),
                _background.CreateSettings(ui),
                _subjects.CreateSettings(ui),
                _front.CreateSettings(ui),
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
