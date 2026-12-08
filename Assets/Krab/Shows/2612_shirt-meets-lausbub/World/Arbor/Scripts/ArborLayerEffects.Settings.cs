using System.Collections.Generic;
using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // Each layer's effects, the shared line and paper colors, the console settings and the MIDI pads.
    public sealed partial class ArborLayerEffects : IConsoleSettings
    {
        private const string MidiPrefix = "World.Arbor.";

        private readonly Layer _background = new("Background", "背景");
        private readonly Layer _subject = new("Subject", "被写体");
        private readonly PrefsColor _lineColor = new("Arbor Layer Line Color", new Color(0.08f, 0.09f, 0.09f));
        private readonly PrefsColor _paperColor = new("Arbor Layer Paper Color", new Color(0.86f, 0.84f, 0.78f));
        private readonly WorldMidiActions _midi = new();

        public string SettingsTitle => "Arbor Layer Effects";

        /// <summary>The effects on, per layer, in a few words, for the show console.</summary>
        public string Summary => $"背景 {_background.Summary} ・ 被写体 {_subject.Summary}";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                _background.CreateSettings(ui),
                _subject.CreateSettings(ui),
                ui.Section("色（両方の層で共通）"),
                ui.Color(_lineColor, "線"),
                ui.Color(_paperColor, "紙"));
        }

        /// <summary>
        /// The keys to show for one layer's tab in the show console, by group, as <see cref="ConsoleSettingsPanels"/>
        /// takes them.
        /// </summary>
        public static (string Group, string[] Keys)[] LiveGroups(bool subject) => Layer.LiveGroups(subject ? "Subject" : "Background");

        private void RegisterMidi()
        {
            _background.RegisterMidi(_midi);
            _subject.RegisterMidi(_midi);
        }

        private sealed class Layer
        {
            private readonly string _name;
            private readonly string _label;
            private readonly PrefsBool _stretch;
            private readonly PrefsFloat _stretchWidth;
            private readonly PrefsFloat _stretchShare;
            private readonly PrefsInt _stretchReach;
            private readonly PrefsBool _mosaic;
            private readonly PrefsFloat _mosaicCell;
            private readonly PrefsBool _posterize;
            private readonly PrefsInt _levels;
            private readonly PrefsBool _edge;
            private readonly PrefsFloat _edgeThreshold;
            private readonly PrefsFloat _edgeWidth;
            private readonly PrefsFloat _edgeOnly;
            private readonly PrefsBool _mono;
            private readonly PrefsBool _invert;
            private readonly PrefsBool _fill;
            private readonly PrefsFloat _fillAmount;
            private readonly PrefsBool _outline;
            private readonly PrefsFloat _outlineWidth;
            private int _seed;

            public Layer(string name, string label)
            {
                _name = name;
                _label = label;
                var key = Key(name);
                _stretch = new PrefsBool(key + "Stretch", false);
                _stretchWidth = new PrefsFloat(key + "Stretch Width", 120f);
                _stretchShare = new PrefsFloat(key + "Stretch Share", 0.7f);
                _stretchReach = new PrefsInt(key + "Stretch Reach", 5);
                _mosaic = new PrefsBool(key + "Mosaic", false);
                _mosaicCell = new PrefsFloat(key + "Mosaic Cell", 16f);
                _posterize = new PrefsBool(key + "Posterize", false);
                _levels = new PrefsInt(key + "Posterize Levels", 4);
                _edge = new PrefsBool(key + "Edge", false);
                _edgeThreshold = new PrefsFloat(key + "Edge Threshold", 0.12f);
                _edgeWidth = new PrefsFloat(key + "Edge Width", 1f);
                _edgeOnly = new PrefsFloat(key + "Edge Only", 0f);
                _mono = new PrefsBool(key + "Mono", false);
                _invert = new PrefsBool(key + "Invert", false);
                _fill = new PrefsBool(key + "Fill", false);
                _fillAmount = new PrefsFloat(key + "Fill Amount", 1f);
                _outline = new PrefsBool(key + "Outline", false);
                _outlineWidth = new PrefsFloat(key + "Outline Width", 3f);
            }

            public bool AnyOn => Effects.Any(effect => effect.On.Get());

            // x = 0 off, else 1 + how many strips away the column may be read; y = strip width (px), z = share of the
            // strips drawn out, w = seed (picks the strips and their columns).
            public Vector4 StretchParams =>
                new(_stretch.Get() ? 1f + Mathf.Max(0, _stretchReach.Get()) : 0f, Mathf.Max(1f, _stretchWidth.Get()),
                    _stretchShare.Get(), _seed);

            // x = mosaic cell (px, 0 off), y = posterize levels (0 off), z = mono, w = negative.
            public Vector4 LookParams =>
                new(_mosaic.Get() ? Mathf.Max(1f, _mosaicCell.Get()) : 0f, _posterize.Get() ? Mathf.Max(2, _levels.Get()) : 0f,
                    _mono.Get() ? 1f : 0f, _invert.Get() ? 1f : 0f);

            // x = on, y = threshold, z = width (px), w = paper under the lines (0..1).
            public Vector4 EdgeParams =>
                new(_edge.Get() ? 1f : 0f, _edgeThreshold.Get(), Mathf.Max(1f, _edgeWidth.Get()), _edgeOnly.Get());

            // x = fill amount (0 off), y = outline width (px, 0 off).
            public Vector4 FillParams =>
                new(_fill.Get() ? _fillAmount.Get() : 0f, _outline.Get() ? Mathf.Max(1f, _outlineWidth.Get()) : 0f, 0f, 0f);

            public string Summary
            {
                get
                {
                    var on = Effects.Where(effect => effect.On.Get()).Select(effect => effect.Label).ToArray();
                    return on.Length == 0 ? "なし" : string.Join("・", on);
                }
            }

            private IEnumerable<(string Label, string Midi, PrefsBool On)> Effects
            {
                get
                {
                    yield return ("引き伸ばし", "Stretch", _stretch);
                    yield return ("モザイク", "Mosaic", _mosaic);
                    yield return ("ポスタリゼーション", "Posterize", _posterize);
                    yield return ("線画", "Edge", _edge);
                    yield return ("モノクロ", "Mono", _mono);
                    yield return ("反転", "Invert", _invert);
                    yield return ("単色", "Fill", _fill);
                    yield return ("輪郭", "Outline", _outline);
                }
            }

            public static (string Group, string[] Keys)[] LiveGroups(string name)
            {
                var key = Key(name);
                var midi = MidiKey(name);
                return new[]
                {
                    ("効果", new[]
                    {
                        key + "Stretch", key + "Mosaic", key + "Posterize", key + "Edge", key + "Mono", key + "Invert",
                        key + "Fill", key + "Outline", midi + "Shuffle|選び直す", midi + "Off|全部オフ"
                    }),
                    ("引き伸ばし", new[] { key + "Stretch Width|帯の幅", key + "Stretch Share|割合", key + "Stretch Reach|届く範囲" }),
                    ("モザイク・ポスタリゼーション", new[] { key + "Mosaic Cell|セル", key + "Posterize Levels|段階" }),
                    ("線画", new[] { key + "Edge Threshold|しきい値", key + "Edge Width|太さ", key + "Edge Only|紙" }),
                    ("単色・輪郭", new[] { key + "Fill Amount|単色の量", key + "Outline Width|輪郭の太さ" })
                };
            }

            public VisualElement CreateSettings(ConsoleSettingsUi ui)
            {
                var midi = MidiKey(_name);
                return ui.Column(
                    ui.Section(_label),
                    ui.Row(Effects.Select(effect => ui.Toggle(effect.On, effect.Label, midi + effect.Midi,
                        $"{_name} {effect.Midi} On / Off")).ToArray()),
                    ui.Row(
                        ui.Button("選び直す", Shuffle, midi + "Shuffle", $"{_name} Shuffle"),
                        ui.Button("全部オフ", AllOff, midi + "Off", $"{_name} All Off")),
                    ui.Slider(_stretchWidth, "引き伸ばし：帯の幅（px）", 8f, 480f),
                    ui.Slider(_stretchShare, "引き伸ばし：割合", 0f, 1f),
                    ui.Slider(_stretchReach, "引き伸ばし：届く範囲（帯）", 0, 8),
                    ui.Slider(_mosaicCell, "モザイク：セル（px）", 2f, 128f),
                    ui.Slider(_levels, "ポスタリゼーション：段階", 2, 12),
                    ui.Slider(_edgeThreshold, "線画：しきい値", 0.01f, 1f),
                    ui.Slider(_edgeWidth, "線画：太さ（px）", 1f, 8f),
                    ui.Slider(_edgeOnly, "線画：紙", 0f, 1f),
                    ui.Slider(_fillAmount, "単色：量", 0f, 1f),
                    ui.Slider(_outlineWidth, "輪郭：太さ（px）", 1f, 16f));
            }

            public void RegisterMidi(WorldMidiActions actions)
            {
                var midi = MidiKey(_name);
                foreach (var (_, id, on) in Effects)
                    actions.AddToggle(midi + id, () => on.Get(), value => on.Set(value));
                actions.Add(midi + "Shuffle", Shuffle);
                actions.Add(midi + "Off", AllOff);
            }

            // Draws out other strips (and other columns in them).
            private void Shuffle() => _seed = (_seed + 1) % 4096;

            private void AllOff()
            {
                foreach (var (_, _, on) in Effects) on.Set(false);
            }

            private static string Key(string name) => $"Arbor Layer {name} ";

            private static string MidiKey(string name) => $"{MidiPrefix}Layer {name} ";
        }
    }
}
