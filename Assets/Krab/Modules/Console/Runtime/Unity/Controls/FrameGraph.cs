using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A line of recent frame times (ms) from a ring buffer, oldest on the left, with guides at 60 and 30 fps.
    /// The scale grows to the slowest frame shown, at least 40 ms.
    /// </summary>
    public sealed class FrameGraph : VisualElement
    {
        private const float MinScaleMs = 40f;
        private const float Height = 56f;
        private static readonly float[] GuidesMs = { 1000f / 60f, 1000f / 30f };

        private readonly float[] _samples;
        private int _head;
        private int _count;

        public FrameGraph(float[] samples)
        {
            _samples = samples;
            AddToClassList("kc-frame-graph");
            style.height = Height;
            style.backgroundColor = ConsolePalette.Panel3;
            style.borderTopLeftRadius = 4f;
            style.borderTopRightRadius = 4f;
            style.borderBottomLeftRadius = 4f;
            style.borderBottomRightRadius = 4f;
            generateVisualContent += Draw;
        }

        /// <summary>head is the next slot to write; count how many slots hold samples.</summary>
        public void SetHead(int head, int count)
        {
            _head = head;
            _count = count;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width <= 0f || _count < 2) return;

            var length = _samples.Length;
            var scale = MinScaleMs;
            for (var index = 0; index < _count; index++) scale = Mathf.Max(scale, _samples[index] * 1.1f);

            var painter = context.painter2D;
            painter.lineWidth = 1f;
            painter.strokeColor = ConsolePalette.Faint;
            foreach (var guide in GuidesMs)
            {
                var y = rect.height * (1f - guide / scale);
                painter.BeginPath();
                painter.MoveTo(new Vector2(0f, y));
                painter.LineTo(new Vector2(rect.width, y));
                painter.Stroke();
            }

            painter.strokeColor = ConsolePalette.Accent;
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            var step = rect.width / (length - 1);
            var start = length - _count;
            for (var index = 0; index < _count; index++)
            {
                var sample = _samples[(_head - _count + index + length) % length];
                var point = new Vector2((start + index) * step, rect.height * (1f - Mathf.Clamp01(sample / scale)));
                if (index == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }

            painter.Stroke();
        }
    }
}
