using System;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Distribution;
using Krab.TypeLayout.Core.Motion;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance.Patterns
{
    public sealed class OrbitPattern : TypePattern
    {
        // Between the rings, against the logo's side.
        private const double LogoRingGap = 1.3;

        private readonly PrefsString _outerText;
        private readonly PrefsString _innerText;
        private readonly PrefsFloat _size;
        private readonly PrefsFloat _radius;
        private readonly PrefsFloat _speed;

        public OrbitPattern() : base("Orbit",
            "Two rings around the center turning in opposite directions; the outer reads outward, the inner inward.")
        {
            _outerText = new PrefsString(Key("Outer Text"), "{sub} ");
            _innerText = new PrefsString(Key("Inner Text"), "{main} ");
            _size = new PrefsFloat(Key("Size"), 44);
            _radius = new PrefsFloat(Key("Radius"), 420);
            _speed = new PrefsFloat(Key("Speed"), 30);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_outerText, "Outer Text"),
                ui.Text(_innerText, "Inner Text"),
                ui.Slider(_size, "Size", 8f, 200f),
                ui.Slider(_radius, "Radius", 50f, 1000f),
                ui.Slider(_speed, "Speed (px/beat)", -400f, 400f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            var center = context.Frame.Bounds.Center;
            var size = context.Px(_size.Get());
            var radius = context.Px(_radius.Get());
            var scroll = BeatSteps.Scroll(context.Beats, context.Px(_speed.Get()));
            var placement = new PlacementOptions(size);
            // The inner ring sits size × 1.8 inside the outer, further for a large logo so the rings keep apart.
            var gap = Math.Max(size * 1.8, LogoSide(context, size) * LogoRingGap);

            // Both rings move forward along their own direction, so they turn opposite ways on screen.
            var ring = new FlowOptions(size * 0.15, FlowAlignment.Justify, FlowFill.WholeText, scroll);
            context.Drawer.DrawFlow(ArcPath.Circle(center, radius), context.Text(_outerText.Get()), ring, placement,
                context.Color);
            // Without room inside, only the outer ring.
            if (radius - gap < size) return;

            context.Drawer.DrawFlow(ArcPath.Circle(center, radius - gap, clockwise: false),
                context.Text(_innerText.Get()), ring, placement, context.Color);
        }
    }
}
