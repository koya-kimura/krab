using System;
using System.Linq;
using Krab.Common.Midi.Core;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // Settings page and MIDI actions. Pads are assigned from the MIDI button beside each control.
    public sealed partial class ArborForest
    {
        private const float PresetButtonWidth = 90f;
        private const int MaxIterations = 9;

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(StatusText),
                UI.Row(ArborPresets.All.Select((_, index) => PresetButton(index)).ToArray()),
                UI.Row(
                    UI.Button("Reseed Trees", ReseedTrees),
                    MidiButton("ReseedTrees", "Reseed Trees"),
                    UI.Button("Reseed Layout", ReseedLayout),
                    MidiButton("ReseedLayout", "Reseed Layout")),
                UI.Fold("Tree",
                    _iterations.CreateSlider("Iterations", 0, MaxIterations),
                    _seed.CreateSlider("Seed", 0, 999),
                    _variants.CreateSlider("Variants", 1, MaxVariants),
                    _angle.CreateSlider("Angle", 0f, 90f),
                    _spread.CreateSlider("Spread (x turn / pitch, not roll)", 0.5f, 3f),
                    _angleJitter.CreateSlider("Angle Jitter", 0f, 1f),
                    _twist.CreateSlider("Twist (roll each branch)", 0f, 1f),
                    _tropism.CreateSlider("Tropism (+ droop, - lift)", -0.3f, 0.3f),
                    _stepLength.CreateSlider("Step Length", 0.1f, 3f),
                    _lengthDecay.CreateSlider("Length Decay (per fork)", 0.4f, 1f),
                    _baseRadius.CreateSlider("Base Radius", 0.01f, 1f),
                    _widthDecay.CreateSlider("Width Decay (!)", 0.3f, 1f),
                    _tipScale.CreateSlider("Tip Scale", 0f, 1f),
                    _sides.CreateSlider("Sides", MinSides, MaxSides),
                    _color.CreateElement("Color")),
                UI.Fold("Forest",
                    _treeCount.CreateSlider("Tree Count", 0, MaxTrees),
                    _areaRadius.CreateSlider("Area Radius", 10f, 1200f),
                    _innerRadius.CreateSlider("Inner Radius (city inside; 0: full disc)", 0f, 1000f),
                    _pathBand.CreateSlider("Path Band (trees near the path; 0: anywhere)", 0f, 200f),
                    _cullDistance.CreateSlider("Cull Distance (0: frustum only)", 0f, 3000f),
                    _spacing.CreateSlider("Spacing", 1f, 60f),
                    _clearance.CreateSlider("Path Clearance", 0f, 40f),
                    _minScale.CreateSlider("Min Scale", 0.1f, 3f),
                    _maxScale.CreateSlider("Max Scale", 0.1f, 3f),
                    _heightScale.CreateSlider("Height Scale", 0.3f, 1.5f),
                    _layoutSeed.CreateSlider("Layout Seed", 0, 999)),
                UI.Fold("Leaves",
                    _leavesOn.CreateElement("Leaves"),
                    _leavesPerTip.CreateSlider("Leaves Per Tip", 0, MaxLeavesPerTip),
                    _leafSpread.CreateSlider("Spread", 0f, 4f),
                    _leafSize.CreateSlider("Size", 0.02f, 2f),
                    _leafShape.CreateSlider("Shape (0 disc, 1 square, 2 diamond)", 0, 2),
                    _leafOpacity.CreateSlider("Opacity (dithered)", 0f, 1f),
                    _leafTranslucency.CreateSlider("Translucency (backlit glow)", 0f, 5f),
                    _leafColor.CreateElement("Color")));
        }

        private string StatusText()
        {
            var preset = ArborPresets.All[Mathf.Clamp(_preset.Get(), 0, ArborPresets.All.Count - 1)];
            return $"{preset.Name}: {_visibleCount} / {TreeCount} trees drawn, in {_variantSegmentCounts.Length} variants, " +
                   $"branches {_triangleCount / 1_000_000f:F1}M + leaves {_leafTriangleCount / 1_000_000f:F1}M " +
                   "triangles";
        }

        private Element PresetButton(int index)
        {
            return UI.Button(ArborPresets.All[index].Name, () => SelectPreset(index)).SetWidth(PresetButtonWidth);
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

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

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
