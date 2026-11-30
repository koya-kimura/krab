using Krab.ImageLayer.Core.Placement;
using Krab.ImageLayer.Unity.Rendering;
using Unite.Canvas;
using Unite.Text;
using UnityEngine;

namespace Krab.Labs.Storefront
{
    // Drawing of the grid, the header and the zoomed product page.
    public sealed partial class StorefrontLayer
    {
        private static readonly string[] SearchWords =
            { "vintage shirt", "dance moves", "a new car", "something to hold", "more beats", "happiness" };

        private void DrawFeed(GridLayout layout, double beat)
        {
            var theme = StorefrontTheme.Get(_theme.Get());
            var images = _images ? _images.Canvas : null;
            var zoom = Smooth(_zoom);
            var fade = 1f - zoom;

            Fill(_backCanvas, theme.Page);
            _backCanvas?.Rect(0f, 0f, layout.Width, layout.Height);
            _canvas.TextFont(_font.Face);
            _canvas.TextAlign(TextAlignMode.Left, TextVerticalAlignMode.Top);

            _visibleSlots.Clear();
            var firstRow = Mathf.FloorToInt((float)_scroll) - 1;
            for (var row = firstRow; ; row++)
            {
                var top = layout.RowTop(row - _scroll);
                if (top > layout.Height) break;
                if (top + layout.CardHeight < 0f) continue;

                for (var column = 0; column < layout.Columns; column++)
                {
                    var slot = (long)row * layout.Columns + column;
                    var rect = new Rect(layout.ColumnLeft(column), top, layout.CardWidth, layout.CardHeight);
                    if (rect.yMin > layout.HeaderHeight && rect.yMax < layout.Height) _visibleSlots.Add(slot);

                    DrawCard(theme, images, slot, rect, beat, fade);
                }
            }

            if (zoom > 0f && _zoomSlot >= 0) DrawProductPage(theme, images, layout, ProductAt(_zoomSlot), beat, zoom);
            DrawHeader(theme, layout, beat);
        }

        private void DrawCard(StorefrontTheme theme, ImageCanvas images, long slot, Rect rect, double beat,
            float fade)
        {
            var product = ProductAt(slot);
            var cart = FindEvent(slot, CardEventKind.Cart, beat, out var cartProgress);
            var soldOut = FindEvent(slot, CardEventKind.SoldOut, beat, out _);
            if (cart) rect = Inflate(rect, rect.width * 0.06f * Mathf.Sin(cartProgress * Mathf.PI));

            var w = rect.width;
            var pad = w * 0.05f;
            var box = new Rect(rect.x + pad, rect.y + pad, w - pad * 2f, w - pad * 2f);

            // Back: card, image well, button.
            if (_backCanvas)
            {
                Fill(_backCanvas, theme.Card, fade);
                if (theme.Outline.a > 0f)
                {
                    _backCanvas.Stroke(Alpha(theme.Outline, fade));
                    _backCanvas.StrokeWeight(2f);
                }

                _backCanvas.Rect(rect.x, rect.y, rect.width, rect.height, w * 0.035f);
                Fill(_backCanvas, Color.Lerp(theme.Card, theme.Page, 0.6f), fade);
                _backCanvas.Rect(box.x, box.y, box.width, box.height, w * 0.025f);
                Fill(_backCanvas, cart ? theme.Sale : soldOut ? theme.SubText : theme.Accent, fade);
                _backCanvas.Rect(box.x, rect.yMax - pad - w * 0.1f, box.width, w * 0.1f, w * 0.05f);
            }

            // Middle: the photo, grey while sold out.
            if (product.Clip != null && images != null)
            {
                var style = ImageStyle.Default;
                style.Tint = new Color(1f, 1f, 1f, fade);
                if (soldOut)
                {
                    style.Duotone = 1f;
                    style.Dark = new Color(0.2f, 0.2f, 0.2f);
                    style.Light = new Color(0.75f, 0.75f, 0.75f);
                }

                images.Style = style;
                var frame = product.Clip.AtPosition(beat * _clipFramesPerBeat.Get() + product.Seed % 97);
                var inset = box.width * 0.06f;
                images.ImageFit(product.Clip, frame, box.x + inset, box.y + inset, box.width - inset * 2f,
                    box.height - inset * 2f);
            }

            // Front: motions, text, badges.
            if (product.Motion >= 0)
                StorefrontMotion.Draw(_canvas, product.Motion, box, beat, fade, Alpha(theme.Accent, fade), product.Seed);

            foreach (var cardEvent in _events)
            {
                if (cardEvent.Slot != slot || cardEvent.Kind != CardEventKind.Motion) continue;

                var amount = Mathf.Sin(cardEvent.Progress(beat) * Mathf.PI) * fade;
                StorefrontMotion.Draw(_canvas, cardEvent.Motion, box, beat, amount, Alpha(theme.Sale, amount),
                    product.Seed);
            }

            var x = box.x;
            var y = box.yMax + pad * 0.7f;
            Label(product.Category, x, y, w * 0.045f, theme.SubText, fade);
            Label(product.Name, x, y + w * 0.06f, w * 0.068f, theme.Text, fade);
            DrawRating(theme, product, x, y + w * 0.145f, w, fade);
            DrawPrice(theme, product, x, y + w * 0.2f, w * 0.085f, fade);

            var buttonText = cart ? "ADDED TO CART" : soldOut ? "SOLD OUT" : "ADD TO CART";
            _canvas.TextAlign(TextAlignMode.Center, TextVerticalAlignMode.Center);
            Label(buttonText, rect.center.x, rect.yMax - pad - w * 0.05f, w * 0.045f, OnColor(theme.Accent), fade);
            _canvas.TextAlign(TextAlignMode.Left, TextVerticalAlignMode.Top);

            if (product.Badge != null) Badge(product.Badge, box.x + pad * 0.5f, box.y + pad * 0.5f, w, theme, fade);
            if (_sale.Value) Badge($"-{product.SalePercent}%", box.x + pad * 0.5f, box.yMax - pad * 0.5f - w * 0.075f,
                w, new Color(1f, 1f, 1f), theme.Sale, fade);
            if (soldOut) Stamp("SOLD OUT", box, theme.Sale, fade);
        }

