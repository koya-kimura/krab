using System;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Distribution;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using Krab.TypeLayout.Performance;
using Krab.TypeLayout.Unity.Rendering;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance.Credits
{
    /// <summary>
    /// The show's credits in the top half, still: the title on one line at the top left, the logo at the top right
    /// (TypeLayoutPerformance.Logo, the show's CreditsLogo), and under the title, set in from its left, the lines as credits run (a name, a thin rule, the
    /// item flush right). The words and the layout are fixed here, not in the settings: they were settled with the
    /// show. Lengths are reference pixels (1080 tall).
    /// </summary>
    public sealed class CreditsPattern : TypePattern
    {
        public const string PatternName = "Credits";

        private const string Title = "in the blue shirt meets LAUSBUB";
        private const double TitleSize = 81;
        private const double LineSize = 31;
        // From the title's cap height down to the first line's, then from line to line.
        private const double FirstLineGap = 56;
        private const double LinePitch = 55;
        // The title a little below where its tallest letter would meet the logo's top: it looks right lower.
        private const double TitleDrop = 6;
        // The lines start this share of the title's width in from its left, and end under its right.
        private const double LineIndent = 0.42;
        // Between a name or item and the rule.
        private const double RuleGap = 17;
        private const double RuleThickness = 2;
        private const double LogoSize = 240;
        // The clear margin round the logo in its picture (8 of 1217 px), so its frame's top meets the title's.
        private const double LogoMargin = 8.0 / 1217.0;
        // Between the title and the logo, at the least.
        private const double LogoGap = 48;

        private static readonly (string Name, string Item)[] Lines =
        {
            ("Date", "2026.12.12 SAT"),
            ("Venue", "CLUB METRO, Kyoto")
        };

        private readonly TypeLayoutPerformance _type;

        public CreditsPattern(TypeLayoutPerformance type) : base(PatternName,
            "The show's credits: the title and the date and venue at the top left, the logo at the top right.")
        {
            _type = type;
        }

        /// <summary>The credits stay words whatever the logo mode; the logo has its own place here.</summary>
        public override bool TakesLogo => false;

        protected override VisualElement CreateParameters(ISettingsUi ui)
        {
            return ui.Column(ui.Label("文言と配置はコードで決めている（CreditsPattern）。"));
        }

        protected override void DrawPattern(in PatternContext context)
        {
            var area = context.SafeArea;
            var drawer = context.Drawer;
            var logoSide = Math.Min(context.Px(LogoSize), Math.Min(area.Width, area.Height) / 2);
            var margin = logoSide * LogoMargin;
            var logo = new Rect2(area.Right - logoSide + margin, area.Top - margin, logoSide, logoSide);
            if (_type && _type.Logo) drawer.DrawImage(_type.Logo, logo, context.Color);

            // The title on one line, smaller if it would run into the logo.
            var room = logo.Left - context.Px(LogoGap) - area.Left;
            var titleSize = context.Px(TitleSize);
            var titleWidth = Width(drawer, Title, titleSize);
            if (titleWidth > room && titleWidth > 0)
            {
                titleSize *= room / titleWidth;
                titleWidth = room;
            }

            var hang = new PlacementOptions(titleSize, vertical: VerticalAnchor.CapTop);
            var start = new FlowOptions(inkFlush: true);
            var end = new FlowOptions(alignment: FlowAlignment.End, inkFlush: true);
            // Hung so the top of its tallest letter (an ascender, above the cap height) meets the logo's top. To the
            // logo, past the title: a path cut to its width could drop its last letter.
            var top = area.Top + Overshoot(drawer, Title) * titleSize + context.Px(TitleDrop) * titleSize /
                context.Px(TitleSize);
            drawer.DrawFlow(Line(area.Left, logo.Left, top), Title, start, hang, context.Color);

            var scale = titleSize / context.Px(TitleSize);
            var lineSize = context.Px(LineSize) * scale;
            var lineHang = new PlacementOptions(lineSize, vertical: VerticalAnchor.CapTop);
            var left = area.Left + titleWidth * LineIndent;
            var right = area.Left + titleWidth;
            var cap = drawer.Metrics.CapHeight * lineSize;
            var gap = context.Px(RuleGap) * scale;
            var thickness = Math.Max(1, context.Px(RuleThickness));
            var rule = Color.white;
            var y = top + drawer.Metrics.CapHeight * titleSize + context.Px(FirstLineGap) * scale;
            foreach (var (name, item) in Lines)
            {
                var path = Line(left, right, y);
                drawer.DrawFlow(path, name, start, lineHang, context.Color);
                drawer.DrawFlow(path, item, end, lineHang, context.Color);

                var from = left + Width(drawer, name, lineSize) + gap;
                var to = right - Width(drawer, item, lineSize) - gap;
                if (to > from) drawer.FillRect(new Rect2(from, y + (cap - thickness) / 2, to - from, thickness), rule);
                y += context.Px(LinePitch) * scale;
            }
        }

        private static LinePath Line(double left, double right, double y) =>
            new(new Point2(left, y), new Point2(Math.Max(right, left + 1), y));

        // How far the text's ink rises above the cap height, at size 1.
        private static double Overshoot(TypeLayoutDrawer drawer, string text)
        {
            var highest = 0.0;
            foreach (var cluster in drawer.Clusters(text))
            {
                var measure = drawer.Metrics.Measure(cluster);
                if (measure.HasInk) highest = Math.Max(highest, -measure.InkTop);
            }

            return Math.Max(0, highest - drawer.Metrics.CapHeight);
        }

        // The text's advance at size, in output pixels.
        private static double Width(TypeLayoutDrawer drawer, string text, double size)
        {
            var width = 0.0;
            foreach (var cluster in drawer.Clusters(text)) width += drawer.Metrics.Measure(cluster).Advance * size;
            return width;
        }
    }
}
