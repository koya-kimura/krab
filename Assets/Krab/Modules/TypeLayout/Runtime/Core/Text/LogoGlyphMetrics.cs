using Krab.TypeLayout.Core.Geometry;

namespace Krab.TypeLayout.Core.Text
{
    /// <summary>
    /// A font's metrics with the logo (<see cref="LogoWords.Token"/>) measured as a square: as tall as the capitals
    /// times <see cref="Scale"/>, on the middle of their height, with <see cref="Gap"/> of its side clear on each side.
    /// The logo is not flat like letters, so it takes its own width: the words keep the font's spacing and a logo
    /// opens it.
    /// </summary>
    public sealed class LogoGlyphMetrics : IGlyphMetrics
    {
        /// <summary>The room on each side of the logo, against its side.</summary>
        public const double Gap = 0.3;

        private readonly IGlyphMetrics _font;
        private double _scale = 1;

        public LogoGlyphMetrics(IGlyphMetrics font)
        {
            _font = Require.NotNull(font, nameof(font));
        }

        public double Ascent => _font.Ascent;

        public double Descent => _font.Descent;

        public double CapHeight => _font.CapHeight;

        /// <summary>The logo's side against the capitals' height.</summary>
        public double Scale
        {
            get => _scale;
            set => _scale = Require.Positive(value, nameof(value));
        }

        /// <summary>The logo's side at size 1.</summary>
        public double Side => _font.CapHeight * _scale;

        /// <summary>The logo's center from the pen origin on the baseline at size 1, y down.</summary>
        public Point2 Center => new(Side * (0.5 + Gap), -_font.CapHeight / 2);

        public GlyphMeasure Measure(string cluster)
        {
            if (cluster != LogoWords.Token) return _font.Measure(cluster);

            var side = Side;
            var gap = side * Gap;
            var middle = _font.CapHeight / 2;
            return new GlyphMeasure(side + gap * 2, gap, -middle - side / 2, gap + side, -middle + side / 2);
        }
    }
}
