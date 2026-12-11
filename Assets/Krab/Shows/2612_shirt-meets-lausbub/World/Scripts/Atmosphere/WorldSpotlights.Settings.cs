using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    // The settings, the console panel's keys, the moves, flashes and colors, and the MIDI pads.
    public sealed partial class WorldSpotlights : ISettingsTarget
    {
        private const string Key = "World Spotlights ";
        private const string MidiPrefix = "World.Spotlights.";

        private static readonly string[] MoveNames = { "止める", "首振り", "交差", "円", "ランダム" };
        private static readonly string[] FlashNames =
            { "常時", "拍", "順に", "ランダム", "ストロボ", "奥から順", "手前から順" };
        private static readonly string[] AimNames = { "舞台", "物" };
        private static readonly string[] ColorNames = { "順に", "拍で回す" };
        private static readonly string[] ShapeNames = { "丸", "四角" };

        private readonly PrefsBool _on = new(Key + "On", false);
        private readonly PrefsInt _count = new(Key + "Count", 4);
        private readonly PrefsInt _move = new(Key + "Move", 1);
        private readonly PrefsInt _flash = new(Key + "Flash", 0);
        // The lights take the paint's palette in use, one color after another.
        private readonly PrefsInt _colorOrder = new(Key + "Color Order", 0);
        private readonly PrefsInt _aim = new(Key + "Aim", 0);
        // How far the stage is brought from the arrangement's middle toward the camera (0 none, 0.9 nearly to it).
        private readonly PrefsFloat _near = new(Key + "Near", 0f);
        private readonly PrefsInt _shape = new(Key + "Shape", 0);
        // Times round a move per four beats.
        private readonly PrefsFloat _speed = new(Key + "Speed", 1f);
        private readonly PrefsFloat _sweep = new(Key + "Sweep", 15f);
        private readonly PrefsFloat _width = new(Key + "Width", 20f);
        private readonly PrefsFloat _height = new(Key + "Height", 20f);
        private readonly PrefsFloat _angle = new(Key + "Angle", 20f);
        private readonly PrefsFloat _strength = new(Key + "Strength", 3f);
        private readonly PrefsFloat _beam = new(Key + "Beam", 1f);
        private readonly PrefsFloat _dim = new(Key + "Dim", 0.6f);
        // Where the stage is when there is no arrangement to light.
        private readonly PrefsFloat _distance = new(Key + "Distance", 40f);

        private readonly WorldMidiActions _midi = new();

        /// <summary>The keys of the show console's panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("照明", new[]
            {
                Key + "On|スポットライト", Key + "Aim|狙い", Key + "Near|手前に寄せる", Key + "Move|動き",
                Key + "Flash|点き方", Key + "Shape|形", Key + "Color Order|色"
            }),
            ("光", new[]
            {
                Key + "Count|数", Key + "Strength|強さ", Key + "Angle|広がり", Key + "Beam|光の筋", Key + "Dim|暗転"
            }),
            ("動き", new[] { Key + "Speed|速さ", Key + "Sweep|振れ幅", Key + "Width|並びの幅", Key + "Height|高さ" }),
            ("パッド（押すたびに）", new[] { MidiPrefix + "Next Move|次の動き", MidiPrefix + "Next Flash|次の点き方" })
        };

        public string SettingsTitle => "World Spotlights";

        /// <summary>What is on, in a few words, for the show console.</summary>
        public string Summary => IsOn
            ? $"{Mathf.Clamp(_count.Get(), 1, MaxLights)}灯 ・ {Name(MoveNames, _move)} ・ {Name(FlashNames, _flash)} ・ {Name(ShapeNames, _shape)}"
            : "オフ";

        private bool IsOn => _on.Get();

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => Summary),
                ui.Toggle(_on, "スポットライト", MidiPrefix + "On", "Spotlights On / Off"),
                ui.Choice(_aim, "狙い（舞台は横一列、物は配置の物を手前から）", AimNames),
                ui.Slider(_near, "手前に寄せる（舞台）", 0f, 0.9f),
                ui.Choice(_move, "動き", MoveNames),
                ui.Choice(_flash, "点き方", FlashNames),
                ui.Row(
                    ui.Button("次の動き", NextMove, MidiPrefix + "Next Move", "Spotlights Next Move"),
                    ui.Button("次の点き方", NextFlash, MidiPrefix + "Next Flash", "Spotlights Next Flash")),
                ui.Choice(_shape, "形", ShapeNames),
                ui.Choice(_colorOrder, "色（塗りのパレットから）", ColorNames),
                ui.Slider(_count, "数", 1, MaxLights),
                ui.Slider(_strength, "強さ", 0f, 20f),
                ui.Slider(_angle, "広がり（度）", 2f, 80f),
                ui.Slider(_beam, "光の筋", 0f, 5f),
                ui.Slider(_dim, "暗転（ほかの光を落とす）", 0f, 1f),
                ui.Slider(_speed, "速さ（周／4拍）", 0f, 4f),
                ui.Slider(_sweep, "振れ幅（m）", 0f, 60f),
                ui.Slider(_width, "並びの幅（m）", 0f, 80f),
                ui.Slider(_height, "高さ（m）", 2f, 80f),
                ui.Slider(_distance, "配置がないときの距離（m）", 5f, 150f));
        }

        private void NextMove() => _move.Set((_move.Get() + 1) % MoveNames.Length);

        private void NextFlash() => _flash.Set((_flash.Get() + 1) % FlashNames.Length);

        private static string Name(string[] names, PrefsInt value) => names[Mathf.Clamp(value.Get(), 0, names.Length - 1)];

        // Where a light aims, around the stage's middle, before the sweep's size: x across, y up, z away.
        private Vector3 Move(int i, int count, float across, float phase)
        {
            switch (Mathf.Clamp(_move.Get(), 0, MoveNames.Length - 1))
            {
                case 1:
                    return new Vector3(Mathf.Sin(phase - i * 0.5f), 0f, 0f);
                case 2:
                    return new Vector3(across * Mathf.Cos(phase), 0f, Mathf.Sin(phase) * 0.3f);
                case 3:
                    var angle = phase + i * Mathf.PI * 2f / count;
                    return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                case 4:
                    return _randomAims[i];
                default:
                    return new Vector3(across * 0.3f, 0f, 0f);
            }
        }

        // How lit a light is now: steady, a pulse on each beat, one after another (left to right, far to near or near to
        // far), at random, or strobing.
        private float Flash(int i, int count, double beat)
        {
            var into = (float)(beat - System.Math.Floor(beat));
            switch (Mathf.Clamp(_flash.Get(), 0, FlashNames.Length - 1))
            {
                case 1:
                    return 0.15f + 0.85f * Mathf.Exp(-into * 4f);
                case 2:
                    return _beatStep % count == i ? 1f : 0f;
                case 3:
                    return _randomOn[i] ? 1f : 0f;
                case 4:
                    return (beat * 4.0 - System.Math.Floor(beat * 4.0)) < 0.35 ? 1f : 0f;
                case 5:
                    return _beatStep % count == count - 1 - _depthRank[i] ? 1f : 0f;
                case 6:
                    return _beatStep % count == _depthRank[i] ? 1f : 0f;
                default:
                    return 1f;
            }
        }

        // The paint's palette in use, a color for each light in turn (moved on by the beat if chosen); white without it.
        private Color ColorOf(int i)
        {
            if (!_effects) return Color.white;

            var colors = _effects.PaletteColors(_effects.SelectedPalette);
            if (colors.Length == 0) return Color.white;

            var shift = _colorOrder.Get() == 1 ? (int)(_beatStep % colors.Length) : 0;
            return colors[(i + shift) % colors.Length];
        }

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "On", () => _on.Get(), value => _on.Set(value));
            _midi.Add(MidiPrefix + "Next Move", NextMove);
            _midi.Add(MidiPrefix + "Next Flash", NextFlash);
        }

        private void UnregisterMidi() => _midi.Clear();
    }
}
