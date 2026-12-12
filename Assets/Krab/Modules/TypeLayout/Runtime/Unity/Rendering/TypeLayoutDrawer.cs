using System.Collections.Generic;
using Krab.TypeLayout.Core.Distribution;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Paths;
using Krab.TypeLayout.Core.Placement;
using Krab.TypeLayout.Core.Text;
using Unite.Canvas;
using Unite.Text.Fonts;
using UnityEngine;

namespace Krab.TypeLayout.Unity.Rendering
{
    /// <summary>
    /// Runs Core layouts and draws them with one font, optionally with guides. Reuses its buffers. The logo
    /// (<see cref="LogoWords.Token"/> in a text) is measured as a square (<see cref="LogoGlyphMetrics"/>) and drawn as
    /// <see cref="Logo"/> by the image renderer, where the glyphs are and turned as they are.
    /// </summary>
    public sealed class TypeLayoutDrawer
    {
        // Live text edits create a new entry per keystroke; dropping the cache now and then bounds it.
        private const int MaxCachedTexts = 64;

        private static readonly Color PathGuideColor = new(1f, 0.85f, 0.2f, 0.6f);
        private static readonly Color AnchorGuideColor = new(1f, 0.2f, 0.8f, 0.9f);

        private readonly UCanvas _canvas;
        private readonly FontFace _font;
        private readonly Dictionary<string, string[]> _clusters = new();
        private readonly Dictionary<(string Text, double Size, double LogoScale), FlowGlyph[]> _glyphs = new();
        private readonly List<FlowItem> _flowItems = new();
        private readonly List<LayoutSlot> _slots = new();
        private readonly List<string> _texts = new();
        private readonly List<GlyphPlacement> _placements = new();
        private readonly List<GlyphPlacement> _letters = new();
        private readonly TypeLayoutImageRenderer _images;

        /// <param name="images">Draws the logos; without it they are left out.</param>
        public TypeLayoutDrawer(UCanvas canvas, FontFace font, TypeLayoutImageRenderer images = null)
        {
            _canvas = canvas;
            _font = font;
            _images = images;
            Metrics = new LogoGlyphMetrics(new UniteGlyphMetrics(canvas, font));
        }

        /// <summary>The font's metrics, with the logo measured as a square (its size is Metrics.Scale).</summary>
        public LogoGlyphMetrics Metrics { get; }

        /// <summary>The picture drawn for the logo; without it nothing is drawn there.</summary>
        public Texture Logo { get; set; }

        /// <summary>The camera the canvas draws on, for the logos.</summary>
        public Camera Camera { get; set; }

        public bool ShowGuides { get; set; }

        public IReadOnlyList<string> Clusters(string text)
        {
            text ??= string.Empty;
            if (_clusters.TryGetValue(text, out var clusters)) return clusters;

            if (_clusters.Count >= MaxCachedTexts) _clusters.Clear();

            clusters = TextClusters.Split(text);
            _clusters.Add(text, clusters);
            return clusters;
        }

        /// <summary>One text per slot, repeating the text's clusters from <paramref name="start"/>.</summary>
        public void DrawSequence(IReadOnlyList<LayoutSlot> slots, string text, int start, PlacementOptions placement,
            Color color)
        {
            var clusters = Clusters(text);
            if (clusters.Count == 0) return;

            TextSequence.Cycle(clusters, slots.Count, start, _texts);
            DrawPlaced(slots, placement, color);
        }

        /// <summary>One seeded random cluster of the text per slot; a new step re-rolls them.</summary>
        public void DrawRandom(IReadOnlyList<LayoutSlot> slots, string text, int seed, long step,
            PlacementOptions placement, Color color)
        {
            var clusters = Clusters(text);
            if (clusters.Count == 0) return;

            TextPicker.Random(clusters, slots.Count, seed, step, _texts);
            DrawPlaced(slots, placement, color);
        }

        /// <summary>One given text per slot (a text may hold several characters, such as "12").</summary>
        public void DrawTexts(IReadOnlyList<LayoutSlot> slots, IReadOnlyList<string> texts, PlacementOptions placement,
            Color color)
        {
            _texts.Clear();
            for (var i = 0; i < texts.Count; i++)
                _texts.Add(texts[i]);

            DrawPlaced(slots, placement, color);
        }

