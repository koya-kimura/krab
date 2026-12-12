using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Text;
using Krab.TypeLayout.Unity.Rendering;
using UnityEngine;

namespace Krab.TypeLayout.Performance
{
    /// <summary>What every pattern needs for one frame.</summary>
    public readonly struct PatternContext
    {
        public PatternContext(LayoutFrame frame, Rect2 safeArea, double beats, float bpm, TypeLayoutDrawer drawer,
            Color color, TypeWords words, LogoMode logoMode = LogoMode.Text)
        {
            LogoMode = logoMode;
            Words = words;
            Frame = frame;
            SafeArea = safeArea;
            Beats = beats;
            Bpm = bpm;
            Drawer = drawer;
            Color = color;
        }

        public LayoutFrame Frame { get; }

        /// <summary>Output bounds inset by the shared margin, in output pixels.</summary>
        public Rect2 SafeArea { get; }

        /// <summary>Running beat count of the tempo clock.</summary>
        public double Beats { get; }

        public float Bpm { get; }

        public TypeLayoutDrawer Drawer { get; }

        public Color Color { get; }

        public TypeWords Words { get; }

        /// <summary>
        /// What the pattern lays out: the words, a logo for each, or every other word a logo (Text when the pattern
        /// takes no logo or there is no logo picture).
        /// </summary>
        public LogoMode LogoMode { get; }

        /// <summary>
        /// A pattern's text with tokens such as {main} or {time} replaced, and words turned into the logo as
        /// <see cref="LogoMode"/> says.
        /// </summary>
        public string Text(string template) => Words.Resolve(template, LogoMode);

        /// <summary>As <see cref="Text"/>, but each letter (not each word) is one logo: for a ring of letters.</summary>
        public string TextByLetter(string template) => Words.Resolve(template, LogoMode, LogoUnit.Letter);

        /// <summary>Reference pixels (1080 tall) to output pixels.</summary>
        public double Px(double reference) => Frame.ToPixels(reference);
    }
}
