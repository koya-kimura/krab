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
    public sealed class LetterGridPattern : TypePattern
    {
        // A cell at least this times the logo's side, so the logos keep apart however large.
        private const double LogoCell = 1.6;

        private readonly PrefsString _letters;
        private readonly PrefsFloat _size;
        private readonly PrefsInt _rows;
        private readonly PrefsFloat _beatsPerChange;
        private readonly PrefsInt _seed;

        private LayoutSlot[] _slots = Array.Empty<LayoutSlot>();
        private (Rect2 Area, int Columns, int Rows) _slotsKey;

        public LetterGridPattern() : base("Letter Grid",
            "One upright letter centered in every cell, picked at random from the letters and re-rolled on the beat.")
        {
            _letters = new PrefsString(Key("Letters"), "{main}");
            _size = new PrefsFloat(Key("Size"), 110);
            _rows = new PrefsInt(Key("Rows"), 6);
            _beatsPerChange = new PrefsFloat(Key("Beats Per Change"), 1);
            _seed = new PrefsInt(Key("Seed"), 1);
        }

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(
                ui.Text(_letters, "Letters"),
                ui.Slider(_size, "Size", 8f, 400f),
                ui.Slider(_rows, "Rows", 1, 30),
                ui.Slider(_beatsPerChange, "Beats Per Change", 0.25f, 16f),
                ui.Plain(_seed, "Seed"));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            // Square-ish cells: the column count follows the output aspect ratio.
            var area = context.Frame.Bounds;
            // Fewer rows for a large logo, so the logos keep their gaps (a cell LogoCell times the logo's side).
            var size = context.Px(_size.Get());
            var logoSide = LogoSide(context, size);
            var rows = Math.Max(1, _rows.Get());
            if (logoSide > 0) rows = Math.Max(1, Math.Min(rows, (int)Math.Floor(area.Height / (logoSide * LogoCell))));
            var columns = Math.Max(1, (int)Math.Floor(rows * area.Width / area.Height));
            var key = (area, columns, rows);
            if (!key.Equals(_slotsKey) || _slots.Length == 0)
            {
                _slots = GridDistributor.Distribute(area, columns, rows);
                _slotsKey = key;
            }

            var step = BeatSteps.Step(context.Beats, Math.Max(0.25f, _beatsPerChange.Get()));
            FitLogo(context, size, Math.Min(area.Width / columns, area.Height / rows));
            var placement = new PlacementOptions(size, HorizontalAnchor.InkCenter,
                VerticalAnchor.CapCenter, RotationMode.Upright);
            context.Drawer.DrawRandom(_slots, Letters(context.Text(_letters.Get())), _seed.Get(), step,
                placement, context.Color);
        }
    }
}