        private void DrawRating(StorefrontTheme theme, StorefrontProduct product, float x, float y, float w, float fade)
        {
            var size = w * 0.035f;
            _canvas.NoStroke();
            for (var i = 0; i < 5; i++)
            {
                var on = product.Rating >= i + 0.5f;
                _canvas.Fill(Alpha(on ? theme.Accent : theme.SubText * new Color(1f, 1f, 1f, 0.35f), fade));
                _canvas.Rect(x + i * size * 1.3f, y + size * 0.15f, size, size, size * 0.2f);
            }

            Label($"{product.Rating:0.0} ({product.Reviews:N0})", x + size * 7f, y, w * 0.045f, theme.SubText, fade);
        }

        private void DrawPrice(StorefrontTheme theme, StorefrontProduct product, float x, float y, float size,
            float fade)
        {
            if (!_sale.Value)
            {
                Label($"¥{product.Price:N0}", x, y, size, theme.Text, fade);
                return;
            }

            var salePrice = Mathf.RoundToInt(product.Price * (100 - product.SalePercent) / 100f / 10f) * 10 - 2;
            var saleText = $"¥{salePrice:N0}";
            Label(saleText, x, y, size, theme.Sale, fade);
            _canvas.TextSize(size);
            var offset = _canvas.TextWidth(saleText) + size * 0.4f;

            var original = $"¥{product.Price:N0}";
            var small = size * 0.6f;
            Label(original, x + offset, y + size * 0.3f, small, theme.SubText, fade);
            _canvas.TextSize(small);
            _canvas.Stroke(Alpha(theme.SubText, fade));
            _canvas.StrokeWeight(Mathf.Max(small * 0.08f, 1f));
            _canvas.Line(x + offset, y + size * 0.3f + small * 0.55f, x + offset + _canvas.TextWidth(original),
                y + size * 0.3f + small * 0.55f);
            _canvas.NoStroke();
        }

