using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cutout
{
    // Which subjects make the subject layer, the console settings and the MIDI pad.
    public sealed partial class ArborCutoutFill : IConsoleSettings
    {
        private const string MidiPrefix = "World.Arbor.";

        private readonly PrefsFloat _share = new("Arbor Fill Share", 0.6f);

        // In WorldCutoutKind order (from Animal); the keys are the old shutter's, so saved choices stay.
        private readonly (string Label, PrefsBool On)[] _kinds =
        {
            ("動物", new PrefsBool("Arbor Cutout Animals", true)),
            ("海", new PrefsBool("Arbor Cutout Sea Life", true)),
            ("車", new PrefsBool("Arbor Cutout Cars", true)),
            ("桶", new PrefsBool("Arbor Cutout Buckets", true)),
            ("ビル", new PrefsBool("Arbor Cutout Buildings", true)),
            ("木", new PrefsBool("Arbor Cutout Trees", false))
        };

        private readonly WorldMidiActions _midi = new();

        public string SettingsTitle => "Arbor Subjects";

        /// <summary>Which subjects, in a few words, for the show console.</summary>
        public string Summary
        {
            get
            {
                var kinds = string.Concat(_kinds.Where(kind => kind.On.Get()).Select(kind => kind.Label[0]));
                return kinds.Length == 0 ? "被写体なし" : $"被写体 {kinds} {Mathf.RoundToInt(_share.Get() * 100f)}%";
            }
        }

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Section("被写体の層（コマ落としと引き伸ばしで背景と分ける）"),
                ui.Row(_kinds.Select(kind => ui.Toggle(kind.On, kind.Label)).ToArray()),
                ui.Slider(_share, "割合", 0f, 1f),
                ui.Button("被写体 seed", PickOthers, MidiPrefix + "Fill Pick", "Subject Seed"));
        }

        private void PickOthers() => _pick++;

        private void RegisterMidi()
        {
            _midi.Add(MidiPrefix + "Fill Pick", PickOthers);
        }
    }
}
