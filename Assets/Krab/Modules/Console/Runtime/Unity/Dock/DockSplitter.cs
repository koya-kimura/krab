using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Dock
{
    /// <summary>The gap between two columns or two panels; dragging it moves weight from one side to the other.</summary>
    internal sealed class DockSplitter : VisualElement
    {
        private const float MinColumnPixels = 220f;
        private const float MinPanelPixels = 60f;

        private readonly DockView _dock;
        private readonly bool _betweenColumns;
        private readonly int _column;
        private readonly int _first;
        private readonly int _second;
        private VisualElement _firstElement;
        private VisualElement _secondElement;
        private float _startPointer;
        private float _startSize;
        private float _totalSize;

        private DockSplitter(DockView dock, bool betweenColumns, int column, int first, int second)
        {
            _dock = dock;
            _betweenColumns = betweenColumns;
            _column = column;
            _first = first;
            _second = second;
            AddToClassList("kc-splitter");
            AddToClassList(betweenColumns ? "kc-splitter--v" : "kc-splitter--h");

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
        }

        public static DockSplitter BetweenColumns(DockView dock, int left, int right) => new(dock, true, -1, left, right);

        public static DockSplitter BetweenPanels(DockView dock, int column, int upper, int lower) =>
            new(dock, false, column, upper, lower);

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || parent == null) return;

            var index = parent.IndexOf(this);
            if (index <= 0 || index >= parent.childCount - 1) return;

            _firstElement = parent[index - 1];
            _secondElement = parent[index + 1];
            _startPointer = Axis(evt.position);
            _startSize = Size(_firstElement);
            _totalSize = _startSize + Size(_secondElement);
            this.CapturePointer(evt.pointerId);
            AddToClassList("kc-splitter--drag");
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!this.HasPointerCapture(evt.pointerId) || _totalSize <= 0) return;

            var minimum = Mathf.Min((_betweenColumns ? MinColumnPixels : MinPanelPixels) / _totalSize, 0.5f);
            var share = Mathf.Clamp((_startSize + Axis(evt.position) - _startPointer) / _totalSize, minimum, 1f - minimum);
            var layout = _dock.Layout;
            double firstWeight;
            double secondWeight;
            if (_betweenColumns)
            {
                layout.ResizeColumns(_first, _second, share);
                firstWeight = layout.Columns[_first].Weight;
                secondWeight = layout.Columns[_second].Weight;
            }
            else
            {
                layout.ResizePanels(_column, _first, _second, share);
                firstWeight = layout.Columns[_column].Panels[_first].Weight;
                secondWeight = layout.Columns[_column].Panels[_second].Weight;
            }

            // Restyle only the two neighbours while dragging; the full rebuild waits for release.
            _firstElement.style.flexGrow = (float)firstWeight;
            _secondElement.style.flexGrow = (float)secondWeight;
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (!this.HasPointerCapture(evt.pointerId)) return;

            this.ReleasePointer(evt.pointerId);
            RemoveFromClassList("kc-splitter--drag");
            _dock.NotifyLayoutChanged();
        }

        private float Axis(Vector2 position) => _betweenColumns ? position.x : position.y;

        private float Size(VisualElement element) =>
            _betweenColumns ? element.layout.width : element.layout.height;
    }
}