        private void DrawHeader(StorefrontTheme theme, GridLayout layout, double beat)
        {
            var h = layout.HeaderHeight;
            var w = layout.Width;
            _canvas.NoStroke();
            _canvas.Fill(theme.Card);
            _canvas.Rect(0f, 0f, w, h);
            _canvas.Fill(Alpha(theme.SubText, 0.3f));
            _canvas.Rect(0f, h - 2f, w, 2f);

            _canvas.TextAlign(TextAlignMode.Left, TextVerticalAlignMode.Center);
            Label("KRAB STORE", h * 0.4f, h * 0.5f, h * 0.38f, theme.Text, 1f);

            // Search box with a query that types itself out over two bars.
            var boxX = w * 0.3f;
            var boxW = w * 0.38f;
            _canvas.Stroke(Alpha(theme.SubText, 0.6f));
            _canvas.StrokeWeight(2f);
            _canvas.Fill(Color.Lerp(theme.Card, theme.Page, 0.5f));
            _canvas.Rect(boxX, h * 0.22f, boxW, h * 0.56f, h * 0.28f);
            _canvas.NoStroke();
            var word = SearchWords[(int)(beat / 8.0) % SearchWords.Length];
            var typed = Mathf.Clamp((int)(beat % 8.0 * word.Length / 4.0), 0, word.Length);
            var cursor = beat % 1.0 < 0.5 ? "|" : "";
            Label($"Search  {word.Substring(0, typed)}{cursor}", boxX + h * 0.3f, h * 0.5f, h * 0.24f,
                typed == 0 ? theme.SubText : theme.Text, 1f);

            _canvas.TextAlign(TextAlignMode.Right, TextVerticalAlignMode.Center);
            Label($"{CategoryLabel()}   CART", w - h * 1.1f, h * 0.5f, h * 0.24f, theme.Text, 1f);
            _canvas.Fill(theme.Accent);
            var pulse = 1f + 0.25f * (1f - Mathf.Clamp01((float)(beat % 1.0) * 3f));
            _canvas.Circle(w - h * 0.65f, h * 0.5f, h * 0.5f * pulse);
            _canvas.TextAlign(TextAlignMode.Center, TextVerticalAlignMode.Center);
            Label(_cartCount.ToString(), w - h * 0.65f, h * 0.5f, h * 0.24f, OnColor(theme.Accent), 1f);
            _canvas.TextAlign(TextAlignMode.Left, TextVerticalAlignMode.Top);
        }

        // The product grows from the middle into a detail page while the zoom pad is held.
        private void DrawProductPage(StorefrontTheme theme, ImageCanvas images, GridLayout layout,
            StorefrontProduct product, double beat, float zoom)
        {
            var full = new Rect(0f, layout.HeaderHeight, layout.Width, layout.Height - layout.HeaderHeight);
            var page = Lerp(new Rect(full.center, Vector2.zero), full, zoom);
            if (_backCanvas)
            {
                Fill(_backCanvas, theme.Card);
                _backCanvas.Rect(page.x, page.y, page.width, page.height);
            }

            var box = new Rect(page.x + page.width * 0.05f, page.y + page.height * 0.08f, page.width * 0.45f,
                page.height * 0.84f);
            if (product.Clip != null && images != null)
            {
                images.Style = ImageStyle.Default;
                var frame = product.Clip.AtPosition(beat * _clipFramesPerBeat.Get());
                images.ImageFit(product.Clip, frame, box.x, box.y, box.width, box.height, FitMode.Contain);
            }
            else if (product.Motion >= 0)
            {
                StorefrontMotion.Draw(_canvas, product.Motion, box, beat, 1f, theme.Accent, product.Seed);
            }

            var x = page.x + page.width * 0.56f;
            var y = page.y + page.height * 0.12f;
            var s = page.height * 0.06f;
            Label(product.Category, x, y, s * 0.5f, theme.SubText, zoom);
            Label(product.Name, x, y + s * 0.8f, s * 1.2f, theme.Text, zoom);
            DrawRating(theme, product, x, y + s * 2.6f, page.width * 0.4f, zoom);
            DrawPrice(theme, product, x, y + s * 3.6f, s * 1.4f, zoom);
            Label("Free shipping · Arrives on the next beat", x, y + s * 5.6f, s * 0.45f, theme.SubText, zoom);

            _canvas.NoStroke();
            _canvas.Fill(Alpha(theme.Accent, zoom));
            _canvas.Rect(x, y + s * 7f, page.width * 0.3f, s * 1.3f, s * 0.65f);
            _canvas.TextAlign(TextAlignMode.Center, TextVerticalAlignMode.Center);
            Label("BUY NOW", x + page.width * 0.15f, y + s * 7.65f, s * 0.55f, OnColor(theme.Accent), zoom);
            _canvas.TextAlign(TextAlignMode.Left, TextVerticalAlignMode.Top);
        }

