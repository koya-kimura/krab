using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    // The settings, the console panel's keys, the colors and the MIDI pads.
    public sealed partial class WorldSpotlights : ISettingsTarget
    {
        private const string Key = "World Spotlights ";
        private const string MidiPrefix = "World.Spotlights.";
        private const string TiltKey = Key + "Tilt FX ";
        private const string PanKey = Key + "Pan FX ";
        private const string DimmerKey = Key + "Dimmer FX ";

        private static readonly string[] ColorNames = { "順に", "拍で回す" };
        // In WorldSpot.hlsl's order (_WorldSpotShape).
        private static readonly string[] ShapeNames =
            { "丸", "四角", "横長", "縦長", "ドット", "リング", "スリット", "木漏れ日" };

        private readonly PrefsBool _on = new(Key + "On", false);
        private readonly PrefsInt _count = new(Key + "Count", 4);
        // The lights take the paint's palette in use, one color after another.
        private readonly PrefsInt _colorOrder = new(Key + "Color Order", 0);
        private readonly PrefsInt _shape = new(Key + "Shape", 0);
        // A wide or tall shape's long side over its short one; slits across the light; dots across it.
        private readonly PrefsFloat _shapeAspect = new(Key + "Shape Aspect", 3f);
        private readonly PrefsInt _slits = new(Key + "Shape Slits", 4);
        private readonly PrefsInt _dots = new(Key + "Shape Dots", 7);
        // The shape turning about the beam (gobo rotation), turns a bar (4 beats), in time with the beat; below 0 the
        // other way.
        private readonly PrefsFloat _goboSpin = new(Key + "Gobo Spin", 0f);
        private readonly PrefsFloat _angle = new(Key + "Angle", 20f);
        private readonly PrefsFloat _strength = new(Key + "Strength", 3f);
        private readonly PrefsFloat _beam = new(Key + "Beam", 1f);
        private readonly PrefsFloat _dim = new(Key + "Dim", 0.6f);

        // Where the heads point: 0 straight down, 90 straight at the camera (the audience), below 0 ahead into the world.
        private readonly PrefsFloat _tilt = new(Key + "Tilt", -30f);
        private readonly PrefsFloat _pan = new(Key + "Pan", 0f);
        // Degrees the outermost heads turn outward (+) or inward (-), the rest between: a fan.
        private readonly PrefsFloat _fan = new(Key + "Fan", 0f);

        // The bar across the top of the picture.
        private readonly PrefsFloat _barWidth = new(Key + "Bar Width", 0.75f);
        private readonly PrefsFloat _lampSize = new(Key + "Lamp Size", 0.0672f);
        private readonly PrefsFloat _depth = new(Key + "Depth", 6f);
        // The picture's plane in front of the camera (meters): light nearer than it is cut, and where a head's light
        // crosses it, its circle shows.
        private readonly PrefsFloat _screen = new(Key + "Screen", 4f);
        private readonly PrefsFloat _reach = new(Key + "Reach", 60f);
        private readonly PrefsBool _showRig = new(Key + "Show Rig", true);

        private readonly WorldLightEffect _tiltEffect = new(TiltKey, "縦振り（Tilt）", 0, 4, 30f, 90f, 0f);
        private readonly WorldLightEffect _panEffect = new(PanKey, "横振り（Pan）", 0, 4, 30f, 90f, 0f);
        private readonly WorldLightEffect _dimmerEffect = new(DimmerKey, "明るさ（Dimmer）", 0, 2, 1f, 1f, 360f);

        private readonly WorldMidiActions _midi = new();

        /// <summary>
        /// The settings a lights preset (a cue) keeps: on, where the heads point, their shape and its turning, and the
        /// effects. Not where the bar hangs, the count, strength or darkening, which stay as set.
        /// </summary>
        public static string[] PresetKeys => new[]
            {
                Key + "On", Key + "Tilt", Key + "Pan", Key + "Fan", Key + "Shape", Key + "Shape Aspect",
                Key + "Shape Slits", Key + "Shape Dots", Key + "Gobo Spin"
            }
            .Concat(WorldLightEffect.Keys(TiltKey)).Concat(WorldLightEffect.Keys(PanKey))
            .Concat(WorldLightEffect.Keys(DimmerKey)).ToArray();

        /// <summary>The keys of the show console's panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("照明", new[]
            {
                Key + "On|スポットライト", Key + "Tilt|向き（0 下・90 カメラ）", Key + "Pan|横の向き", Key + "Fan|扇",
                Key + "Shape|形", Key + "Shape Aspect|縦横比（横長・縦長）", Key + "Shape Slits|スリットの数",
                Key + "Shape Dots|ドットの数（横に）", Key + "Gobo Spin|形の回転（回／小節）", Key + "Color Order|色"
            }),
            ("光", new[]
            {
                Key + "Count|数", Key + "Strength|強さ", Key + "Angle|広がり", Key + "Beam|光の筋", Key + "Dim|暗転"
            }),
            ("縦振り", Effect(TiltKey)),
            ("横振り", Effect(PanKey)),
            ("明るさ", Effect(DimmerKey)),
            ("吊り", new[]
            {
                Key + "Show Rig|バーと灯", Key + "Bar Width|バーの幅", Key + "Lamp Size|灯の大きさ",
                Key + "Depth|奥行き（m）", Key + "Screen|スクリーン面（m）", Key + "Reach|届く距離（m）"
            }),
            ("パッド（押すたびに）", new[]
            {
                MidiPrefix + "Next Move|次の縦振り", MidiPrefix + "Next Flash|次の明るさ"
            })
        };

        public string SettingsTitle => "World Spotlights";

        /// <summary>What is on, in a few words, for the show console.</summary>
        public string Summary => IsOn
            ? $"{Mathf.Clamp(_count.Get(), 1, MaxLights)}灯 ・ 向き {_tilt.Get():0}° ・ 縦振り {_tiltEffect.FormName} ・ 明るさ {_dimmerEffect.FormName}"
            : "オフ";

        private bool IsOn => _on.Get();

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => Summary),
                ui.Toggle(_on, "スポットライト", MidiPrefix + "On", "Spotlights On / Off"),
                ui.Slider(_tilt, "向き（度。0 真下・90 カメラ・マイナスで奥）", -80f, 90f),
                ui.Slider(_pan, "横の向き（度）", -60f, 60f),
                ui.Slider(_fan, "扇（度。端の灯が外へ）", -45f, 45f),
                ui.Row(
                    ui.Button("次の縦振り", NextTilt, MidiPrefix + "Next Move", "Spotlights Next Tilt"),
                    ui.Button("次の明るさ", NextDimmer, MidiPrefix + "Next Flash", "Spotlights Next Dimmer")),
                ui.Choice(_shape, "形", ShapeNames),
                ui.Slider(_shapeAspect, "縦横比（横長・縦長）", 1.5f, 8f),
                ui.Slider(_slits, "スリットの数", 2, 10),
                ui.Slider(_dots, "ドットの数（横に）", 3, 14),
                ui.Slider(_goboSpin, "形の回転（回／小節、マイナスで逆）", -2f, 2f),
                ui.Choice(_colorOrder, "色（塗りのパレットから）", ColorNames),
                ui.Slider(_count, "数", 1, MaxLights),
                ui.Slider(_strength, "強さ", 0f, 20f),
                ui.Slider(_angle, "広がり（度）", 2f, 80f),
                ui.Slider(_beam, "光の筋", 0f, 5f),
                ui.Slider(_dim, "暗転（ほかの光を落とす）", 0f, 1f),
                _tiltEffect.CreateSettings(ui),
                _panEffect.CreateSettings(ui),
                _dimmerEffect.CreateSettings(ui),
                ui.Toggle(_showRig, "バーと灯を描く"),
                ui.Slider(_barWidth, "バーの幅（画面の幅に対して）", 0.1f, 1f),
                ui.Slider(_lampSize, "灯の大きさ（画面の高さに対して）", 0.03f, 0.3f),
                ui.Slider(_depth, "奥行き（カメラからの距離、m）", 1f, 30f),
                ui.Slider(_screen, "スクリーン面（カメラからの距離、m）", 0.3f, 10f),
                ui.Slider(_reach, "届く距離（m）", 5f, 200f));
        }

        private static string[] Effect(string key) => new[]
        {
            key + "Form|波形", key + "Period|1周", key + "Size|振れ幅", key + "Phase|ずらし", key + "Order|順番",
            key + "Wings|ウィング"
        };

        private void NextTilt() => _tiltEffect.NextForm();

        private void NextDimmer() => _dimmerEffect.NextForm();

        // The paint's palette in use, a color for each light in turn (moved on by the beat if chosen); white without it.
        private Color ColorOf(int i, long beatStep)
        {
            if (!_effects) return Color.white;

            var colors = _effects.PaletteColors(_effects.SelectedPalette);
            if (colors.Length == 0) return Color.white;

            var shift = _colorOrder.Get() == 1 ? (int)(beatStep % colors.Length) : 0;
            return colors[(i + shift) % colors.Length];
        }

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "On", () => _on.Get(), value => _on.Set(value));
            _midi.Add(MidiPrefix + "Next Move", NextTilt);
            _midi.Add(MidiPrefix + "Next Flash", NextDimmer);
        }

        private void UnregisterMidi() => _midi.Clear();
    }
}
