using System;
using System.Collections.Generic;
using System.Linq;
using Krab.ShapeSynth.Core.Definitions;
using Krab.ShapeSynth.Core.Geometry;
using Krab.ShapeSynth.Core.Voices;

namespace Krab.ShapeSynth.Core.Presets
{
    /// <summary>Authoring DTO to immutable Core snapshot. No IO, UI, clock or runtime state.</summary>
    public static partial class PresetCompiler
    {
        /// <param name="autoRelease">
        /// false keeps every ADSR at Sustain until the Voice is released, e.g. while a pad is held.
        /// </param>
        public static TriggerTarget Compile(PresetDocument document, bool autoRelease = true)
        {
            var group = CompileGroup(document, autoRelease);
            if (!Components(document).Any(component => component.Kind == ModulatorKind.Adsr))
            {
                throw new ArgumentException(
                    "Preview/Trigger requires at least one bound ADSR Lifetime. The draft can still be saved.");
            }

            return new TriggerTarget(group);
        }

        public static GroupDefinition CompileGroup(PresetDocument document, bool autoRelease = true)
        {
            ValidateDocument(document);

            var slots = Components(document).Select(component => Slot(component, autoRelease)).ToArray();
            var indices = new ValueIndices();
            var next = 0;
            foreach (var value in document.BoundValues())
            {
                indices.Add(value.Id, (next, value));
                next += value.Components.Count;
            }

            return (GroupDefinition)CompileNode(document.RootGroup, indices, new GroupRuntimeDefinition(slots));
        }

        /// <summary>
        /// Every component of the bound Values, in Value order; this is the Root scope slot order. Unbound Values
        /// of the shared library add no modulators, so they do not lengthen the Voice.
        /// </summary>
        public static IEnumerable<PresetComponent> Components(PresetDocument document)
        {
            return document.BoundValues().SelectMany(value => value.Components);
        }