        private void Badge(string text, float x, float y, float w, StorefrontTheme theme, float fade) =>
            Badge(text, x, y, w, OnColor(theme.Text), theme.Text, fade);

        private void Badge(string text, float x, float y, float w, Color textColor, Color fill, float fade)
        {
            var size = w * 0.04f;
            _canvas.TextSize(size);
            var width = _canvas.TextWidth(text) + size * 1.2f;
            _canvas.NoStroke();
            _canvas.Fill(Alpha(fill, fade));
            _canvas.Rect(x, y, width, size * 1.9f, size * 0.4f);
            Label(text, x + size * 0.6f, y + size * 0.45f, size, textColor, fade);
        }

        private void Stamp(string text, Rect box, Color color, float fade)
        {
            _canvas.Push();
            _canvas.Translate(box.center.x, box.center.y);
            _canvas.Rotate(-12f * Mathf.Deg2Rad);
            var size = box.width * 0.14f;
            _canvas.TextSize(size);
            var width = _canvas.TextWidth(text) + size;
            _canvas.NoFill();
            _canvas.Stroke(Alpha(color, fade));
            _canvas.StrokeWeight(size * 0.12f);
            _canvas.Rect(-width * 0.5f, -size * 0.85f, width, size * 1.7f, size * 0.2f);
            _canvas.NoStroke();
            _canvas.TextAlign(TextAlignMode.Center, TextVerticalAlignMode.Center);
            Label(text, 0f, 0f, size, color, fade);
            _canvas.TextAlign(TextAlignMode.Left, TextVerticalAlignMode.Top);
            _canvas.Pop();
        }

        private void Label(string text, float x, float y, float size, Color color, float fade)
        {
            _canvas.NoStroke();
            _canvas.Fill(Alpha(color, fade));
            _canvas.TextSize(size);
            _canvas.Text(text, x, y);
        }

        private bool FindEvent(long slot, CardEventKind kind, double beat, out float progress)
        {
            foreach (var cardEvent in _events)
            {
                if (cardEvent.Slot != slot || cardEvent.Kind != kind) continue;

                progress = cardEvent.Progress(beat);
                return true;
            }

            progress = 0f;
            return false;
        }

        private static void Fill(UCanvas canvas, Color color, float fade = 1f)
        {
            if (!canvas) return;

            canvas.NoStroke();
            canvas.Fill(Alpha(color, fade));
        }

        private static Color Alpha(Color color, float alpha) => new(color.r, color.g, color.b, color.a * alpha);

        // Black or white, whichever reads on the given fill.
        private static Color OnColor(Color fill) =>
            fill.r * 0.299f + fill.g * 0.587f + fill.b * 0.114f > 0.6f ? Color.black : Color.white;

        private static Rect Inflate(Rect rect, float amount) =>
            new(rect.x - amount, rect.y - amount, rect.width + amount * 2f, rect.height + amount * 2f);

        private static Rect Lerp(Rect from, Rect to, float t) =>
            Rect.MinMaxRect(Mathf.Lerp(from.xMin, to.xMin, t), Mathf.Lerp(from.yMin, to.yMin, t),
                Mathf.Lerp(from.xMax, to.xMax, t), Mathf.Lerp(from.yMax, to.yMax, t));

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private readonly struct GridLayout
        {
            public GridLayout(float width, float height, int columns)
            {
                Width = width;
                Height = height;
                Columns = columns;
                HeaderHeight = Mathf.Max(height * 0.085f, 40f);
                Gap = width * 0.014f;
                CardWidth = (width - Gap * (columns + 1)) / columns;
                CardHeight = CardWidth * 1.5f;
            }

            public float Width { get; }
            public float Height { get; }
            public int Columns { get; }
            public float HeaderHeight { get; }
            public float Gap { get; }
            public float CardWidth { get; }
            public float CardHeight { get; }

            public float RowTop(double row) => HeaderHeight + Gap + (float)row * (CardHeight + Gap);

            public float ColumnLeft(int column) => Gap + column * (CardWidth + Gap);
        }
    }
}
