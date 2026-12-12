using System;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Motion;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance.Patterns
{
    public sealed class BigLetterPattern : TypePattern
    {
        // The logo alone at the center reads small at the letters' size: twice the panel's size, at least 2.
        private const double LogoGrowth = 2;
        private const double MinLogoScale = 2;
        // The most of the frame's height the logo takes.
        private const double LogoMaxHeight = 0.8;

        private readonly PrefsString _text;
        private readonly PrefsFloat _size;
        private readonly PrefsFloat _beatsPerStep;
        private readonly LayoutSlot[] _slot = new LayoutSlot[1];

        public BigLetterPattern() : base("Big Letter",
            "One huge letter at the center whose shape is centered exactly, stepping through the text.")
        {
            _text = new PrefsString(Key("Text"), "{main:upper}");
            _size = new PrefsFloat(Key("Size"), 760);
            _beatsPerStep = new PrefsFloat(Key("Beats Per Step"), 1);
        }

        public override double LogoScale(double size) => Math.Max(MinLogoScale, size * LogoGrowth);

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_text, "Text"),
                ui.Slider(_size, "Size", 50f, 1400f),
                ui.Slider(_beatsPerStep, "Beats Per Step", 0.25f, 16f));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            _slot[0] = new LayoutSlot(context.Frame.Bounds.Center, 0);
            var step = BeatSteps.Step(context.Beats, Math.Max(0.25f, _beatsPerStep.Get()));
            var size = context.Px(_size.Get());
            FitLogo(context, size, context.Frame.Bounds.Height, LogoMaxHeight);
            var placement = new PlacementOptions(size, HorizontalAnchor.InkCenter, VerticalAnchor.InkCenter,
                RotationMode.Upright);
            context.Drawer.DrawSequence(_slot, Letters(context.Text(_text.Get())), (int)(step % int.MaxValue), placement,
                context.Color);
        }
    }
}
