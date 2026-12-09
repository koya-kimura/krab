using System;
using System.Collections.Generic;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Distribution;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Motion;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance.Patterns
{
    public sealed class ZigzagPattern : TypePattern
    {
        private readonly PrefsString _text;
        private readonly PrefsFloat _size;
        private readonly PrefsInt _teeth;
        private readonly PrefsFloat _height;
        private readonly PrefsFloat _speed;

        private readonly List<Point2> _rounded = new();

        private Point2[] _points = Array.Empty<Point2>();

        public ZigzagPattern() : base("Zigzag",
            "Text running along a zigzag across the center, turning round each tooth.")
        {
            _text = new PrefsString(Key("Text"), "{sub} ");
            _size = new PrefsFloat(Key("Size"), 44);
            _teeth = new PrefsInt(Key("Teeth"), 4);
            _height = new PrefsFloat(Key("Height"), 360);
            _speed = new PrefsFloat(Key("Speed"), 60);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_text, "Text"),
                ui.Slider(_size, "Size", 8f, 200f),
                ui.Slider(_teeth, "Teeth", 1, 16),
                ui.Slider(_height, "Height", 0f, 1000f),
                ui.Slider(_speed, "Speed (px/beat)", -400f, 400f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            var bounds = context.Frame.Bounds;
            var size = context.Px(_size.Get());
            var corners = Math.Max(1, _teeth.Get()) * 2 + 1;
            if (_points.Length != corners) _points = new Point2[corners];

            // The ends lie past the frame, so glyphs are born and dropped off screen.
            var overhang = Overhang(size);
            var left = bounds.Left - overhang;
            var width = bounds.Width + overhang * 2;
            var half = context.Px(_height.Get()) / 2;
            for (var i = 0; i < corners; i++)
            {
                var x = left + width * i / (corners - 1);
                _points[i] = new Point2(x, bounds.Center.Y + (i % 2 == 0 ? half : -half));
            }

            RoundedCorners.Round(_points, CornerRadius(size), false, _rounded);
            var flow = new FlowOptions(size * 0.12, fill: FlowFill.Glyphs,
                offset: BeatSteps.Scroll(context.Beats, context.Px(_speed.Get())));
            context.Drawer.DrawFlow(new PolylinePath(_rounded), context.Text(_text.Get()), flow,
                new PlacementOptions(size), context.Color);
        }
    }
}
