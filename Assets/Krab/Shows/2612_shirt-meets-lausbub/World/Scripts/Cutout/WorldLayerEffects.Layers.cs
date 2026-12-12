using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cutout
{
    // The background layer and the subject layer each have their own look: a fill pattern laid on a screen grid
    // (square cells, dots, shapes, ASCII-like letters, X), its cells split finer where the picture changes (quadtree),
    // and the paint (palette colors), one ink, monochrome, posterize and outlines.
    public sealed partial class WorldLayerEffects
    {
        private static readonly int LayerPatternId = Shader.PropertyToID("_LayerPattern");
        private static readonly int LayerCellsId = Shader.PropertyToID("_LayerCells");
        private static readonly int LayerColorId = Shader.PropertyToID("_LayerColor");
        private static readonly int LayerLinesId = Shader.PropertyToID("_LayerLines");

        // The kinds of pattern, when the pattern is on (off, the layer is flat).
        private static readonly string[] PatternNames = { "四角", "図形", "三角", "X" };
        // The shader's pattern and shape for each kind: 図形 a random shape per cell, 三角 the triangle.
        private static readonly Vector2[] PatternShader = { new(1f, 0f), new(3f, 7f), new(3f, 2f), new(5f, 0f) };
        private static readonly string[] ShapeNames = { "丸", "四角", "三角", "ひし形", "十字", "星", "輪", "ランダム" };
        private static readonly string[] CrossNames = { "X", "／", "＼" };
        private static readonly string[] GroundNames = { "1", "2", "3", "4", "5" };

        private readonly LayerLook _background = new("Background", "背景", true);
        private readonly LayerLook _subjects = new("Subjects", "被写体", true);
        // Held frames keep it with the subjects (the layer mask has no third value), so no switch of its own.
        private readonly LayerLook _front = new("Front", "前面", false);

        private readonly Vector4[] _layerPattern = new Vector4[3];
        private readonly Vector4[] _layerCells = new Vector4[3];
        private readonly Vector4[] _layerColor = new Vector4[3];
        private readonly Vector4[] _layerLines = new Vector4[3];
        private readonly int[] _grounds = new int[3];

        private IEnumerable<LayerLook> Layers
        {
            get
            {
                yield return _background;
                yield return _subjects;
                yield return _front;
            }
        }

        // Index 0 the background layer, 1 the subject layer, 2 the arrangement in front, as the shader reads them.
        private void ApplyLayers(int paletteCount)
        {
            ResolveGrounds(paletteCount);
            var i = 0;
            foreach (var layer in Layers)
            {
                layer.Write(paletteCount, _grounds[i], out _layerPattern[i], out _layerCells[i], out _layerColor[i],
                    out _layerLines[i]);
                i++;
            }

            _material.SetVectorArray(LayerPatternId, _layerPattern);
            _material.SetVectorArray(LayerCellsId, _layerCells);
            _material.SetVectorArray(LayerColorId, _layerColor);
            _material.SetVectorArray(LayerLinesId, _layerLines);
        }

        // Each layer's ground, the painted ones never sharing a color: background, subjects, then front keep their
        // choice in that order, and one that would repeat an earlier one takes the next free color of the palette
        // (black counts as a color of its own). With fewer colors than painted layers, some must repeat.
        private void ResolveGrounds(int paletteCount)
        {
            var count = Mathf.Max(1, paletteCount);
            var i = 0;
            foreach (var layer in Layers)
            {
                var ground = layer.GroundIndex(count);
                if (layer.Paint.Get())
                {
                    for (var tries = 0; tries < count && Taken(ground, i); tries++)
                        ground = ground == BlackGround ? 0 : (ground + 1) % count;
                }

                _grounds[i++] = ground;
            }
        }

        // Whether a painted layer before index already has that ground.
        private bool Taken(int ground, int index)
        {
            var i = 0;
            foreach (var layer in Layers)
            {
                if (i >= index) return false;
                if (layer.Paint.Get() && _grounds[i] == ground) return true;
                i++;
            }

            return false;
        }

        // The keys of a layer ("Background", "Subjects", "Front") for the show console's tab. The front's frames are
        // held with the subjects', so its tab switches those.
        private static (string Group, string[] Keys)[] LayerLive(string name)
        {
            var prefix = Key + name + " ";
            var frames = name == "Front" ? Key + "Subjects Frames|コマ落とし（被写体と共通）" : prefix + "Frames|コマ落とし";
            var groups = new List<(string Group, string[] Keys)>
            {
                ("エフェクト", new[]
                {
                    prefix + "Pattern On|パターン", prefix + "Paint|塗り", prefix + "Black|地の色を黒", prefix + "Ink|単色", prefix + "Mono|モノクロ",
                    prefix + "Posterize|ポスタリゼーション", prefix + "Outline|輪郭", frames
                }),
                ("パターン", new[]
                {
                    prefix + "Pattern Kind|種類", prefix + "Cell|マスの大きさ", prefix + "Halftone|明るさで大きさ",
                    prefix + "Quadtree|四分木"
                }),
                ("ポスタリゼーション", new[] { prefix + "Posterize Levels|段階" }),
                ("輪郭", new[] { prefix + "Outline Width|太さ" }),
                // One rate for all the layers.
                ("コマ落とし", new[]
                {
                    Key + "Frames Speed|更新", MidiPrefix + "Frames Next|次の更新", MidiPrefix + "Frames Off|オフ"
                })
            };
            groups.Add(("パッド（押すたびに）", new[] { MidiPrefix + "Look " + name + " Ground|次の地の色" }));
            return groups.ToArray();
        }

        private sealed class LayerLook
        {
            private readonly string _label;
            private readonly string _midi;

            private readonly bool _holds;

            public LayerLook(string name, string label, bool holds)
            {
                _label = label;
                _holds = holds;
                Frames = new PrefsBool(Key + name + " Frames", false);
                _midi = MidiPrefix + "Look " + name + " ";
                var key = Key + name + " ";
                PatternOn = new PrefsBool(key + "Pattern On", false);
                PatternKind = new PrefsInt(key + "Pattern Kind", 0);
                Shape = new PrefsInt(key + "Shape", 0);
                Cross = new PrefsInt(key + "Cross", 0);
                Cell = new PrefsFloat(key + "Cell", 24f);
                Width = new PrefsFloat(key + "Width", 0.18f);
                Halftone = new PrefsBool(key + "Halftone", true);
                Quadtree = new PrefsBool(key + "Quadtree", false);
                QuadLevels = new PrefsInt(key + "Quadtree Levels", 2);
                QuadDetail = new PrefsFloat(key + "Quadtree Detail", 0.15f);
                Ground = new PrefsInt(key + "Ground", name == "Background" ? 4 : 3);
                Black = new PrefsBool(key + "Black", false);
                Paint = new PrefsBool(key + "Paint", false);
                Ink = new PrefsBool(key + "Ink", false);
                Mono = new PrefsBool(key + "Mono", false);
                Posterize = new PrefsBool(key + "Posterize", false);
                Levels = new PrefsInt(key + "Posterize Levels", 4);
                Outline = new PrefsBool(key + "Outline", false);
                OutlineWidth = new PrefsFloat(key + "Outline Width", 2f);
            }

            public PrefsBool PatternOn { get; }
            /// <summary>Its frames held (コマ落とし), at the shared rate.</summary>
            public PrefsBool Frames { get; }
            public PrefsInt PatternKind { get; }
            public PrefsInt Shape { get; }
            public PrefsInt Cross { get; }
            public PrefsFloat Cell { get; }
            public PrefsFloat Width { get; }
            public PrefsBool Halftone { get; }
            public PrefsBool Quadtree { get; }
            public PrefsInt QuadLevels { get; }
            public PrefsFloat QuadDetail { get; }
            public PrefsInt Ground { get; }
            /// <summary>The ground black whatever the palette (<see cref="BlackGround"/>).</summary>
            public PrefsBool Black { get; }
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
                    if (PatternOn.Get())
                        on.Insert(0, PatternNames[Kind] + (Quadtree.Get() ? "（四分木）" : ""));
                    return $"{_label}：" + (on.Count == 0 ? "そのまま" : string.Join("・", on));
                }
            }

            private int Kind => Mathf.Clamp(PatternKind.Get(), 0, PatternNames.Length - 1);

            private IEnumerable<(string Label, string Midi, PrefsBool On)> Toggles
            {
                get
                {
                    yield return ("パターン", "Pattern", PatternOn);
                    yield return ("塗り", "Paint", Paint);
                    yield return ("単色", "Ink", Ink);
                    yield return ("モノクロ", "Mono", Mono);
                    yield return ("ポスタリゼーション", "Posterize", Posterize);
                    yield return ("輪郭", "Outline", Outline);
                    if (_holds) yield return ("コマ落とし", "Frames", Frames);
                }
            }

            // ground: this layer's, as ResolveGrounds made it apart from the others'.
            public void Write(int paletteCount, int ground, out Vector4 pattern, out Vector4 cells, out Vector4 color,
                out Vector4 lines)
            {
                var count = Mathf.Max(1, paletteCount);
                var paletteGround = ground == BlackGround ? Mathf.Abs(Ground.Get()) % count : ground;
                var shader = PatternOn.Get() ? PatternShader[Kind] : Vector2.zero;
                pattern = new Vector4(shader.x, shader.y, Mathf.Max(2f, Cell.Get()),
                    Mathf.Clamp(Width.Get(), 0.02f, 1f));
                cells = new Vector4(Halftone.Get() ? 1f : 0f, Quadtree.Get() ? Mathf.Clamp(QuadLevels.Get(), 1, 4) : 0f,
                    Mathf.Max(0.001f, QuadDetail.Get()), ground);
                color = new Vector4(Paint.Get() ? 1f : 0f, Ink.Get() ? (paletteGround + 1) % count : -1f, Mono.Get() ? 1f : 0f,
                    Posterize.Get() ? Mathf.Clamp(Levels.Get(), 2, 16) : 0f);
                lines = new Vector4(Outline.Get() ? Mathf.Max(1f, OutlineWidth.Get()) : 0f,
                    0f, 0f, 0f);
            }

            public void NextPattern() => PatternKind.Set((Kind + 1) % PatternNames.Length);

            /// <summary>The ground's place in the palette, or <see cref="BlackGround"/> for black.</summary>
            public int GroundIndex(int paletteCount) =>
                Black.Get() ? BlackGround : Mathf.Abs(Ground.Get()) % Mathf.Max(1, paletteCount);

            public void NextGround() => Ground.Set((Mathf.Abs(Ground.Get()) + 1) % PaletteSize);

            public void Off()
            {
                Quadtree.Set(false);
                foreach (var (_, _, on) in Toggles) on.Set(false);
            }

            public void RegisterMidi(WorldMidiActions midi)
            {
                foreach (var (_, id, on) in Toggles)
                    midi.AddToggle(_midi + id, () => on.Get(), value => on.Set(value));
                midi.AddToggle(_midi + "Quadtree", () => Quadtree.Get(), value => Quadtree.Set(value));
                midi.Add(_midi + "Pattern Kind", NextPattern);
                midi.Add(_midi + "Ground", NextGround);
                midi.AddToggle(_midi + "Black", () => Black.Get(), value => Black.Set(value));
            }

            public VisualElement CreateSettings(ISettingsUi ui)
            {
                return ui.Column(
                    ui.Section($"{_label}の層"),
                    ui.Row(Toggles.Select(toggle => ui.Toggle(toggle.On, toggle.Label, _midi + toggle.Midi,
                        $"Look {_label} {toggle.Midi}")).ToArray()),
                    ui.Choice(PatternKind, "パターン：種類", PatternNames),
                    ui.Slider(Cell, "パターン：マスの大きさ（px）", 4f, 160f),
                    ui.Toggle(Halftone, "パターン：明るさで大きさ（暗いほど大きい）"),
                    ui.Toggle(Quadtree, "パターン：四分木（変化の大きいところを細かく）", _midi + "Quadtree",
                        $"Look {_label} Quadtree"),
                    ui.Slider(Levels, "ポスタリゼーション：段階", 2, 16),
                    ui.Slider(OutlineWidth, "輪郭：太さ（px）", 1f, 12f),
                    ui.Toggle(Black, "地の色を黒に（パレットによらず）", _midi + "Black", $"Look {_label} Black"),
                    ui.Choice(Ground, "地の色（パレットの何色目）", GroundNames));
            }
        }
    }
}
