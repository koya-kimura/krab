using System;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Dock
{
    /// <summary>The frame of one panel: a draggable header with collapse/close tools, and the panel content.</summary>
    public sealed class PanelView : VisualElement
    {
        private readonly IConsolePanel _panel;
        private readonly VisualElement _body;
        private bool _contentCreated;

        public PanelView(IConsolePanel panel)
        {
            _panel = panel ?? throw new ArgumentNullException(nameof(panel));
            AddToClassList("kc-panel");

            Header = new VisualElement();
            Header.AddToClassList("kc-panel__head");
            var icon = new Label(panel.Icon);
            icon.AddToClassList("kc-panel__icon");
            var title = new Label(panel.Title?.ToUpperInvariant());
            title.AddToClassList("kc-panel__title");
            Header.Add(icon);
            Header.Add(title);
            Header.Add(CreateTool("▾", "Collapse", () => CollapseRequested?.Invoke(this)));
            Header.Add(CreateTool("×", "Close", () => CloseRequested?.Invoke(this)));
            Header.RegisterCallback<ClickEvent>(OnHeaderClick);
            Add(Header);

            _body = new VisualElement();
            _body.AddToClassList("kc-panel__body");
            Add(_body);
        }

        public event Action<PanelView> CollapseRequested;
        public event Action<PanelView> CloseRequested;

        public string Id => _panel.Id;
        public string Title => _panel.Title;
        public VisualElement Header { get; }
        public bool Collapsed { get; private set; }

        public void SetCollapsed(bool collapsed)
        {
            Collapsed = collapsed;
            EnableInClassList("kc-panel--collapsed", collapsed);
        }

        /// <summary>Creates the content the first time the panel is shown, so hidden panels cost nothing.</summary>
        public void EnsureContent()
        {
            if (_contentCreated) return;

            _contentCreated = true;
            var content = _panel.CreateContent();
            if (content == null) return;

            if (_panel.Scrollable)
            {
                var scroll = new ScrollView(ScrollViewMode.Vertical)
                {
                    horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                    verticalScrollerVisibility = ScrollerVisibility.Hidden,
                };
                scroll.AddToClassList("kc-panel__scroll");
                scroll.Add(content);
                _body.Add(scroll);
            }
            else
            {
                var holder = new VisualElement();
                holder.AddToClassList("kc-panel__content");
                holder.Add(content);
                content.style.flexGrow = 1;
                _body.Add(holder);
            }
        }

        private void OnHeaderClick(ClickEvent evt)
        {
            if (evt.clickCount == 2 && !(evt.target is Button)) CollapseRequested?.Invoke(this);
        }

        private static Button CreateTool(string text, string tooltip, Action onClick)
        {
            var button = new Button(onClick) { text = text, tooltip = tooltip };
            button.AddToClassList("kc-panel__tool");
            return button;
        }
    }
}
