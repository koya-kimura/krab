using System;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Distribution;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance.Patterns
{
    public sealed class RadialPattern : TypePattern
    {
        private readonly PrefsString _text;
        private readonly PrefsFloat _size;
        private readonly PrefsInt _spokes;
        private readonly PrefsFloat _innerRadius;
        private readonly PrefsFloat _degreesPerBeat;

        public RadialPattern() : base("Radial", "Spokes of text reading outward from the center, slowly turning.")
        {
            _text = new PrefsString(Key("Text"), "{main:upper}");
            _size = new PrefsFloat(Key("Size"), 40);
            _spokes = new PrefsInt(Key("Spokes"), 12);
            _innerRadius = new PrefsFloat(Key("Inner Radius"), 120);
            _degreesPerBeat = new PrefsFloat(Key("Degrees Per Beat"), 3);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_text, "Text"),
                ui.Slider(_size, "Size", 8f, 200f),
                ui.Slider(_spokes, "Spokes", 1, 48),
                ui.Slider(_innerRadius, "Inner Radius", 0f, 500f),
                ui.Slider(_degreesPerBeat, "Degrees Per Beat", -45f, 45f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            var bounds = context.Frame.Bounds;
            var center = bounds.Center;
            var inner = context.Px(_innerRadius.Get());
            var outer = Math.Sqrt(bounds.Width * bounds.Width + bounds.Height * bounds.Height) / 2;
            if (outer <= inner) return;

            var size = context.Px(_size.Get());
            var spokes = Math.Max(1, _spokes.Get());
            var turn = Angles.Normalize(context.Beats * _degreesPerBeat.Get());
            var flow = new FlowOptions(size * 0.15, fill: FlowFill.Glyphs, keepOverflow: true);
            for (var spoke = 0; spoke < spokes; spoke++)
            {
                var direction = Point2.FromAngle(turn + 360.0 * spoke / spokes);
                var path = new LinePath(center + direction * inner, center + direction * outer);
                context.Drawer.DrawFlow(path, context.Text(_text.Get()), flow, new PlacementOptions(size), context.Color);
            }
        }
    }
}
