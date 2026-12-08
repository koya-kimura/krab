using System;
using System.Collections.Generic;
using Krab.ShapeSynth.Core.Definitions;

namespace Krab.ShapeSynth.Core.Presets
{
    public enum PresetNodeKind
    {
        Group,
        Circle,
        Rectangle,
        Polygon
    }

    /// <summary>Where a Shape's local origin is: its center, an edge middle or a corner.</summary>
    public enum PresetAnchor
    {
        Center,
        Bottom,
        Top,
        Left,
        Right,
        BottomLeft,
        BottomRight,
        TopLeft,
        TopRight
    }

    [Serializable]
    public sealed class PresetNode
    {
        public string Id;
        public string Name;
        public PresetNodeKind Kind;
        public List<PresetNode> Children = new();
        public PresetParameter PositionX = new();
        public PresetParameter PositionY = new();

        // Distance moves the node along Direction (degrees, 0 = right, counterclockwise) on top of Position.
        public PresetParameter Direction = new();
        public PresetParameter Distance = new();
        public PresetParameter Rotation = new();
        public PresetParameter ScaleX = new() { Base = 1 };
        public PresetParameter ScaleY = new() { Base = 1 };
        public PresetParameter Width = new() { Base = 0.2, Reference = ReferenceSource.MinDimension };
        public PresetParameter Height = new() { Base = 0.2, Reference = ReferenceSource.MinDimension };
        public PresetParameter Opacity = new() { Base = 1 };

        // Fill and stroke colors are the same HSB form: Hue in degrees, Saturation and Brightness 0–1, and a
        // constant Alpha. The defaults are white.
        public bool Fill = true, Stroke;
        public PresetParameter FillHue = new();
        public PresetParameter FillSaturation = new();
        public PresetParameter FillBrightness = new() { Base = 1 };
        public double FillAlpha = 1;
        public PresetParameter StrokeWidth = new() { Base = 1 };
        public PresetParameter StrokeHue = new();
        public PresetParameter StrokeSaturation = new();
        public PresetParameter StrokeBrightness = new() { Base = 1 };
        public double StrokeAlpha = 1;
        public List<PresetPoint> Vertices = new();

        // Only used by Shapes; Groups keep the default None.
        public PresetLayout Layout = new();

        // The point of a Shape that Position places and Rotation/Scale turn around. Groups keep Center.
        public PresetAnchor Anchor;

        public static PresetNode Create(PresetNodeKind kind)
        {
            if (!Enum.IsDefined(typeof(PresetNodeKind), kind)) throw new ArgumentException("Unknown node kind.");

            var node = new PresetNode { Id = PresetDocument.NewId(), Name = kind.ToString(), Kind = kind };
            if (kind == PresetNodeKind.Polygon)
            {
                for (var i = 0; i < 3; i++)
                {
                    var angle = Math.PI / 2 + i * Math.PI * 2 / 3;
                    node.Vertices.Add(new PresetPoint { X = Math.Cos(angle) * 100, Y = Math.Sin(angle) * 100 });
                }
            }

            return node;
        }

        public IEnumerable<PresetParameter> Parameters()
        {
            yield return PositionX;
            yield return PositionY;
            yield return Direction;
            yield return Distance;
            yield return Rotation;
            yield return ScaleX;
            yield return ScaleY;
            yield return Width;
            yield return Height;
            yield return Opacity;
            yield return FillHue;
            yield return FillSaturation;
            yield return FillBrightness;
            yield return StrokeWidth;
            yield return StrokeHue;
            yield return StrokeSaturation;
            yield return StrokeBrightness;
            yield return Layout.SpacingX;
            yield return Layout.SpacingY;
            yield return Layout.Radius;
        }
    }
}
