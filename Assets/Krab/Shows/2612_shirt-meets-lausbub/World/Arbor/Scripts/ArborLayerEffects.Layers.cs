using System.Collections.Generic;
using System.Linq;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // The background layer and the subject layer each have their own look: a fill pattern laid on a screen grid
    // (square cells, dots, shapes, ASCII-like letters, X), its cells split finer where the picture changes (quadtree),
    // and the paint (palette colors), one ink, monochrome, posterize and outlines.
    public sealed partial class ArborLayerEffects
    {
        private static readonly int LayerPatternId = Shader.PropertyToID("_LayerPattern");
        private static readonly int LayerCellsId = Shader.PropertyToID("_LayerCells");
        private static readonly int LayerColorId = Shader.PropertyToID("_LayerColor");
        private static readonly int LayerLinesId = Shader.PropertyToID("_LayerLines");

        private static readonly string[] PatternNames = { "ベタ", "四角", "丸", "図形", "文字", "X" };
        private static readonly string[] ShapeNames = { "丸", "四角", "三角", "ひし形", "十字", "星", "輪", "ランダム" };
        private static readonly string[] CrossNames = { "X", "／", "＼" };
        private static readonly string[] GroundNames = { "1", "2", "3", "4", "5" };

        private readonly LayerLook _background = new("Background", "背景");
        private readonly LayerLook _subjects = new("Subjects", "被写体");

        private readonly Vector4[] _layerPattern = new Vector4[2];
        private readonly Vector4[] _layerCells = new Vector4[2];
        private readonly Vector4[] _layerColor = new Vector4[2];
        private readonly Vector4[] _layerLines = new Vector4[2];

        private IEnumerable<LayerLook> Layers
        {
            get
            {
                yield return _background;
                yield return _subjects;
            }
        }

        // Index 0 the background layer, 1 the subject layer, as the shader reads them.
        private void ApplyLayers(int paletteCount)
        {
            var i = 0;
            foreach (var layer in Layers)
            {
                layer.Write(paletteCount, out _layerPattern[i], out _layerCells[i], out _layerColor[i], out _layerLines[i]);
                i++;
            }

            _material.SetVectorArray(LayerPatternId, _layerPattern);
            _material.SetVectorArray(LayerCellsId, _layerCells);
            _material.SetVectorArray(LayerColorId, _layerColor);
            _material.SetVectorArray(LayerLinesId, _layerLines);
        }

        // The keys of a layer ("Background", "Subjects") for the show console's tab.
        private static (string Group, string[] Keys)[] LayerLive(string name)
        {
            var prefix = Key + name + " ";
            var midi = MidiPrefix + "Look " + name + " ";
            return new[]
            {
                ("パターン", new[]
                {
                    prefix + "Pattern|パターン", prefix + "Shape|図形", prefix + "Cross|X の向き", prefix + "Ground|地の色"
                }),
                ("マス", new[]
                {
                    prefix + "Cell|マスの大きさ", prefix + "Width|線の太さ", prefix + "Halftone|明るさで大きさ",
                    prefix + "Quadtree|四分木", prefix + "Quadtree Levels|分ける段", prefix + "Quadtree Detail|しきい値"
                }),
                ("色・加工", new[]
                {
                    prefix + "Paint|塗り", prefix + "Ink|単色", prefix + "Mono|モノクロ", prefix + "Posterize|ポスタリゼーション",
                    prefix + "Outline|輪郭", prefix + "Posterize Levels|段階", prefix + "Outline Width|輪郭の太さ"
                }),
                ("パッド（押すたびに）", new[] { midi + "Pattern|次のパターン", midi + "Ground|次の地の色" })
            };
        }

        private sealed class LayerLook
        {
            private readonly string _label;
            private readonly string _midi;

            public LayerLook(string name, string label)
            {
                _label = label;
                _midi = MidiPrefix + "Look " + name + " ";
                var key = Key + name + " ";
                Pattern = new PrefsInt(key + "Pattern", 0);
                Shape = new PrefsInt(key + "Shape", 0);
                Cross = new PrefsInt(key + "Cross", 0);
                Cell = new PrefsFloat(key + "Cell", 24f);
                Width = new PrefsFloat(key + "Width", 0.18f);
                Halftone = new PrefsBool(key + "Halftone", true);
                Quadtree = new PrefsBool(key + "Quadtree", false);
                QuadLevels = new PrefsInt(key + "Quadtree Levels", 2);
                QuadDetail = new PrefsFloat(key + "Quadtree Detail", 0.15f);
                Ground = new PrefsInt(key + "Ground", name == "Background" ? 4 : 3);
                Paint = new PrefsBool(key + "Paint", false);
                Ink = new PrefsBool(key + "Ink", false);
                Mono = new PrefsBool(key + "Mono", false);
                Posterize = new PrefsBool(key + "Posterize", false);
                Levels = new PrefsInt(key + "Posterize Levels", 4);
                Outline = new PrefsBool(key + "Outline", false);
                OutlineWidth = new PrefsFloat(key + "Outline Width", 2f);
            }

            public PrefsInt Pattern { get; }
            public PrefsInt Shape { get; }
            public PrefsInt Cross { get; }
            public PrefsFloat Cell { get; }
            public PrefsFloat Width { get; }
            public PrefsBool Halftone { get; }
            public PrefsBool Quadtree { get; }
            public PrefsInt QuadLevels { get; }
            public PrefsFloat QuadDetail { get; }
            public PrefsInt Ground { get; }
            public PrefsBool Paint { get; }
            public PrefsBool Ink { get; }
            public PrefsBool Mono { get; }
            public PrefsBool Posterize { get; }
            public PrefsInt Levels { get; }
            public PrefsBool Outline { get; }
            public PrefsFloat OutlineWidth { get; }

            public string Summary
            {
                get
                {
                    var on = Toggles.Where(toggle => toggle.On.Get()).Select(toggle => toggle.Label).ToList();
                    var pattern = Mathf.Clamp(Pattern.Get(), 0, PatternNames.Length - 1);
                    if (pattern > 0) on.Insert(0, PatternNames[pattern] + (Quadtree.Get() ? "（四分木）" : ""));
                    return $"{_label}：" + (on.Count == 0 ? "そのまま" : string.Join("・", on));
                }
            }

            private IEnumerable<(string Label, string Midi, PrefsBool On)> Toggles
            {
                get
                {
                    yield return ("塗り", "Paint", Paint);
                    yield return ("単色", "Ink", Ink);
                    yield return ("モノクロ", "Mono", Mono);
                    yield return ("ポスタリゼーション", "Posterize", Posterize);
                    yield return ("輪郭", "Outline", Outline);
                }
            }

            public void Write(int paletteCount, out Vector4 pattern, out Vector4 cells, out Vector4 color, out Vector4 lines)
            {
                var count = Mathf.Max(1, paletteCount);
                var ground = Mathf.Abs(Ground.Get()) % count;
                pattern = new Vector4(Mathf.Clamp(Pattern.Get(), 0, PatternNames.Length - 1),
                    Mathf.Clamp(Shape.Get(), 0, ShapeNames.Length - 1), Mathf.Max(2f, Cell.Get()),
                    Mathf.Clamp(Width.Get(), 0.02f, 1f));
                cells = new Vector4(Halftone.Get() ? 1f : 0f, Quadtree.Get() ? Mathf.Clamp(QuadLevels.Get(), 1, 4) : 0f,
                    Mathf.Max(0.001f, QuadDetail.Get()), ground);
                color = new Vector4(Paint.Get() ? 1f : 0f, Ink.Get() ? (ground + 1) % count : -1f, Mono.Get() ? 1f : 0f,
                    Posterize.Get() ? Mathf.Clamp(Levels.Get(), 2, 16) : 0f);
                lines = new Vector4(Outline.Get() ? Mathf.Max(1f, OutlineWidth.Get()) : 0f,
                    Mathf.Clamp(Cross.Get(), 0, CrossNames.Length - 1), 0f, 0f);
            }

            public void NextPattern() => Pattern.Set((Mathf.Clamp(Pattern.Get(), 0, PatternNames.Length - 1) + 1) %
                                                     PatternNames.Length);

            public void NextGround() => Ground.Set((Mathf.Abs(Ground.Get()) + 1) % PaletteSize);

            public void Off()
            {
                Pattern.Set(0);
                Quadtree.Set(false);
                foreach (var (_, _, on) in Toggles) on.Set(false);
            }

            public void RegisterMidi(WorldMidiActions midi)
            {
                foreach (var (_, id, on) in Toggles)
                    midi.AddToggle(_midi + id, () => on.Get(), value => on.Set(value));
                midi.AddToggle(_midi + "Quadtree", () => Quadtree.Get(), value => Quadtree.Set(value));
                midi.Add(_midi + "Pattern", NextPattern);
                midi.Add(_midi + "Ground", NextGround);
            }

            public VisualElement CreateSettings(ConsoleSettingsUi ui)
            {
                return ui.Column(
                    ui.Section($"{_label}の層"),
                    ui.Choice(Pattern, "パターン", PatternNames),
                    ui.Choice(Shape, "図形", ShapeNames),
                    ui.Choice(Cross, "X の向き", CrossNames),
                    ui.Choice(Ground, "地の色（パレットの番号）", GroundNames),
                    ui.Slider(Cell, "マスの大きさ（px）", 4f, 160f),
                    ui.Slider(Width, "線の太さ（X・十字・輪、マスに対して）", 0.02f, 0.6f),
                    ui.Toggle(Halftone, "明るさで大きさ（暗いほど大きい）"),
                    ui.Toggle(Quadtree, "四分木（変化の大きいところを細かく）", _midi + "Quadtree", $"Look {_label} Quadtree"),
                    ui.Slider(QuadLevels, "四分木：分ける段", 1, 4),
                    ui.Slider(QuadDetail, "四分木：しきい値（小さいほど細かい）", 0.02f, 1f),
                    ui.Row(Toggles.Select(toggle => ui.Toggle(toggle.On, toggle.Label, _midi + toggle.Midi,
                        $"Look {_label} {toggle.Midi}")).ToArray()),
                    ui.Slider(Levels, "ポスタリゼーション：段階", 2, 16),
                    ui.Slider(OutlineWidth, "輪郭：太さ（px）", 1f, 12f),
                    ui.Section("パッド（押すたびに）"),
                    ui.Row(
                        ui.Button("次のパターン", NextPattern, _midi + "Pattern", $"Look {_label} Next Pattern"),
                        ui.Button("次の地の色", NextGround, _midi + "Ground", $"Look {_label} Next Ground")));
            }
        }
    }
}
