using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Krab.ShapeSynth.Core.Definitions;
using Krab.ShapeSynth.Core.Presets;
using Krab.Common.Views;
using Krab.ShapeSynth.PresetEditor.Drawing;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    /// <summary>
    /// Read-only parameters of the preset chosen in the Gallery: what each Node is, how it is laid out and which
    /// Parameters differ from a new Node's defaults (Base, Rand and Steps, the bound Value and Depth, Flip).
    /// Editing stays in the Visual window.
    /// </summary>
    public sealed partial class ShapeSynthPresetEditor
    {
        private const float GalleryDetailsWidth = 440;

        private string _galleryDetailsId;
        private ISettingsWindow _galleryDetailsWindow;

        private void ShowGalleryDetails(string presetId, VisualElement anchor)
        {
            _galleryDetailsId = presetId;
            _galleryDetailsWindow.Open(anchor);
        }

        private VisualElement BuildGalleryDetailsWindow() =>
            _ui.Dynamic(() => (_galleryDetailsId, _savedRevision), BuildGalleryDetails);

        private const float DetailsGraphWidth = 160;
        private const float DetailsGraphHeight = 44;

        /// <summary>
        /// What moves and with what: each bound Parameter beside a small graph of its Value (cursor on the Gallery
        /// Beat). Fixed settings follow on one line per Node, so the bindings stay the main thing to read.
        /// </summary>
        private VisualElement BuildGalleryDetails()
        {
            var preset = _savedPresets.FirstOrDefault(p => p.Id == _galleryDetailsId);
            if (preset == null) return _ui.Label("Press a preset name to see its parameters.");

            var values = preset.AllValues().ToDictionary(value => value.Id);
            var names = values.ToDictionary(pair => pair.Key, pair => pair.Value.Name);
            var elements = new List<VisualElement> { PaneTitle(preset.Name) };
            foreach (var (node, depth) in Walk(preset.RootGroup, 0))
            {
                var indent = new string(' ', depth * 2);
                elements.Add(_ui.Label(indent + NodeHeader(node)).Tint(PresetEditorPalette.Title));

                var defaults = PresetNode.Create(node.Kind);
                var fixedParts = new List<string>();
                foreach (var (label, parameter, fresh) in NamedParameters(node).Zip(NamedParameters(defaults),
                             (a, b) => (a.Label, a.Parameter, b.Parameter)))
                {
                    var binding = parameter.GetBinding();
                    if (binding != null && values.TryGetValue(binding.ValueId, out var value))
                    {
                        elements.Add(Line(
                            Gap(depth * 12 + 8),
                            Stack(new PresetSignalGraph(() => value,
                                    () => _galleryBeat % PresetSignalSampler.GraphBeats, DetailsGraphHeight)
                                .CreateElement()).Width(DetailsGraphWidth),
                            Gap(8),
                            Stack(
                                _ui.Label(label).Tint(PresetEditorPalette.Bound),
                                _ui.Label($"← {value.Name}  × {N(binding.Depth)}"),
                                _ui.Label($"from {Describe(parameter, names, withBinding: false)}"))));
                    }
                    else if (parameter.Base != fresh.Base || parameter.Reference != fresh.Reference ||
                             parameter.Random != 0)
                    {
                        fixedParts.Add($"{label} {Describe(parameter, names, withBinding: false)}");
                    }
                }

                if (fixedParts.Count > 0) elements.Add(_ui.Label($"{indent}  Fixed: {string.Join(" · ", fixedParts)}"));
            }

            foreach (var value in preset.LocalValues)
            {
                var components = string.Join(" + ", value.Components.Select(Describe));
                elements.Add(_ui.Label($"Local Value {value.Name}: {components}"));
            }

            var details = Stack(elements.ToArray());
            details.style.minWidth = GalleryDetailsWidth;
            return details;
        }

        private static string NodeHeader(PresetNode node)
        {
            var header = $"{node.Kind} \"{node.Name}\"";
            if (node.Kind == PresetNodeKind.Group) return header;

            if (node.Anchor != PresetAnchor.Center) header += $"  Anchor {node.Anchor}";
            if (!node.Fill || node.Stroke) header += $"  Fill {node.Fill} Stroke {node.Stroke}";
            if (node.Layout.Kind == PresetLayoutKind.None) return header;

            header += $"  Layout {node.Layout.Kind} ×{node.Layout.Count}";
            if (node.Layout.Kind == PresetLayoutKind.Grid) header += $" ({node.Layout.Columns} cols)";
            if (node.Layout.Delay > 0) header += $" Delay {N(node.Layout.Delay)} {node.Layout.DelayOrder}";
            if (node.Layout.FaceOutward) header += " FaceOutward";
            return header;
        }

        private static IEnumerable<(PresetNode Node, int Depth)> Walk(PresetNode node, int depth)
        {
            yield return (node, depth);
            foreach (var child in node.Children)
            foreach (var entry in Walk(child, depth + 1))
                yield return entry;
        }

        private static IEnumerable<(string Label, PresetParameter Parameter)> NamedParameters(PresetNode node)
        {
            yield return ("Position X", node.PositionX);
            yield return ("Position Y", node.PositionY);
            yield return ("Direction", node.Direction);
            yield return ("Distance", node.Distance);
            yield return ("Rotation", node.Rotation);
            yield return ("Scale X", node.ScaleX);
            yield return ("Scale Y", node.ScaleY);
            yield return ("Width", node.Width);
            yield return ("Height", node.Height);
            yield return ("Opacity", node.Opacity);
            yield return ("Fill Hue", node.FillHue);
            yield return ("Fill Saturation", node.FillSaturation);
            yield return ("Fill Brightness", node.FillBrightness);
            yield return ("Stroke Width", node.StrokeWidth);
            yield return ("Layout Spacing X", node.Layout.SpacingX);
            yield return ("Layout Spacing Y", node.Layout.SpacingY);
            yield return ("Layout Radius", node.Layout.Radius);
        }

        private static string Describe(PresetParameter parameter, IReadOnlyDictionary<string, string> names,
            bool withBinding = true)
        {
            var text = N(parameter.Base) + Reference(parameter.Reference);
            if (parameter.Random != 0)
            {
                text += $"  Rand ±{N(parameter.Random)}";
                if (parameter.RandomSteps >= 2) text += $" Steps {parameter.RandomSteps}";
            }

            var binding = withBinding ? parameter.GetBinding() : null;
            if (binding != null)
            {
                var value = names.TryGetValue(binding.ValueId, out var name) ? name : "(missing)";
                text += $"  + {N(binding.Depth)} × {value}";
                if (parameter.Flip != PresetFlip.None) text += $"  Flip {parameter.Flip}";
            }

            return text;
        }

        private static string Describe(PresetComponent component) => component.Kind == ModulatorKind.Adsr
            ? $"ADSR {N(component.Attack)}/{N(component.Decay)}/{N(component.SustainLevel)}/" +
              $"{N(component.SustainTime)}/{N(component.Release)}"
            : $"LFO {component.Waveform} {N(component.CyclesPerBeat)}/beat";

        private static string Reference(ReferenceSource reference) => reference switch
        {
            ReferenceSource.CanvasWidth => " xW",
            ReferenceSource.CanvasHeight => " xH",
            ReferenceSource.MinDimension => " xMin",
            ReferenceSource.MaxDimension => " xMax",
            _ => string.Empty
        };

        private static string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
