using System;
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
    public sealed class DiagonalPattern : TypePattern
    {
        private readonly PrefsString _text;
        private readonly PrefsFloat _size;
        private readonly PrefsInt _lines;
        private readonly PrefsFloat _angle;
        private readonly PrefsFloat _speed;

        public DiagonalPattern() : base("Diagonal",
            "Parallel slanted bands of text crossing the whole frame, scrolling in alternate directions.")
        {
            _text = new PrefsString(Key("Text"), "{main:upper} ");
            _size = new PrefsFloat(Key("Size"), 48);
            _lines = new PrefsInt(Key("Lines"), 7);
            _angle = new PrefsFloat(Key("Angle"), -30);
            _speed = new PrefsFloat(Key("Speed"), 50);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_text, "Text"),
                ui.Slider(_size, "Size", 8f, 200f),
                ui.Slider(_lines, "Lines", 1, 24),
                ui.Slider(_angle, "Angle", -90f, 90f),
                ui.Slider(_speed, "Speed (px/beat)", 0f, 400f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            var bounds = context.Frame.Bounds;
            var center = bounds.Center;
            var direction = Point2.FromAngle(_angle.Get());
            var normal = direction.Rotate(90);
            var reach = Math.Sqrt(bounds.Width * bounds.Width + bounds.Height * bounds.Height) / 2;
            var size = context.Px(_size.Get());
            var scroll = BeatSteps.Scroll(context.Beats, context.Px(_speed.Get()));
            var lines = Math.Max(1, _lines.Get());
            FitLogo(context, size, 2 * reach / lines);
            var overhang = Overhang(context, size);
            for (var line = 0; line < lines; line++)
            {
                // Lines are evenly spaced across the frame's extent along the normal, then cut where they leave
                // the frame plus an overhang, so glyphs scroll in and out beyond the edges.
                var offset = -reach + 2 * reach * (2 * line + 1) / (2 * lines);
                var origin = center + normal * offset;
                if (!LinePath.TryAcross(bounds, origin, direction, overhang, out var path)
                    || path.Length - overhang * 2 < size) continue;

                var flow = new FlowOptions(size * 0.15, fill: FlowFill.Glyphs,
                    offset: line % 2 == 0 ? scroll : -scroll);
                context.Drawer.DrawFlow(path, context.Text(_text.Get()), flow, new PlacementOptions(size), context.Color);
            }
        }
    }
}
