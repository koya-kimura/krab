using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A grid of pads numbered like MPD/APC hardware: index 0 is bottom-left, counting right then up.</summary>
    public sealed class PadGrid : VisualElement
    {
        private const float MinHeight = 160f;
        private const float MaxHeight = 440f;

        private readonly List<Pad> _pads = new();

        public PadGrid(int columns = 4, int rows = 4)
        {
            if (columns <= 0) throw new ArgumentOutOfRangeException(nameof(columns));
            if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows));

            Columns = columns;
            Rows = rows;
            AddToClassList("kc-pad-grid");

            for (var index = 0; index < columns * rows; index++)
            {
                var pad = new Pad(index);
                pad.Pressed += OnPadPressed;
                pad.ContextRequested += (target, position) => PadContextRequested?.Invoke(target.Index, position);
                _pads.Add(pad);
            }

            for (var row = rows - 1; row >= 0; row--)
            {
                var line = new VisualElement();
                line.AddToClassList("kc-pad-grid__row");
                for (var column = 0; column < columns; column++) line.Add(_pads[row * columns + column]);
                Add(line);
            }

            RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        }

        public event Action<int> PadPressed;
        public event Action<int, Vector2> PadContextRequested;

        public int Columns { get; }
        public int Rows { get; }
        public int Count => _pads.Count;
        public IReadOnlyList<Pad> Pads => _pads;

        public new Pad this[int index] => _pads[index];

        private void OnPadPressed(Pad pad) => PadPressed?.Invoke(pad.Index);

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // Keep pads roughly square: inside a scrolling panel there is no height to grow into.
            var height = Mathf.Clamp(evt.newRect.width * Rows / Columns * 0.8f, MinHeight, MaxHeight);
            if (Mathf.Abs(resolvedStyle.height - height) > 1f) style.height = height;
        }
    }
}