        public void DrawFlow(ILayoutPath path, string text, FlowOptions flow, PlacementOptions placement, Color color)
        {
            DrawPathGuide(path);
            text = SeparateRepeats(text, flow);
            var clusters = Clusters(text);
            if (clusters.Count == 0) return;

            FlowDistributor.Flow(path, Glyphs(text, clusters, placement.Size), flow, _flowItems);
            _slots.Clear();
            _texts.Clear();
            foreach (var item in _flowItems)
            {
                _slots.Add(item.Slot);
                _texts.Add(clusters[item.ClusterIndex]);
            }

            DrawPlaced(_slots, placement, color);
        }

        // Text that repeats along the path ends with a space, so one copy's last word and the next one's first do not
        // run together ("shirt in" rather than "shirtin").
        private static string SeparateRepeats(string text, FlowOptions flow)
        {
            if (flow.Fill == FlowFill.None || string.IsNullOrEmpty(text) || char.IsWhiteSpace(text[text.Length - 1])) return text;

            return text + " ";
        }

        /// <summary>A filled rectangle without outline, such as a highlight behind text.</summary>
        public void FillRect(Rect2 rect, Color color)
        {
            _canvas.Push();
            try
            {
                _canvas.NoStroke();
                _canvas.Fill(color);
                _canvas.Rect((float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height);
            }
            finally
            {
                _canvas.Pop();
            }
        }

        public void DrawPathGuide(ILayoutPath path)
        {
            if (ShowGuides) UniteGuideRenderer.DrawPath(_canvas, path, PathGuideColor);
        }

        private FlowGlyph[] Glyphs(string text, IReadOnlyList<string> clusters, double size)
        {
            var key = (text, size, Metrics.Scale);
            if (_glyphs.TryGetValue(key, out var glyphs)) return glyphs;

            if (_glyphs.Count >= MaxCachedTexts) _glyphs.Clear();

            glyphs = new FlowGlyph[clusters.Count];
            for (var i = 0; i < clusters.Count; i++)
                glyphs[i] = FlowGlyph.FromMeasure(Metrics.Measure(clusters[i]), size);

            _glyphs.Add(key, glyphs);
            return glyphs;
        }

        private void DrawPlaced(IReadOnlyList<LayoutSlot> slots, PlacementOptions placement, Color color)
        {
            GlyphPlacer.Place(slots, _texts, Metrics, placement, _placements);
            UniteTextRenderer.Draw(_canvas, _font, Letters(color), color);
            if (ShowGuides) UniteGuideRenderer.DrawAnchors(_canvas, _placements, AnchorGuideColor);
        }

        /// <summary>
        /// An image this frame in rect (output pixels), keeping its proportions, tinted by color: for a pattern that
        /// places a picture itself.
        /// </summary>
        public void DrawImage(Texture texture, Rect2 rect, Color color)
        {
            if (_images == null || !_canvas) return;

            _images.Draw(Camera, _canvas.gameObject.layer, texture, rect.Center, rect.Width, rect.Height, 0, color);
        }

        // The placements without the logos, which are drawn here as pictures (the font has nothing for them).
        private IReadOnlyList<GlyphPlacement> Letters(Color color)
        {
            var hasLogo = false;
            foreach (var placement in _placements)
            {
                if (placement.Text != LogoWords.Token) continue;

                hasLogo = true;
                DrawLogo(placement, color);
            }

            if (!hasLogo) return _placements;

            _letters.Clear();
            foreach (var placement in _placements)
            {
                if (placement.Text != LogoWords.Token) _letters.Add(placement);
            }

            return _letters;
        }

        // The logo's square from the pen origin on the baseline, turned with the glyph as the canvas turns it.
        private void DrawLogo(GlyphPlacement placement, Color color)
        {
            if (_images == null || !Logo || !_canvas) return;

            var offset = Metrics.Center;
            var radians = Angles.ToRadians(placement.RotationDegrees);
            var cos = System.Math.Cos(radians);
            var sin = System.Math.Sin(radians);
            var x = (offset.X * cos - offset.Y * sin) * placement.Size;
            var y = (offset.X * sin + offset.Y * cos) * placement.Size;
            var center = new Point2(placement.Origin.X + x, placement.Origin.Y + y);
            var side = Metrics.Side * placement.Size;
            _images.Draw(Camera, _canvas.gameObject.layer, Logo, center, side, side, placement.RotationDegrees, color);
        }
    }
}
