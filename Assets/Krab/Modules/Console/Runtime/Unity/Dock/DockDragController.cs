using Krab.Console.Core.Layout;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Dock
{
    /// <summary>
    /// Drags a panel by its header. Dropping on the upper/lower half of a panel inserts before/after it;
    /// dropping on the left/right edge of a column makes a new column there.
    /// </summary>
    internal sealed class DockDragController
    {
        private const float StartDistance = 5f;
        private const float EdgePixels = 36f;

        private readonly DockView _dock;
        private PanelView _source;
        private Vector2 _start;
        private bool _dragging;
        private VisualElement _ghost;
        private VisualElement _indicator;
        private DockDropTarget? _target;

        public DockDragController(DockView dock)
        {
            _dock = dock;
        }

        public void Attach(PanelView view)
        {
            view.Header.RegisterCallback<PointerDownEvent>(evt => OnPointerDown(view, evt));
            view.Header.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            view.Header.RegisterCallback<PointerUpEvent>(OnPointerUp);
            view.Header.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag(false));
        }

        private void OnPointerDown(PanelView view, PointerDownEvent evt)
        {
            if (evt.button != 0 || evt.target is Button) return;

            _source = view;
            _start = evt.position;
            _dragging = false;
            view.Header.CapturePointer(evt.pointerId);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_source == null || !_source.Header.HasPointerCapture(evt.pointerId)) return;

            Vector2 position = evt.position;
            if (!_dragging)
            {
                if (Vector2.Distance(position, _start) < StartDistance) return;

                BeginVisuals();
            }

            var overlay = Overlay();
            var local = overlay.WorldToLocal(position);
            _ghost.style.left = local.x + 12;
            _ghost.style.top = local.y + 8;

            _target = HitTest(position, out var worldRect);
            _indicator.style.display = _target.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_target.HasValue) return;

            var topLeft = overlay.WorldToLocal(worldRect.position);
            _indicator.style.left = topLeft.x;
            _indicator.style.top = topLeft.y;
            _indicator.style.width = worldRect.width;
            _indicator.style.height = worldRect.height;
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_source == null || !_source.Header.HasPointerCapture(evt.pointerId)) return;

            var header = _source.Header;
            EndDrag(true);
            header.ReleasePointer(evt.pointerId);
        }

        private void BeginVisuals()
        {
            _dragging = true;
            _source.AddToClassList("kc-panel--dragging");
            _ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            _ghost.AddToClassList("kc-drag-ghost");
            _ghost.Add(new Label(_source.Title) { pickingMode = PickingMode.Ignore });
            _indicator = new VisualElement { pickingMode = PickingMode.Ignore };
            _indicator.AddToClassList("kc-drop-indicator");
            _indicator.style.display = DisplayStyle.None;
            Overlay().Add(_indicator);
            Overlay().Add(_ghost);
        }

        private void EndDrag(bool apply)
        {
            if (_source == null) return;

            var source = _source;
            var target = _target;
            var wasDragging = _dragging;
            _source = null;
            _target = null;
            _dragging = false;
            source.RemoveFromClassList("kc-panel--dragging");
            _ghost?.RemoveFromHierarchy();
            _indicator?.RemoveFromHierarchy();
            _ghost = null;
            _indicator = null;

            if (apply && wasDragging && target.HasValue && _dock.Layout.Move(source.Id, target.Value))
            {
                _dock.NotifyLayoutChanged();
            }
        }

        private DockDropTarget? HitTest(Vector2 position, out Rect worldRect)
        {
            worldRect = default;
            var picked = _dock.panel?.Pick(position);
            VisualElement column = null;
            PanelView panel = null;
            var onEmpty = false;
            for (var element = picked; element != null && element != _dock; element = element.parent)
            {
                if (panel == null && element is PanelView view) panel = view;
                if (element.ClassListContains("kc-col__empty")) onEmpty = true;
                if (element.ClassListContains("kc-col") && element.userData is int)
                {
                    column = element;
                    break;
                }
            }

            if (column == null) return null;

            var columnIndex = (int)column.userData;
            var columnRect = column.worldBound;
            if (!_dock.IsNarrow)
            {
                var edge = Mathf.Min(EdgePixels, columnRect.width * 0.15f);
                if (position.x < columnRect.xMin + edge)
                {
                    worldRect = new Rect(columnRect.xMin, columnRect.yMin, edge, columnRect.height);
                    return DockDropTarget.NewColumn(columnIndex);
                }

                if (position.x > columnRect.xMax - edge)
                {
                    worldRect = new Rect(columnRect.xMax - edge, columnRect.yMin, edge, columnRect.height);
                    return DockDropTarget.NewColumn(columnIndex + 1);
                }
            }

            if (onEmpty)
            {
                worldRect = columnRect;
                return DockDropTarget.Insert(columnIndex, 0);
            }

            if (panel == null || panel == _source || !_dock.Layout.TryFind(panel.Id, out _, out var panelIndex)) return null;

            var panelRect = panel.worldBound;
            var before = position.y < panelRect.center.y;
            worldRect = new Rect(panelRect.xMin, before ? panelRect.yMin : panelRect.center.y, panelRect.width,
                panelRect.height * 0.5f);
            return DockDropTarget.Insert(columnIndex, before ? panelIndex : panelIndex + 1);
        }

        private VisualElement Overlay() => _dock.Overlay ?? _dock.panel.visualTree;
    }
}
