using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // The mask's settings (動), which subjects (shared with 静), the colors, the console panel and the MIDI pads.
    public sealed partial class ArborCutoutFill : IConsoleSettings
    {
        private const string MidiPrefix = "World.Arbor.";
        private const int KindCount = 6;

        private static readonly string[] ModeNames = { "塗り", "輪郭", "反転" };
        private static readonly string[] ColorModeNames = { "パレット", "種類ごと" };
        private static readonly string[] PaletteNames = { "1", "2", "3", "4" };

        private readonly PrefsBool _on = new("Arbor Fill", false);
        private readonly PrefsInt _mode = new("Arbor Fill Mode", 0);
        private readonly PrefsFloat _outlineWidth = new("Arbor Fill Outline Width", 3f);
        private readonly PrefsFloat _share = new("Arbor Fill Share", 0.6f);

        // In WorldCutoutKind order (from Animal); the keys are the old shutter's, so saved choices stay.
        private readonly (string Label, PrefsBool On, PrefsColor Color)[] _kinds =
        {
            ("動物", new PrefsBool("Arbor Cutout Animals", true), new PrefsColor("Arbor Fill Kind Color Animals", new Color(0.93f, 0.32f, 0.2f))),
            ("海", new PrefsBool("Arbor Cutout Sea Life", true), new PrefsColor("Arbor Fill Kind Color Sea Life", new Color(0.2f, 0.36f, 0.85f))),
            ("車", new PrefsBool("Arbor Cutout Cars", true), new PrefsColor("Arbor Fill Kind Color Cars", new Color(0.97f, 0.8f, 0.2f))),
            ("桶", new PrefsBool("Arbor Cutout Buckets", true), new PrefsColor("Arbor Fill Kind Color Buckets", new Color(0.95f, 0.55f, 0.7f))),
            ("ビル", new PrefsBool("Arbor Cutout Buildings", true), new PrefsColor("Arbor Fill Kind Color Buildings", new Color(0.97f, 0.96f, 0.93f))),
            ("木", new PrefsBool("Arbor Cutout Trees", false), new PrefsColor("Arbor Fill Kind Color Trees", new Color(0.35f, 0.7f, 0.4f)))
        };

        private readonly PrefsInt _colorMode = new("Arbor Fill Color Mode", 0);
        private readonly PrefsInt _colorIndex = new("Arbor Fill Color Index", 0);
        private readonly PrefsColor[] _palette =
        {
            new("Arbor Fill Color 1", new Color(0.93f, 0.32f, 0.2f)),
            new("Arbor Fill Color 2", new Color(0.97f, 0.96f, 0.93f)),
            new("Arbor Fill Color 3", new Color(0.08f, 0.08f, 0.09f)),
            new("Arbor Fill Color 4", new Color(0.2f, 0.36f, 0.85f))
        };
        private readonly PrefsBool _cycle = new("Arbor Fill Color Cycle", false);
        private readonly PrefsInt _cycleBeats = new("Arbor Fill Color Cycle Beats", 4);

        private readonly WorldMidiActions _midi = new();

        public string SettingsTitle => "Arbor Cutout Fill";

        /// <summary>The mask (動) in a few words, for the show console.</summary>
        public string Summary => _on.Get() ? $"マスク {ModeNames[Mathf.Clamp(_mode.Get(), 0, ModeNames.Length - 1)]}" : "マスクなし";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Section("動（マスク）"),
                ui.Toggle(_on, "マスク", MidiPrefix + "Fill", "Mask On / Off"),
                ui.Choice(_mode, "種類", ModeNames),
                ui.Button("次の種類", NextMode, MidiPrefix + "Fill Mode", "Mask Next Mode"),
                ui.Slider(_outlineWidth, "輪郭の太さ（px）", 1f, 12f),
                ui.Slider(_share, "割合", 0f, 1f),
                ui.Button("選び直す", PickOthers, MidiPrefix + "Fill Pick", "Mask Pick Others"),
                ui.Section("対象（動と静で共通）"),
                ui.Row(_kinds.Select(kind => ui.Toggle(kind.On, kind.Label)).ToArray()),
                ui.Section("色"),
                ui.Choice(_colorMode, "色の付け方", ColorModeNames),
                ui.Choice(_colorIndex, "パレット", PaletteNames),
                ui.Button("次の色", NextColor, MidiPrefix + "Fill Color", "Next Color"),
                ui.Toggle(_cycle, "拍で色を送る", MidiPrefix + "Fill Color Cycle", "Color Cycle On / Off"),
                ui.Slider(_cycleBeats, "送る間隔（拍）", 1, 16),
                ui.Fold("パレット", _palette.Select((color, i) => ui.Color(color, $"{i + 1}")).ToArray()),
                ui.Fold("種類ごとの色", _kinds.Select(kind => ui.Color(kind.Color, kind.Label)).ToArray()));
        }

        private void PickOthers() => _pick++;

        private void NextColor() => _colorIndex.Set((Mathf.Abs(_colorIndex.Get()) + 1) % _palette.Length);

        private void NextMode() => _mode.Set((Mathf.Max(0, _mode.Get()) + 1) % ModeNames.Length);

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "Fill", () => _on.Get(), value => _on.Set(value));
            _midi.Add(MidiPrefix + "Fill Mode", NextMode);
            _midi.Add(MidiPrefix + "Fill Color", NextColor);
            _midi.Add(MidiPrefix + "Fill Pick", PickOthers);
            _midi.AddToggle(MidiPrefix + "Fill Color Cycle", () => _cycle.Get(), value => _cycle.Set(value));
        }
    }
}
