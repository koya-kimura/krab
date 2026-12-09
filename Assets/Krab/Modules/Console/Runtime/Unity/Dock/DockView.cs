using System;
using Krab.Console.Core.Layout;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Dock
{
    /// <summary>
    /// Shows a DockLayout as columns of PanelViews. Below NarrowWidth the columns stack into one scrolling list,
    /// with splitters hidden and panels at their natural height.
    /// </summary>
    public sealed class DockView : VisualElement
    {
        public const float NarrowWidth = 820f;

        // In the single-column list a panel has no share of the height to grow into; give it a fixed height.
        private const float NarrowPanelHeight = 240f;
        private const float NarrowMinHeight = 140f;
        private const float NarrowMaxHeight = 560f;

        private readonly Func<string, PanelView> _resolve;
        private readonly ScrollView _narrowScroll;
        private readonly DockDragController _drag;
        private DockLayout _layout = new();

        public DockView(Func<string, PanelView> resolve)
        {
            _resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));
            AddToClassList("kc-dock");
            _narrowScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            _narrowScroll.AddToClassList("kc-dock__scroll");
            _drag = new DockDragController(this);
            RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        }

        /// <summary>Raised after the user moved, resized, collapsed or closed a panel.</summary>
        public event Action LayoutChanged;

        public event Action<string> CloseRequested;

        public DockLayout Layout
        {
            get => _layout;
            set
            {
                _layout = value ?? new DockLayout();
                Rebuild();
            }
        }

        public bool IsNarrow { get; private set; }

        private bool ShouldBeNarrow(float width) => width < NarrowWidth && _layout != null && _layout.Columns.Count > 1;

        /// <summary>Where the drag ghost and drop indicator are drawn; defaults to the panel's root.</summary>
        public VisualElement Overlay { get; set; }

        public void Rebuild()
        {
            // A layout of one column has nothing to stack (e.g. a full-screen preview).
            if (layout.width > 0) IsNarrow = ShouldBeNarrow(layout.width);
            Clear();
            _narrowScroll.Clear();
            EnableInClassList("kc-dock--narrow", IsNarrow);
            var host = IsNarrow ? _narrowScroll.contentContainer : this;
            if (IsNarrow) Add(_narrowScroll);

            for (var columnIndex = 0; columnIndex < _layout.Columns.Count; columnIndex++)
            {
                if (columnIndex > 0 && !IsNarrow) host.Add(DockSplitter.BetweenColumns(this, columnIndex - 1, columnIndex));
                host.Add(CreateColumn(columnIndex));
            }
        }

        internal void NotifyLayoutChanged()
        {
            Rebuild();
            LayoutChanged?.Invoke();
        }

        internal PanelView Resolve(string id) => _resolve(id);

        private VisualElement CreateColumn(int columnIndex)
        {
            var column = _layout.Columns[columnIndex];
            var element = new VisualElement { userData = columnIndex };
            element.AddToClassList("kc-col");
            element.style.flexGrow = IsNarrow ? 0 : (float)column.Weight;

            var previous = -1;
            for (var panelIndex = 0; panelIndex < column.Panels.Count; panelIndex++)
            {
                var panel = column.Panels[panelIndex];
                var view = _resolve(panel.Id);
                if (view == null) continue;

                if (previous >= 0 && !IsNarrow) element.Add(DockSplitter.BetweenPanels(this, columnIndex, previous, panelIndex));
                Attach(view);
                view.SetCollapsed(panel.Collapsed);
                view.style.flexGrow = IsNarrow || panel.Collapsed ? 0 : (float)panel.Weight;
                view.style.height = IsNarrow && !panel.Collapsed
                    ? Mathf.Clamp((float)panel.Weight * NarrowPanelHeight, NarrowMinHeight, NarrowMaxHeight)
                    : new StyleLength(StyleKeyword.Null);
                view.EnsureContent();
                element.Add(view);
                previous = panelIndex;
            }

            if (previous < 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("kc-col__empty");
                empty.Add(new Label("Drop a panel here"));
                element.Add(empty);
            }

            return element;
        }

        private void Attach(PanelView view)
        {
            // Views outlive rebuilds; hook them up once.
            if (view.userData == this) return;

            view.userData = this;
            _drag.Attach(view);
            view.CollapseRequested += OnCollapseRequested;
            view.CloseRequested += OnCloseRequested;
        }

        private void OnCollapseRequested(PanelView view)
        {
            if (_layout.ToggleCollapsed(view.Id)) NotifyLayoutChanged();
        }

        private void OnCloseRequested(PanelView view)
        {
            if (!_layout.Remove(view.Id)) return;

            view.RemoveFromHierarchy();
            NotifyLayoutChanged();
            CloseRequested?.Invoke(view.Id);
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            var narrow = evt.newRect.width > 0 && ShouldBeNarrow(evt.newRect.width);
            if (narrow == IsNarrow) return;

            IsNarrow = narrow;
            // Rebuilding inside a layout pass is not allowed; defer to the next frame.
            schedule.Execute(Rebuild);
        }
    }
}