        /// <summary>The Core settings of one component; throws while its values are invalid.</summary>
        public static IModulatorDefinition ModulatorDefinition(PresetComponent model)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));

            switch (model.Kind)
            {
                case ModulatorKind.Adsr:
                    return new AdsrDefinition(model.Attack, model.Decay, model.SustainLevel, model.SustainTime,
                        model.Release, model.AttackCurve, model.DecayCurve, model.ReleaseCurve);
                case ModulatorKind.Lfo:
                    return new LfoDefinition(model.CyclesPerBeat, model.PhaseOffset, model.Waveform);
                default:
                    throw new ArgumentException("Unknown Modulator kind.");
            }
        }

        private static ModulatorSlotDefinition Slot(PresetComponent model, bool autoRelease = true)
        {
            var definition = ModulatorDefinition(model);
            return definition is AdsrDefinition adsr
                ? new ModulatorSlotDefinition(adsr, autoRelease)
                : new ModulatorSlotDefinition(definition);
        }

        // A bound Value becomes one Binding per component, so the runtime sum equals Depth × Σ Weight × signal.
        // scale multiplies the whole result: Reference × (scale·Base + Σ scale·Depth × signal).
        // copy adds a Shape copy's Flip sign and Delay; Random adds a ±spread to Base per occurrence.
        private static ParameterDefinition Parameter(PresetParameter model, ValueIndices indices, double scale = 1,
            CopyModifier copy = null)
        {
            var sign = copy?.Sign(model) ?? 1;
            var bindings = model.Bindings.SelectMany(binding =>
            {
                var (first, value) = indices[binding.ValueId];
                return value.Components.Select((component, index) =>
                    new BindingDefinition(first + index, scale * sign * binding.Depth * component.Weight,
                        delayBeats: copy?.DelayBeats ?? 0, delayRandom: copy?.DelayRandom));
            });
            var parameter = new ParameterDefinition(
                new ReferenceDefinition(model.Reference, model.Multiplier, model.AbsoluteValue),
                scale * model.Base,
                bindings.ToArray());
            return model.Random == 0
                ? parameter
                : parameter.WithBaseRandom(RandomRange.Spread(scale * model.Random, steps: model.RandomSteps));
        }

        private static ShapeStyle Style(PresetNode node) => new ShapeStyle(node.Fill, node.Stroke);

        private static INodeDefinition CompileNode(PresetNode node, ValueIndices indices,
            GroupRuntimeDefinition runtime = null)
        {
            if (node.Kind == PresetNodeKind.Group)
            {
                var transform = new TransformDefinition(Parameter(node.PositionX, indices),
                    Parameter(node.PositionY, indices), Parameter(node.Rotation, indices),
                    Parameter(node.ScaleX, indices), Parameter(node.ScaleY, indices),
                    Parameter(node.Direction, indices), Parameter(node.Distance, indices));
                return new GroupDefinition(transform, runtime,
                    node.Children.Select(child => CompileNode(child, indices)).ToArray());
            }

            var layout = node.Layout;
            if (layout.Kind == PresetLayoutKind.None)
                return CompileShape(node, indices, new CopyModifier(layout, 0, 1));

            // Each copy has its own Flip sign and Delay. Position, Direction and Distance stay outside the slot (and
            // its Face Outward rotation), so they move the copy in the Shape's parent space, as for the whole
            // arrangement.
            var copies = new INodeDefinition[layout.Count];
            for (var i = 0; i < copies.Length; i++)
            {
                var copy = new CopyModifier(layout, i, copies.Length);
                ParameterDefinition P(PresetParameter model) => Parameter(model, indices, copy: copy);

                var position = new TransformDefinition(P(node.PositionX), P(node.PositionY),
                    directionDegrees: P(node.Direction), distance: P(node.Distance));
                var slot = Slot(layout, i, copies.Length, CompileShape(node, indices, copy, false), indices);
                copies[i] = new GroupDefinition(position, slot);
            }

            return new GroupDefinition(null, copies);
        }

        /// <summary>The Shape with Rotation/Scale and, unless a copy wrapper owns it, its Position and Move.</summary>
        private static INodeDefinition CompileShape(PresetNode node, ValueIndices indices, CopyModifier copy,
            bool withPosition = true)
        {
            ParameterDefinition P(PresetParameter model) => Parameter(model, indices, copy: copy);

            var transform = new TransformDefinition(withPosition ? P(node.PositionX) : null,
                withPosition ? P(node.PositionY) : null, P(node.Rotation), P(node.ScaleX), P(node.ScaleY),
                withPosition ? P(node.Direction) : null, withPosition ? P(node.Distance) : null);
            var fill = new ColorDefinition(P(node.FillHue), P(node.FillSaturation), P(node.FillBrightness),
                node.FillAlpha);
            var stroke = new ColorDefinition(P(node.StrokeHue), P(node.StrokeSaturation), P(node.StrokeBrightness),
                node.StrokeAlpha);
            return CompileGeometry(node, transform, fill, stroke, P);
        }

        private static ShapeDefinition CompileGeometry(PresetNode node, TransformDefinition transform,
            ColorDefinition fill, ColorDefinition stroke, Func<PresetParameter, ParameterDefinition> parameter)
        {
            var (anchorX, anchorY) = AnchorPoint(node.Anchor);
            return Geometry(node, transform, fill, stroke, parameter).WithAnchor(anchorX, anchorY);
        }

        /// <summary>The anchor as a point of the bounds, −0.5 to 0.5 per axis (Y up).</summary>
        public static (double X, double Y) AnchorPoint(PresetAnchor anchor)
        {
            switch (anchor)
            {
                case PresetAnchor.Center: return (0, 0);
                case PresetAnchor.Bottom: return (0, -0.5);
                case PresetAnchor.Top: return (0, 0.5);
                case PresetAnchor.Left: return (-0.5, 0);
                case PresetAnchor.Right: return (0.5, 0);
                case PresetAnchor.BottomLeft: return (-0.5, -0.5);
                case PresetAnchor.BottomRight: return (0.5, -0.5);
                case PresetAnchor.TopLeft: return (-0.5, 0.5);
                case PresetAnchor.TopRight: return (0.5, 0.5);
                default: throw new ArgumentException("Unknown Anchor.");
            }
        }

        private static ShapeDefinition Geometry(PresetNode node, TransformDefinition transform,
            ColorDefinition fill, ColorDefinition stroke, Func<PresetParameter, ParameterDefinition> parameter)
        {
            var opacity = parameter(node.Opacity);
            switch (node.Kind)
            {
                case PresetNodeKind.Circle:
                    return ShapeDefinition.Circle(parameter(node.Width), transform, opacity, style: Style(node),
                        fillColor: fill, strokeColor: stroke,
                        strokeWidth: parameter(node.StrokeWidth));
                case PresetNodeKind.Rectangle:
                    return ShapeDefinition.Rectangle(parameter(node.Width), parameter(node.Height),
                        transform, opacity, style: Style(node), fillColor: fill, strokeColor: stroke,
                        strokeWidth: parameter(node.StrokeWidth));
                case PresetNodeKind.Polygon:
                    return ShapeDefinition.Polygon(
                        node.Vertices.Select(point => new Point2(point.X, point.Y)).ToArray(), transform, opacity,
                        style: Style(node), fillColor: fill, strokeColor: stroke,
                        strokeWidth: parameter(node.StrokeWidth));
                default:
                    throw new ArgumentException("Unknown Node kind.");
            }
        }

        /// <summary>A scope-less wrapper Group that translates one copy to its Layout slot.</summary>
        private static INodeDefinition Slot(PresetLayout layout, int index, int count, INodeDefinition shape,
            ValueIndices indices)
        {
            var (x, y) = layout.Slot(index, count);
            // Facing outward: the copy's local +Y points away from the center.
            var rotation = layout.Kind == PresetLayoutKind.Circle && layout.FaceOutward
                ? ParameterDefinition.Constant(layout.Angle(index, count) - 90)
                : null;
            var slot = new TransformDefinition(Parameter(layout.GetAxisX(), indices, x),
                Parameter(layout.GetAxisY(), indices, y), rotation);
            return new GroupDefinition(slot, shape);
        }

        /// <summary>A copy's Flip sign per Parameter and its Delay (fixed by order, or a random 0–Delay).</summary>
        private sealed class CopyModifier
        {
            private readonly PresetLayout _layout;
            private readonly int _index;

            public CopyModifier(PresetLayout layout, int index, int count)
            {
                _layout = layout;
                _index = index;
                DelayBeats = PresetCopyPattern.DelayBeats(layout, index, count);
                if (layout.DelayOrder == PresetDelayOrder.Random && layout.Delay > 0)
                    DelayRandom = new RandomRange(0, layout.Delay);
            }

            public double DelayBeats { get; }
            public RandomRange DelayRandom { get; }

            public double Sign(PresetParameter parameter) =>
                PresetCopyPattern.FlipSign(parameter.Flip, _layout, _index);
        }

        private sealed class ValueIndices : Dictionary<string, (int First, PresetValue Value)>
        {
            public ValueIndices() : base(StringComparer.Ordinal)
            {
            }
        }
    }
}
