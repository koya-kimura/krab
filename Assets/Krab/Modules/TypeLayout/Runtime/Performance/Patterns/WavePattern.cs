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
    public sealed class WavePattern : TypePattern
    {
        private const int Samples = 129;

        private readonly PrefsString _text;
        private readonly PrefsFloat _size;
        private readonly PrefsFloat _amplitude;
        private readonly PrefsFloat _wavelength;
        private readonly PrefsFloat _cyclesPerBeat;
        private readonly Point2[] _points = new Point2[Samples];

        public WavePattern() : base("Wave", "A line of text across the center riding a travelling sine wave.")
        {
            _text = new PrefsString(Key("Text"), "{sub} ");
            _size = new PrefsFloat(Key("Size"), 56);
            _amplitude = new PrefsFloat(Key("Amplitude"), 80);
            _wavelength = new PrefsFloat(Key("Wavelength"), 640);
            _cyclesPerBeat = new PrefsFloat(Key("Cycles Per Beat"), 0.25f);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_text, "Text"),
                ui.Slider(_size, "Size", 8f, 200f),
                ui.Slider(_amplitude, "Amplitude", 0f, 400f),
                ui.Slider(_wavelength, "Wavelength", 100f, 2000f),
                ui.Slider(_cyclesPerBeat, "Cycles Per Beat", -2f, 2f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            // The ends lie past the frame, so glyphs dropped as the wave changes length are off screen.
            var bounds = context.Frame.Bounds;
            var size = context.Px(_size.Get());
            var overhang = Overhang(context, size);
            var left = bounds.Left - overhang;
            var width = bounds.Width + overhang * 2;
            var amplitude = context.Px(_amplitude.Get());
            var wavelength = context.Px(Math.Max(1f, _wavelength.Get()));
            var phase = context.Beats * _cyclesPerBeat.Get();
            var centerY = bounds.Center.Y;
            for (var i = 0; i < Samples; i++)
            {
                var x = left + width * i / (Samples - 1);
                var y = centerY + amplitude * Math.Sin(2 * Math.PI * ((x - bounds.Left) / wavelength - phase));
                _points[i] = new Point2(x, y);
            }

            var flow = new FlowOptions(size * 0.15, fill: FlowFill.Glyphs);
            context.Drawer.DrawFlow(new PolylinePath(_points), context.Text(_text.Get()), flow,
                new PlacementOptions(size), context.Color);
        }
    }
}
