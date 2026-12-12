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
    public sealed class ColumnsPattern : TypePattern
    {
        // Relative speeds per column, repeating, so neighbouring columns drift apart.
        private static readonly double[] SpeedRatios = { 1, 1.6, 0.7, 1.3, 0.9, 1.9 };

        private readonly PrefsString _text;
        private readonly PrefsFloat _size;
        private readonly PrefsInt _columns;
        private readonly PrefsFloat _speed;

        public ColumnsPattern() : base("Columns", "Vertical runs of text falling at different speeds.")
        {
            _text = new PrefsString(Key("Text"), "{main}");
            _size = new PrefsFloat(Key("Size"), 80);
            _columns = new PrefsInt(Key("Columns"), 6);
            _speed = new PrefsFloat(Key("Speed"), 40);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_text, "Text"),
                ui.Slider(_size, "Size", 8f, 200f),
                ui.Slider(_columns, "Columns", 1, 24),
                ui.Slider(_speed, "Speed (px/beat)", 0f, 400f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            var area = context.SafeArea;
            var size = context.Px(_size.Get());
            var columns = _columns.Get();
            var placement = new PlacementOptions(size);
            var axis = new LinePath(area.PointAt(Anchor.Left), area.PointAt(Anchor.Right));
            var centers = SlotDistributor.Distribute(axis, columns, SlotSpacing.Cells);
            var bounds = context.Frame.Bounds;
            FitLogo(context, size, area.Width / Math.Max(1, columns));
            var overhang = Overhang(context, size);
            for (var column = 0; column < columns; column++)
            {
                // Columns stay inside the safe area sideways but run past the frame vertically.
                var x = centers[column].Position.X;
                var line = new LinePath(new Point2(x, bounds.Top - overhang), new Point2(x, bounds.Bottom + overhang));
                var speed = context.Px(_speed.Get()) * SpeedRatios[column % SpeedRatios.Length];
                var flow = new FlowOptions(size * 0.15, fill: FlowFill.Glyphs,
                    offset: BeatSteps.Scroll(context.Beats, speed));
                context.Drawer.DrawFlow(line, context.Text(_text.Get()), flow, placement, context.Color);
            }
        }
    }
}
