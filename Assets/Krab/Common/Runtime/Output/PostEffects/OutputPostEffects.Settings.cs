using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Output.PostEffects
{
    public sealed partial class OutputPostEffects
    {
        private const string Key = "Output Post ";
        private const string MidiPrefix = "Output.Post.";
        private const int MaxBlurLevels = 6;
        private static readonly string[] VignetteModes = { "べき（1 − 強さ·r^p）", "cos⁴（レンズ）" };
        private static readonly string[] Channels = { "R", "G", "B" };

        private readonly PrefsBool _on = new(Key + "On", false);

        // 1. Lens.
        private readonly PrefsBool _lensOn = new(Key + "Lens On", true);
        private readonly PrefsFloat _aberration = new(Key + "Aberration", 0f);
        private readonly PrefsFloat _soft = new(Key + "Soft", 0f);
        private readonly PrefsInt _softLevels = new(Key + "Soft Levels", 3);

        // 2. Halation.
        private readonly PrefsBool _halationOn = new(Key + "Halation On", true);
        private readonly PrefsFloat _halationThreshold = new(Key + "Halation Threshold", 0.7f);
        private readonly PrefsFloat _halation = new(Key + "Halation", 0f);
        private readonly PrefsInt _halationLevels = new(Key + "Halation Levels", 4);
        private readonly PrefsColor _halationTint = new(Key + "Halation Tint", new Color(1f, 0.4f, 0.2f));

        // 3. Tone.
        private readonly PrefsBool _toneOn = new(Key + "Tone On", true);
        private readonly PrefsFloat _lift = new(Key + "Lift", 0f);
        private readonly PrefsFloat _gamma = new(Key + "Gamma", 1f);
        private readonly PrefsFloat _gain = new(Key + "Gain", 1f);
        private readonly PrefsFloat[] _black = Rgb("Black", 0f);
        private readonly PrefsFloat[] _white = Rgb("White", 1f);
        private readonly PrefsFloat _curve = new(Key + "Curve", 0f);

        // Color cast.
        private readonly PrefsBool _castOn = new(Key + "Cast On", true);
        private readonly PrefsFloat[] _shadowTint = Rgb("Shadow Tint", 0f);
        private readonly PrefsFloat[] _highTint = Rgb("Highlight Tint", 0f);
        private readonly PrefsFloat _tintPower = new(Key + "Tint Power", 2f);
        private readonly PrefsFloat[] _matrix = Enumerable.Range(0, 9)
            .Select(i => new PrefsFloat($"{Key}Matrix {i / 3}{i % 3}", i / 3 == i % 3 ? 1f : 0f)).ToArray();

        // Saturation.
        private readonly PrefsBool _saturationOn = new(Key + "Saturation On", true);
        private readonly PrefsFloat _saturation = new(Key + "Saturation", 1f);
        private readonly PrefsBool _keepRed = new(Key + "Keep Red", false);
        private readonly PrefsFloat _redHue = new(Key + "Red Hue", 0f);
        private readonly PrefsFloat _redWidth = new(Key + "Red Width", 20f);

        // 4. Grain.
        private readonly PrefsBool _grainOn = new(Key + "Grain On", true);
        private readonly PrefsFloat _grain = new(Key + "Grain", 0f);
        private readonly PrefsFloat _grainSize = new(Key + "Grain Size", 1.5f);

        // 5. Vignette.
        private readonly PrefsBool _vignetteOn = new(Key + "Vignette On", true);
        private readonly PrefsInt _vignetteMode = new(Key + "Vignette Mode", 0);
        private readonly PrefsFloat _vignette = new(Key + "Vignette", 0f);
        private readonly PrefsFloat _vignettePower = new(Key + "Vignette Power", 2f);
        private readonly PrefsFloat _vignetteAngle = new(Key + "Vignette Angle", 0.8f);

        // Last, the projector.
        private readonly PrefsBool _projectorOn = new(Key + "Projector On", true);
        private readonly PrefsFloat _brightness = new(Key + "Brightness", 0f);
        private readonly PrefsFloat _contrast = new(Key + "Contrast", 1f);
        private readonly PrefsFloat _projectorGamma = new(Key + "Projector Gamma", 1f);
        private readonly PrefsFloat _blackFloor = new(Key + "Black Floor", 0f);
        private readonly PrefsFloat _maxBrightness = new(Key + "Max Brightness", 1f);
        private readonly PrefsFloat _temperature = new(Key + "Temperature", 0f);
        private readonly PrefsFloat[] _projectorGain = Rgb("Projector Gain", 1f);
        private readonly PrefsFloat _projectorSaturation = new(Key + "Projector Saturation", 1f);

        public string SettingsTitle => "Output Post Effects";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Row(ui.Toggle(_on, "出力補正", MidiPrefix + "On", "Output Post On / Off"),
                    ui.Button("すべて戻す", ResetAll)),
                Group(ui, "プロジェクター補正（最後にかかる）", _projectorOn,
                    new PrefsParam[] { _brightness, _contrast, _projectorGamma, _blackFloor, _maxBrightness, _temperature,
                        _projectorSaturation }.Concat(_projectorGain).ToArray(),
                    ui.Slider(_brightness, "明るさ", -0.3f, 0.3f),
                    ui.Slider(_contrast, "コントラスト", 0.5f, 1.5f),
                    ui.Slider(_projectorGamma, "ガンマ", 0.5f, 2f),
                    ui.Slider(_blackFloor, "黒の浮き（＋で持ち上げ、−で沈める）", -0.2f, 0.2f),
                    ui.Slider(_maxBrightness, "最大の明るさ", 0.3f, 1f),
                    ui.Slider(_temperature, "色温度（−で青く、＋で赤く）", -1f, 1f),
                    RgbSliders(ui, _projectorGain, "ゲイン", 0.5f, 1.5f),
                    ui.Slider(_projectorSaturation, "彩度", 0f, 2f)),
                Group(ui, "1 レンズ（色収差・ソフト）", _lensOn, new PrefsParam[] { _aberration, _soft, _softLevels },
                    ui.Slider(_aberration, "色収差 ε", 0f, 0.03f),
                    ui.Slider(_soft, "ソフト（ぼかしと混ぜる）", 0f, 1f),
                    ui.Slider(_softLevels, "ソフトのぼかし（段）", 1, MaxBlurLevels)),
                Group(ui, "2 ハレーション", _halationOn,
                    new PrefsParam[] { _halationThreshold, _halation, _halationLevels, _halationTint },
                    ui.Slider(_halationThreshold, "しきい値 T", 0f, 1f),
                    ui.Slider(_halation, "強さ k", 0f, 3f),
                    ui.Slider(_halationLevels, "にじみの広さ（段）", 1, MaxBlurLevels),
                    ui.Color(_halationTint, "にじみの色")),
                Group(ui, "3 トーン（黒浮き・ローコントラスト）", _toneOn,
                    new PrefsParam[] { _lift, _gamma, _gain, _curve }.Concat(_black).Concat(_white).ToArray(),
                    ui.Slider(_lift, "リフト（黒を持ち上げる）", 0f, 0.3f),
                    ui.Slider(_gamma, "ガンマ γ", 0.5f, 2f),
                    ui.Slider(_gain, "ゲイン（白）", 0.5f, 1.5f),
                    RgbSliders(ui, _black, "黒の行き先 b", 0f, 0.3f),
                    RgbSliders(ui, _white, "白の行き先 w", 0.5f, 1f),
                    ui.Slider(_curve, "S字カーブ k", 0f, 1f)),
                Group(ui, "3 色かぶり（シャドウ／ハイライト・色の行列）", _castOn,
                    _shadowTint.Concat(_highTint).Concat(_matrix).Append(_tintPower).ToArray(),
                    RgbSliders(ui, _shadowTint, "シャドウの色 tₛ", -0.2f, 0.2f),
                    RgbSliders(ui, _highTint, "ハイライトの色 tₕ", -0.2f, 0.2f),
                    ui.Slider(_tintPower, "かかり方 p", 0.5f, 4f),
                    ui.Section("色の行列 M（行が出力の R・G・B）"),
                    RgbSliders(ui, _matrix.Take(3).ToArray(), "R ←", -1f, 2f),
                    RgbSliders(ui, _matrix.Skip(3).Take(3).ToArray(), "G ←", -1f, 2f),
                    RgbSliders(ui, _matrix.Skip(6).ToArray(), "B ←", -1f, 2f)),
                Group(ui, "3 彩度（赤を残す）", _saturationOn,
                    new PrefsParam[] { _saturation, _keepRed, _redHue, _redWidth },
                    ui.Slider(_saturation, "彩度 s₀", 0f, 2f),
                    ui.Toggle(_keepRed, "赤を残す"),
                    ui.Slider(_redHue, "赤の色相（度）", -60f, 60f),
                    ui.Slider(_redWidth, "残す幅 σ（度）", 2f, 90f)),
                Group(ui, "4 グレイン", _grainOn, new PrefsParam[] { _grain, _grainSize },
                    ui.Slider(_grain, "強さ a", 0f, 0.3f),
                    ui.Slider(_grainSize, "粒の大きさ（px）", 1f, 6f)),
                Group(ui, "5 周辺減光", _vignetteOn,
                    new PrefsParam[] { _vignetteMode, _vignette, _vignettePower, _vignetteAngle },
                    ui.Choice(_vignetteMode, "式", VignetteModes),
                    ui.Slider(_vignette, "強さ k（べき）", 0f, 1f),
                    ui.Slider(_vignettePower, "p（べき）", 0.5f, 6f),
                    ui.Slider(_vignetteAngle, "α（cos⁴）", 0f, 1.5f)));
        }

        private static PrefsFloat[] Rgb(string name, float value) =>
            Channels.Select(channel => new PrefsFloat($"{Key}{name} {channel}", value)).ToArray();

        private static VisualElement RgbSliders(ISettingsUi ui, PrefsFloat[] prefs, string label, float min, float max) =>
            ui.Column(ui.Label(label),
                ui.Column(prefs.Select((p, i) => ui.Slider(p, Channels[i], min, max)).ToArray()));

        // A fold with its switch and a button putting its values back.
        private static VisualElement Group(ISettingsUi ui, string title, PrefsBool on, PrefsParam[] values,
            params VisualElement[] children)
        {
            var head = ui.Row(ui.Toggle(on, "オン"), ui.Button("戻す", () =>
            {
                foreach (var value in values) value.ResetToDefault();
            }));
            return ui.Fold(title, new[] { head }.Concat(children).ToArray());
        }

        private void ResetAll()
        {
            // Only these keys: the MIDI bindings of the controls have the name inside theirs and are kept.
            var values = PrefsParam.allDic.Values.Where(p => p.key.StartsWith(Key, System.StringComparison.Ordinal));
            foreach (var param in values.ToList())
                if (param != _on) param.ResetToDefault();
        }
    }
}
