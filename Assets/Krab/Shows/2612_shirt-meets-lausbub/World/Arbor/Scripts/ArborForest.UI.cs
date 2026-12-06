using System;
using System.Linq;
using Krab.Common.Midi.Core;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class ArborForest
    {
        private const int MaxIterations = 9;

        public string SettingsTitle => "Arbor Forest";

        public VisualElement CreateSettings(SettingsUi ui)
        {
            return ui.Column(
                ui.Label(StatusText),
                ui.Row(ArborPresets.All.Select((_, index) => PresetButton(ui, index)).ToArray()),
                ui.Row(
                    ui.Button("Reseed Trees", ReseedTrees, MidiPrefix + "ReseedTrees", "Reseed Trees"),
                    ui.Button("Reseed Layout", ReseedLayout, MidiPrefix + "ReseedLayout", "Reseed Layout")),
                ui.Fold("Tree",
                    ui.Slider(_iterations, "Iterations", 0, MaxIterations),
                    ui.Slider(_seed, "Seed", 0, 999),
                    ui.Slider(_variants, "Variants", 1, MaxVariants),
                    ui.Slider(_angle, "Angle", 0f, 90f),
                    ui.Slider(_spread, "Spread (x turn / pitch, not roll)", 0.5f, 3f),
                    ui.Slider(_angleJitter, "Angle Jitter", 0f, 1f),
                    ui.Slider(_twist, "Twist (roll each branch)", 0f, 1f),
                    ui.Slider(_tropism, "Tropism (+ droop, - lift)", -0.3f, 0.3f),
                    ui.Slider(_stepLength, "Step Length", 0.1f, 3f),
                    ui.Slider(_lengthDecay, "Length Decay (per fork)", 0.4f, 1f),
                    ui.Slider(_baseRadius, "Base Radius", 0.01f, 1f),
                    ui.Slider(_widthDecay, "Width Decay (!)", 0.3f, 1f),
                    ui.Slider(_tipScale, "Tip Scale", 0f, 1f),
                    ui.Slider(_sides, "Sides", MinSides, MaxSides),
                    ui.Color(_color, "Color")),
                ui.Fold("Forest",
                    ui.Slider(_treeCount, "Tree Count", 0, MaxTrees),
                    ui.Slider(_areaRadius, "Area Radius", 10f, 1200f),
                    ui.Slider(_innerRadius, "Inner Radius (city inside; 0: full disc)", 0f, 1000f),
                    ui.Slider(_pathBand, "Path Band (trees near the path; 0: anywhere)", 0f, 200f),
                    ui.Slider(_cullDistance, "Cull Distance (0: frustum only)", 0f, 3000f),
                    ui.Slider(_spacing, "Spacing", 1f, 60f),
                    ui.Slider(_clearance, "Path Clearance", 0f, 40f),
                    ui.Slider(_minScale, "Min Scale", 0.1f, 3f),
                    ui.Slider(_maxScale, "Max Scale", 0.1f, 3f),
                    ui.Slider(_heightScale, "Height Scale", 0.3f, 1.5f),
                    ui.Slider(_layoutSeed, "Layout Seed", 0, 999)),
                ui.Fold("Leaves",
                    ui.Toggle(_leavesOn, "Leaves"),
                    ui.Slider(_leavesPerTip, "Leaves Per Tip", 0, MaxLeavesPerTip),
                    ui.Slider(_leafSpread, "Spread", 0f, 4f),
                    ui.Slider(_leafSize, "Size", 0.02f, 2f),
                    ui.Slider(_leafShape, "Shape (0 disc, 1 square, 2 diamond)", 0, 2),
                    ui.Slider(_leafOpacity, "Opacity (dithered)", 0f, 1f),
                    ui.Slider(_leafTranslucency, "Translucency (backlit glow)", 0f, 5f),
                    ui.Color(_leafColor, "Color")));
        }

        private string StatusText()
        {
            var preset = ArborPresets.All[Mathf.Clamp(_preset.Get(), 0, ArborPresets.All.Count - 1)];
            return $"{preset.Name}: {_visibleCount} / {TreeCount} trees drawn, in {_variantSegmentCounts.Length} variants, " +
                   $"branches {_triangleCount / 1_000_000f:F1}M + leaves {_leafTriangleCount / 1_000_000f:F1}M " +
                   "triangles";
        }

        private VisualElement PresetButton(SettingsUi ui, int index)
        {
            return ui.Button(ArborPresets.All[index].Name, () => SelectPreset(index));
        }

        // A preset also loads its angle, since grammars only look right near it. Iterations stay one below the
        // preset's single-tree count to keep a forest light.
        private void SelectPreset(int index)
        {
            var preset = ArborPresets.All[index];
            _preset.Set(index);
            _iterations.Set(Mathf.Max(1, preset.Iterations - 1));
            _angle.Set(preset.AngleDegrees);
        }

        private void ReseedTrees() => _seed.Set(_seed.Get() + 1);

        private void ReseedLayout() => _layoutSeed.Set(_layoutSeed.Get() + 1);

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            RegisterPress("ReseedTrees", ReseedTrees);
            RegisterPress("ReseedLayout", ReseedLayout);
        }

        private void RegisterPress(string name, Action onPress)
        {
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) onPress();
            };
            _midiBindings.RegisterOneShot(MidiPrefix + name, pressed);
            _midiActionIds.Add(MidiPrefix + name);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }
    }
}
