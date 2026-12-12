using System.Collections.Generic;
using System.Linq;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using Krab.Shows.ShirtMeetsLausbub.World.Shapes;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The lights panel: 演奏 picks the presets (cues) and holds the few switches played live; 編集 has every setting
    // and saves the lights as they are into a preset. The first presets and the next one each have a pad.
    public sealed partial class ShowConsole
    {
        private const string LightsMidiPrefix = "Lights.";
        private const int LightPresetPads = 8;

        private static readonly (string Group, string[] Keys)[] LightsPlay =
        {
            (string.Empty, new[]
            {
                "World Spotlights Show Rig|灯体", "World Light Circles On|円", "World Spotlights Dim|暗転"
            })
        };

        // Beats a preset takes to come in; 0 at once.
        private readonly PrefsFloat _lightFade = new("Show Light Fade Beats", 1f);
        private readonly List<(VisualElement List, bool Editing)> _lightPresetLists = new();
        private readonly string[] _lightPresetMidiIds = new string[LightPresetPads];
        private LightPresets _lightPresets;

        private LightPresets Presets
        {
            get
            {
                if (_lightPresets != null) return _lightPresets;

                // Everything the 照明の編集 panel shows is the preset's own (MIDI ids there find no setting and are
                // left out), with the effects' keys; but what the 照明 panel plays (on/off, rig, dim) stays global,
                // so a preset never overrides what was played from it or from MIDI.
                var global = new HashSet<string>(KeysOf(LightsPlay));
                _lightPresets = new LightPresets(WorldSpotlights.PresetKeys.Concat(WorldMovingBeams.PresetKeys)
                    .Concat(LightsEditLive.SelectMany(KeysOf)).Distinct().Where(key => !global.Contains(key)));
                _lightPresets.Changed += RefillLightPresets;
                return _lightPresets;
            }
        }

        private static IEnumerable<string> KeysOf((string Group, string[] Keys)[] live) =>
            live.SelectMany(group => group.Keys).Select(key => key.Split('|')[0]);

        private float LightFade => Mathf.Max(0f, _lightFade.Get());

        private void UpdateLights()
        {
            _lightPresets?.Tick(Time.deltaTime, _bpmManager?.CurrentBpm ?? 120f);
        }

        private void RegisterLightMidi()
        {
            if (!_midi) return;

            for (var i = 0; i < LightPresetPads; i++)
            {
                var index = i;
                _midi.RegisterTrigger(LightsMidiPrefix + "Preset " + (i + 1), "照明 " + (i + 1),
                    ConsolePalette.Accent, () => Presets.Apply(index, LightFade), isOn: () => Presets.Current == index);
                // As registered: Learn adds the console's prefix itself.
                _lightPresetMidiIds[i] = LightsMidiPrefix + "Preset " + (i + 1);
            }

            _midi.RegisterTrigger(LightsMidiPrefix + "Next", "照明 次", ConsolePalette.Accent,
                () => Presets.Next(LightFade));
            // The ones past the pads' count too, from the start (not only once their chips are drawn).
            foreach (var presetName in Presets.Names.Skip(LightPresetPads)) NamedPresetTrigger(presetName);
        }

        // The master switch: off hides the spotlights and beams, on shows them as the preset has them (its own
        // spotlight and beam switches stay the preset's).
        private static bool LightsOn
        {
            get => WorldLightsSwitch.IsOn;
            set => WorldLightsSwitch.IsOn = value;
        }

        // A preset past the numbered ones, by name (a learned pad keeps it when the order changes), lit while it is
        // the current one as the numbered ones are: the MIDI id, registered once.
        private string NamedPresetTrigger(string presetName)
        {
            var id = LightsMidiPrefix + "Preset " + presetName;
            if (_midi && _ownTriggers.Add(id))
                _midi.RegisterTrigger(id, "照明 " + presetName, ConsolePalette.Accent, () => ApplyNamed(presetName),
                    isOn: () => Presets.Current >= 0 && Presets.Names[Presets.Current] == presetName);
            return id;
        }

        // The preset of that name, wherever it is in the order now.
        private void ApplyNamed(string presetName)
        {
            var names = Presets.Names;
            for (var i = 0; i < names.Count; i++)
            {
                if (names[i] != presetName) continue;

                Presets.Apply(i, LightFade);
                return;
            }
        }

        private VisualElement CreateLightsPlay()
        {
            var head = ConsoleUi.Wrap(ConsoleBind.Trigger(
                ConsoleUi.Button("次", () => Presets.Next(LightFade), "kc-button--small"), LightsMidiPrefix + "Next"));
            // A chip registered as the console's own trigger, so Learn can take it (as 一時停止 is).
            var lights = new ToggleChip("照明（スポットライトとビーム）", ConsolePalette.Accent, value: LightsOn);
            lights.ValueChanged += (_, value) => LightsOn = value;
            Learnable(lights, LightsMidiPrefix + "On", "照明 オン/オフ", () => LightsOn = !LightsOn, () => LightsOn);
            lights.schedule.Execute(() => lights.SetValueWithoutNotify(LightsOn)).Every(200);
            return ConsoleUi.Stack(ConsoleUi.Fold("プリセット", "Show Light Presets", head, PresetList(false)), lights,
                _settings.CreateLive(LightsPlay), _ui.Slider(_lightFade, "フェード（拍、0 ですぐ）", 0f, 16f));
        }

        private VisualElement CreateLightsEdit()
        {
            var name = new TextField { value = string.Empty, tooltip = "新しいプリセットの名前（名前を変えるときも）" };
            var current = ConsoleUi.Label(string.Empty, "kc-dim");
            var save = ConsoleUi.Wrap(
                ConsoleUi.Button("新しく保存", () => Presets.SaveNew(name.value), "kc-button--small"),
                ConsoleUi.Button("上書き", () => Presets.Overwrite(Presets.Current), "kc-button--small"),
                ConsoleUi.Button("名前を変える", () => Presets.Rename(Presets.Current, name.value), "kc-button--small"),
                ConsoleUi.Button("←", () => Presets.Move(Presets.Current, -1), "kc-button--small"),
                ConsoleUi.Button("→", () => Presets.Move(Presets.Current, 1), "kc-button--small"),
                ConsoleUi.Button("消す", () => Presets.Delete(Presets.Current), "kc-button--small"));
            string shown = null;
            current.schedule.Execute(() =>
            {
                var index = Presets.Current;
                var selected = index >= 0 ? Presets.Names[index] : "なし";
                if (ReferenceEquals(selected, shown)) return;
                shown = selected;
                current.text = $"選んでいるもの：{selected}";
            }).Every(150);

            var presets = ConsoleUi.Fold("プリセット", "Show Light Presets Edit", ConsoleUi.Field("名前", name), save,
                current, PresetList(true));
            var stack = ConsoleUi.Stack(presets);
            foreach (var live in LightsEditLive) stack.Add(_settings.CreateLive(live));
            return stack;
        }

        // What 照明の編集 shows below its presets, all of it kept in each preset.
        private static (string Group, string[] Keys)[][] LightsEditLive => new[]
        {
            WorldSpotlights.Live, WorldMovingBeams.Live, WorldLightCircles.Live, WorldGodRays.Live,
            WorldAtmosphere.TimeLive
        };

        // The presets as chips, the current one lit; pressing one moves the lights to it (at once while editing, so
        // what is saved over it starts from it).
        private VisualElement PresetList(bool editing)
        {
            var list = ConsoleUi.Wrap();
            _lightPresetLists.RemoveAll(entry => entry.List.panel == null && entry.List.parent == null);
            _lightPresetLists.Add((list, editing));
            Fill(list, editing);
            list.schedule.Execute(() =>
            {
                var i = 0;
                foreach (var chip in list.Children().OfType<ToggleChip>())
                {
                    var on = Presets.Current == i++;
                    if (chip.Value != on) chip.SetValueWithoutNotify(on);
                }
            }).Every(150);
            return list;
        }

        private void RefillLightPresets()
        {
            _lightPresetLists.RemoveAll(entry => entry.List.panel == null && entry.List.parent == null);
            foreach (var (list, editing) in _lightPresetLists) Fill(list, editing);
        }

        private void Fill(VisualElement list, bool editing)
        {
            list.Clear();
            var names = Presets.Names;
            if (names.Count == 0)
            {
                list.Add(ConsoleUi.Label("プリセットがありません（編集タブで保存）", "kc-dim"));
                return;
            }

            for (var i = 0; i < names.Count; i++)
            {
                var index = i;
                var label = i < LightPresetPads ? $"{i + 1} {names[i]}" : names[i];
                var chip = new ToggleChip(label, ConsolePalette.Accent, value: Presets.Current == i);
                chip.style.flexGrow = 0f;
                chip.ValueChanged += (self, _) =>
                {
                    Presets.Apply(index, editing ? 0f : LightFade);
                    self.SetValueWithoutNotify(true);
                };
                if (i < LightPresetPads && _lightPresetMidiIds[i] != null) ConsoleBind.Trigger(chip, _lightPresetMidiIds[i]);
                // Past the first ones, by name, so a learned pad keeps its preset when the order changes.
                else if (i >= LightPresetPads) ConsoleBind.Trigger(chip, NamedPresetTrigger(names[i]));
                list.Add(chip);
            }
        }
    }
}
