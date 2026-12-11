using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    // The settings, the console panel's keys and the MIDI pads.
    public sealed partial class WorldMovingBeams : ISettingsTarget
    {
        private const string Key = "World Moving Beams ";
        private const string MidiPrefix = "World.Beams.";
        private const string TiltKey = Key + "Tilt FX ";
        private const string LeanKey = Key + "Lean FX ";
        private const string DimmerKey = Key + "Dimmer FX ";

        private static readonly string[] ColorNames = { "順に", "拍で回す" };

        private readonly PrefsBool _on = new(Key + "On", false);
        private readonly PrefsInt _count = new(Key + "Count", 4);
        // The paint's palette in use, one color after another from one past the spots'.
        private readonly PrefsInt _colorOrder = new(Key + "Color Order", 0);
        private readonly PrefsFloat _angle = new(Key + "Angle", 3f);
        // On the world (faint: they are there for their beams) and through the haze.
        private readonly PrefsFloat _strength = new(Key + "Strength", 1f);
        private readonly PrefsFloat _beam = new(Key + "Beam", 3f);

        // 0 straight up, 90 straight at the camera, below 0 back into the world.
        private readonly PrefsFloat _tilt = new(Key + "Tilt", 0f);
        // Degrees leaned right (+) or left (-) in the picture.
        private readonly PrefsFloat _lean = new(Key + "Lean", 0f);
        // Degrees the outermost beams lean outward (+) or inward (-, crossing), the rest between.
        private readonly PrefsFloat _fan = new(Key + "Fan", 20f);

        // The row near the bottom of the picture, far off.
        private readonly PrefsFloat _width = new(Key + "Width", 0.8f);
        private readonly PrefsFloat _height = new(Key + "Height", 0.12f);
        private readonly PrefsFloat _depth = new(Key + "Depth", 14f);
        private readonly PrefsFloat _lampSize = new(Key + "Lamp Size", 0.025f);
        private readonly PrefsFloat _reach = new(Key + "Reach", 60f);
        private readonly PrefsBool _showFixtures = new(Key + "Show Fixtures", true);

        private readonly WorldLightEffect _tiltEffect = new(TiltKey, "縦振り（Tilt）", 0, 4, 30f, 90f, 0f);
        private readonly WorldLightEffect _leanEffect = new(LeanKey, "横振り（Lean）", 0, 4, 30f, 90f, 0f);
        private readonly WorldLightEffect _dimmerEffect = new(DimmerKey, "明るさ（Dimmer）", 0, 2, 1f, 1f, 360f);

        private readonly WorldMidiActions _midi = new();

        /// <summary>The settings a lights preset (a cue) keeps: on, where the beams point and the effects.</summary>
        public static string[] PresetKeys => new[] { Key + "On", Key + "Tilt", Key + "Lean", Key + "Fan" }
            .Concat(WorldLightEffect.Keys(TiltKey)).Concat(WorldLightEffect.Keys(LeanKey))
            .Concat(WorldLightEffect.Keys(DimmerKey)).ToArray();

        /// <summary>The keys of the show console's panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("ムービングビーム", new[]
            {
                Key + "On|ビーム", Key + "Tilt|向き（0 上・90 カメラ）", Key + "Lean|傾き", Key + "Fan|扇",
                Key + "Color Order|色", Key + "Count|数", Key + "Angle|広がり", Key + "Beam|光の筋",
                Key + "Strength|世界への光"
            }),
            ("ビームの縦振り", Effect(TiltKey)),
            ("ビームの横振り", Effect(LeanKey)),
            ("ビームの明るさ", Effect(DimmerKey)),
            ("ビームの置き場所", new[]
            {
                Key + "Show Fixtures|灯体", Key + "Width|並びの幅", Key + "Height|高さ（画面の下から）",
                Key + "Depth|奥行き（m）", Key + "Lamp Size|灯の大きさ", Key + "Reach|届く距離（m）"
            }),
            ("ビームのパッド（押すたびに）", new[]
            {
                MidiPrefix + "Next Move|次の縦振り", MidiPrefix + "Next Swing|次の横振り",
                MidiPrefix + "Next Flash|次の明るさ"
            })
        };

        public string SettingsTitle => "World Moving Beams";

        /// <summary>What is on, in a few words, for the show console.</summary>
        public string Summary => IsOn
            ? $"{Mathf.Clamp(_count.Get(), 1, MaxBeams)}本 ・ 向き {_tilt.Get():0}° ・ 縦振り {_tiltEffect.FormName} ・ 横振り {_leanEffect.FormName}"
            : "オフ";

        private bool IsOn => _on.Get();

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => Summary),
                ui.Toggle(_on, "ムービングビーム", MidiPrefix + "On", "Beams On / Off"),
                ui.Slider(_tilt, "向き（度。0 真上・90 カメラ・マイナスで奥）", -80f, 90f),
                ui.Slider(_lean, "傾き（度。プラスで右）", -60f, 60f),
                ui.Slider(_fan, "扇（度。端のビームが外へ、マイナスで交差）", -45f, 45f),
                ui.Row(
                    ui.Button("次の縦振り", NextTilt, MidiPrefix + "Next Move", "Beams Next Tilt"),
                    ui.Button("次の横振り", NextLean, MidiPrefix + "Next Swing", "Beams Next Lean"),
                    ui.Button("次の明るさ", NextDimmer, MidiPrefix + "Next Flash", "Beams Next Dimmer")),
                ui.Choice(_colorOrder, "色（塗りのパレットから）", ColorNames),
                ui.Slider(_count, "数", 1, MaxBeams),
                ui.Slider(_angle, "広がり（度）", 0.5f, 20f),
                ui.Slider(_beam, "光の筋", 0f, 10f),
                ui.Slider(_strength, "世界への光", 0f, 10f),
                _tiltEffect.CreateSettings(ui),
                _leanEffect.CreateSettings(ui),
                _dimmerEffect.CreateSettings(ui),
                ui.Toggle(_showFixtures, "灯体を描く"),
                ui.Slider(_width, "並びの幅（画面の幅に対して）", 0f, 1f),
                ui.Slider(_height, "高さ（画面の下から、画面の高さに対して）", 0f, 0.5f),
                ui.Slider(_depth, "奥行き（カメラからの距離、m）", 2f, 60f),
                ui.Slider(_lampSize, "灯の大きさ（画面の高さに対して）", 0.005f, 0.1f),
                ui.Slider(_reach, "届く距離（m）", 5f, 200f));
        }

        private static string[] Effect(string key) => new[]
        {
            key + "Form|波形", key + "Period|1周", key + "Size|振れ幅", key + "Phase|ずらし", key + "Order|順番",
            key + "Wings|ウィング"
        };

        private void NextTilt() => _tiltEffect.NextForm();

        private void NextLean() => _leanEffect.NextForm();

        private void NextDimmer() => _dimmerEffect.NextForm();

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "On", () => _on.Get(), value => _on.Set(value));
            _midi.Add(MidiPrefix + "Next Move", NextTilt);
            _midi.Add(MidiPrefix + "Next Swing", NextLean);
            _midi.Add(MidiPrefix + "Next Flash", NextDimmer);
        }

        private void UnregisterMidi() => _midi.Clear();
    }
}
