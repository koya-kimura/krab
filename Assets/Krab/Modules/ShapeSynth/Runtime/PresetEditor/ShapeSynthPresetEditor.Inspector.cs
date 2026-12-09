using System;
using System.Collections.Generic;
using System.Linq;
using Krab.ShapeSynth.Core.Definitions;
using Krab.ShapeSynth.Core.Geometry;
using Krab.ShapeSynth.Core.Presets;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    public sealed partial class ShapeSynthPresetEditor
    {
        private static readonly string[] LayoutNames = Enum.GetNames(typeof(PresetLayoutKind));
        private static readonly string[] DelayOrderNames = Enum.GetNames(typeof(PresetDelayOrder));

        private VisualElement BuildInspectorPane()
        {
            return Stack(
                PaneTitle("Inspector"),
                _ui.Scroll(_ui.Dynamic(() => (_documentRevision, _selectedId), BuildInspector), 520));
        }

        private VisualElement BuildInspector()
        {
            var node = Selected;
            var copies = node.Kind == PresetNodeKind.Group ? null : node.Layout;
            var elements = new List<VisualElement>
            {
                _ui.Text("Name", () => node.Name, value =>
                {
                    node.Name = value;
                    _dirty = true;
                }),
                OpenFold(
                    "Transform",
                    ParameterHeader(copies),
                    ParameterRow("Position X", node.PositionX, PresetQuantity.Length, copies, InitialDepth.Pixels100),
                    ParameterRow("Position Y", node.PositionY, PresetQuantity.Length, copies, InitialDepth.Pixels100),
                    ParameterRow("Direction", node.Direction, PresetQuantity.Angle, copies, InitialDepth.Degrees90),
                    ParameterRow("Distance", node.Distance, PresetQuantity.Length, copies, InitialDepth.Pixels100),
                    ParameterRow("Rotation", node.Rotation, PresetQuantity.Angle, copies, InitialDepth.Degrees90),
                    ParameterRow("Scale X", node.ScaleX, PresetQuantity.Scale, copies),
                    ParameterRow("Scale Y", node.ScaleY, PresetQuantity.Scale, copies))
            };
            if (node.Kind == PresetNodeKind.Group) return Stack(elements.ToArray());

            elements.Add(OpenFold("Shape", ShapeParameters(node).ToArray()));
            elements.Add(OpenFold("Layout", LayoutFields(node.Layout).ToArray()));
            elements.Add(OpenFold("Style", StyleFields(node).ToArray()));
            return Stack(elements.ToArray());
        }

        private VisualElement OpenFold(string title, params VisualElement[] children) =>
            _ui.Fold(() => title, true, children);

        private IEnumerable<VisualElement> ShapeParameters(PresetNode node)
        {
            // The point that Position places and Rotation/Scale turn around; Bottom grows a Shape upwards.
            yield return Choice("Anchor", () => (int)node.Anchor, value =>
            {
                node.Anchor = (PresetAnchor)value;
                Changed();
            }, AnchorNames);
            yield return ParameterHeader(node.Layout);
            if (node.Kind == PresetNodeKind.Circle)
                yield return ParameterRow("Diameter", node.Width, PresetQuantity.Length, node.Layout);

            if (node.Kind == PresetNodeKind.Rectangle)
            {
                yield return ParameterRow("Width", node.Width, PresetQuantity.Length, node.Layout);
                yield return ParameterRow("Height", node.Height, PresetQuantity.Length, node.Layout);
            }

            yield return ParameterRow("Opacity", node.Opacity, PresetQuantity.Ratio, node.Layout, InitialDepth.One);
        }

        /// <summary>None draws the Shape once; other kinds draw Count copies. Only the fields in use are shown.</summary>
        private IEnumerable<VisualElement> LayoutFields(PresetLayout layout)
        {
            yield return Choice("Kind", () => (int)layout.Kind, value =>
            {
                layout.Kind = (PresetLayoutKind)value;
                Changed();
            }, LayoutNames);
            yield return _ui.Dynamic(() => layout.Kind, () =>
            {
                var kind = layout.Kind;
                var fields = new List<VisualElement>();
                if (kind != PresetLayoutKind.None)
                {
                    fields.Add(_ui.Number("Count", () => layout.Count, value =>
                    {
                        layout.Count = Mathf.Clamp(value, 1, PresetLayout.MaxCount);
                        Changed();
                    }));
                }

                if (kind == PresetLayoutKind.Grid)
                {
                    fields.Add(_ui.Number("Columns", () => layout.Columns, value =>
                    {
                        layout.Columns = Mathf.Clamp(value, 1, PresetLayout.MaxColumns);
                        Changed();
                    }));
                }

                fields.Add(NumberField("Delay (beats)", () => layout.Delay, value => layout.Delay = Math.Max(0, value)));
                // The order only matters once there is a delay to stagger.
                fields.Add(Show(() => layout.Delay > 0, () => Choice("Delay Order",
                    () => (int)layout.DelayOrder, value =>
                    {
                        layout.DelayOrder = (PresetDelayOrder)value;
                        Changed();
                    }, DelayOrderNames)));
                if (kind != PresetLayoutKind.None) fields.Add(ParameterHeader());
                if (kind == PresetLayoutKind.Row || kind == PresetLayoutKind.Grid)
                    fields.Add(ParameterRow("Spacing X", layout.SpacingX, PresetQuantity.Length));
                if (kind == PresetLayoutKind.Column || kind == PresetLayoutKind.Grid)
                    fields.Add(ParameterRow("Spacing Y", layout.SpacingY, PresetQuantity.Length));
                if (kind == PresetLayoutKind.Circle)
                {
                    fields.Add(ParameterRow("Radius", layout.Radius, PresetQuantity.Length));
                    fields.Add(NumberField("Start Angle", () => layout.StartAngle, value => layout.StartAngle = value));
                    fields.Add(Toggle("Face Outward", () => layout.FaceOutward, value => layout.FaceOutward = value));
                }

                return Stack(fields.ToArray());
            });
        }

        /// <summary>
        /// Fill items appear only while Fill is on, stroke items only while Stroke is on. Both colors use the same
        /// fields: a picker for the resting color, then Hue / Saturation / Brightness rows that can be bound.
        /// </summary>
        private IEnumerable<VisualElement> StyleFields(PresetNode node)
        {
            yield return Toggle("Fill", () => node.Fill, value => node.Fill = value);
            yield return Show(() => node.Fill, () => Stack(ColorFields(node, "Fill Color",
                node.FillHue, node.FillSaturation, node.FillBrightness,
                () => node.FillAlpha, alpha => node.FillAlpha = alpha).ToArray()));
            yield return Toggle("Stroke", () => node.Stroke, value => node.Stroke = value);
            yield return Show(() => node.Stroke, () => Stack(StrokeFields(node).ToArray()));
        }

        private IEnumerable<VisualElement> StrokeFields(PresetNode node)
        {
            return ColorFields(node, "Stroke Color", node.StrokeHue, node.StrokeSaturation, node.StrokeBrightness,
                () => node.StrokeAlpha, alpha => node.StrokeAlpha = alpha, node.StrokeWidth);
        }

        /// <param name="strokeWidth">The stroke's Width row, placed first in the same table; null for Fill.</param>
        private IEnumerable<VisualElement> ColorFields(PresetNode node, string label, PresetParameter hue,
            PresetParameter saturation, PresetParameter brightness, Func<double> readAlpha, Action<double> writeAlpha,
            PresetParameter strokeWidth = null)
        {
            yield return HsbColorField(label, hue, saturation, brightness, readAlpha, writeAlpha);
            yield return ParameterHeader(node.Layout);
            if (strokeWidth != null)
                yield return ParameterRow("Width", strokeWidth, PresetQuantity.Length, node.Layout);

            yield return ParameterRow("Hue", hue, PresetQuantity.Angle, node.Layout, InitialDepth.Degrees360);
            yield return ParameterRow("Saturation", saturation, PresetQuantity.Ratio, node.Layout);
            yield return ParameterRow("Brightness", brightness, PresetQuantity.Ratio, node.Layout);
        }

        private VisualElement Toggle(string label, Func<bool> read, Action<bool> write)
        {
            return _ui.Toggle(label, read, value =>
            {
                write(value);
                Changed();
            });
        }

        /// <summary>
        /// Shows the resting color of three HSB Parameters and writes a picked color back into their Bases. The
        /// Parameters stay the only source of the color. Picking a gray keeps the hue, and black keeps the saturation,
        /// so a later brighter pick does not jump back to red.
        /// </summary>
        private VisualElement HsbColorField(string label, PresetParameter hue, PresetParameter saturation,
            PresetParameter brightness, Func<double> readAlpha, Action<double> writeAlpha)
        {
            return _ui.Color(label, () =>
            {
                var color = ColorDefinition.FromHsb(RestingValue(hue), RestingValue(saturation),
                    RestingValue(brightness), readAlpha());
                return new Color((float)color.R, (float)color.G, (float)color.B, (float)color.A);
            }, value =>
            {
                var (h, s, b) = ColorDefinition.ToHsb(new RgbaColor(value.r, value.g, value.b, value.a));
                if (b > 0 && s > 0) SetRestingValue(hue, h);
                if (b > 0) SetRestingValue(saturation, s);
                SetRestingValue(brightness, b);
                writeAlpha(value.a);
                Changed();
            });
        }

        // Color Parameters are Absolute (deg / turn / ratio); the resting value is Base × the unit factor.
        private static double RestingValue(PresetParameter parameter) => parameter.Base * UnitFactor(parameter);

        private static void SetRestingValue(PresetParameter parameter, double value)
        {
            var factor = UnitFactor(parameter);
            if (factor != 0) parameter.Base = value / factor;
        }

        private static double UnitFactor(PresetParameter parameter) =>
            parameter.Reference == ReferenceSource.Absolute ? parameter.Multiplier * parameter.AbsoluteValue : 1;

        private VisualElement NumberField(string label, Func<double> read, Action<double> write)
        {
            return _ui.Number(label, () => (float)read(), value =>
            {
                write(value);
                Changed();
            });
        }
    }
}
