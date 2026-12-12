using System;
using System.Collections.Generic;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using Krab.TypeLayout.Core.Text;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance
{
    /// <summary>
    /// A text layout whose arrangement and motion are written in code. Only its parameters (text, size, speed...)
    /// are exposed to the settings UI and saved in Prefs. Lengths are reference pixels (1080 tall).
    /// </summary>
    public abstract class TypePattern
    {
        // Characters per description line that fit the settings window.
        private const int DescriptionLineLength = 52;
        // The share of a row or cell a logo may take, so logos next to each other keep apart.
        private const double LogoRoomShare = 0.85;

        private readonly PrefsBool _enabled;

        private string _lettersSource;
        private string _letters;

        protected TypePattern(string name, string description, bool enabled = false)
        {
            Name = name;
            Description = description;
            _enabled = new PrefsBool(Key("Enabled"), enabled);
        }

        public string Name { get; }

        public string Description { get; }

        /// <summary>False for a pattern whose words stay words whatever the logo mode (such as credits).</summary>
        public virtual bool TakesLogo => true;

        /// <summary>
        /// The logo's side against the capitals' height in this pattern, from the panel's size (as it is by default).
        /// Set before each draw; <see cref="FitLogo"/> may then make it smaller.
        /// </summary>
        public virtual double LogoScale(double size) => size;

        public bool Enabled
        {
            get => _enabled.Get();
            set => _enabled.Set(value);
        }

        /// <summary>Why the last draw was skipped (an out-of-range parameter), or null.</summary>
        public string Error { get; private set; }

        /// <summary>The on/off toggle and a fold with the description, the parameters and why it was skipped.</summary>
        public VisualElement CreateSettings(ISettingsUi ui)
        {
            var skipped = ui.Label(() => Error == null ? string.Empty : $"Skipped: {Error}");
            skipped.style.color = new Color(1f, 0.75f, 0.3f);
            return ui.Column(ui.Toggle(_enabled, Name),
                ui.Fold($"Edit {Name}", ui.Label(UiText.Wrap(Description, DescriptionLineLength)),
                    CreateParameters(ui), skipped));
        }

        public void Draw(in PatternContext context)
        {
            if (!Enabled) return;

            // Parameters typed into the UI can be out of range; skip the pattern and show why instead of
            // logging every frame.
            try
            {
                DrawPattern(context);
                Error = null;
            }
            catch (ArgumentException exception)
            {
                Error = exception.Message;
            }
        }

        /// <summary>
        /// How far scrolling paths run past the frame, in output pixels: wider than any glyph of the size even
        /// when turned, so glyphs are born and dropped outside the frame instead of popping on screen.
        /// </summary>
        protected static double Overhang(double size) => size * 2;

        /// <summary>
        /// As <see cref="Overhang(double)"/>, and wider than a logo too (its room on both sides, turned), so a large
        /// logo is not born or dropped on screen. Call after <see cref="FitLogo"/>.
        /// </summary>
        protected static double Overhang(in PatternContext context, double size) =>
            Math.Max(Overhang(size), LogoSide(context, size) * 2.5);

        /// <summary>The logo's side in output pixels at text size size, or 0 when the pattern lays out words.</summary>
        protected static double LogoSide(in PatternContext context, double size) =>
            context.LogoMode == LogoMode.Text ? 0 : context.Drawer.Metrics.Side * size;

        /// <summary>
        /// Corner radius of the line through the middle of the glyphs, in output pixels: the smallest that keeps
        /// glyphs on the inside of a turn apart at the tightest tracking the turning patterns use.
        /// </summary>
        protected static double CornerRadius(double size) => size * 1.5;

        /// <summary>
        /// The rounded rectangle through the middle of glyphs that hang inward from <paramref name="edge"/>. Spacing
        /// glyphs along their middle keeps the gaps even round a corner; along the edge they would bunch inside it.
        /// Place them with <see cref="VerticalAnchor.CapCenter"/>.
        /// </summary>
        protected static PolylinePath HangingLoop(in PatternContext context, Rect2 edge, double size,
            List<Point2> points)
        {
            var middle = context.Drawer.Metrics.CapHeight * size / 2;
            RoundedCorners.Rect(edge.Inset(middle), CornerRadius(size), points);
            return new PolylinePath(points, closed: true);
        }

        /// <summary>
        /// Keeps the logo inside room output pixels (the pitch of the pattern's rows, columns or cells) at text size
        /// size, so logos side by side keep apart (they take share of it); it only ever gets smaller.
        /// </summary>
        protected static void FitLogo(in PatternContext context, double size, double room,
            double share = LogoRoomShare)
        {
            var metrics = context.Drawer.Metrics;
            var capHeight = metrics.CapHeight * size;
            if (capHeight <= 0 || room <= 0) return;

            metrics.Scale = Math.Min(metrics.Scale, room * share / capHeight);
        }

        protected string Key(string setting) => $"TypeLayout {Name} {setting}";

        /// <summary>
        /// The text without spaces, for patterns that place single letters. Cached until the text changes.
        /// </summary>
        protected string Letters(string text)
        {
            if (text == _lettersSource) return _letters;

            _lettersSource = text;
            _letters = text?.Replace(" ", string.Empty) ?? string.Empty;
            return _letters;
        }

        protected abstract VisualElement CreateParameters(ISettingsUi ui);

        protected abstract void DrawPattern(in PatternContext context);
    }
}
