using System;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>A panel defined inline, for code that builds several panels without a class per panel.</summary>
    public sealed class ConsolePanel : IConsolePanel
    {
        private readonly Func<VisualElement> _createContent;

        public ConsolePanel(string id, string title, Func<VisualElement> createContent, string icon = "·",
            bool scrollable = true)
        {
            Id = id;
            Title = title;
            Icon = icon;
            Scrollable = scrollable;
            _createContent = createContent ?? throw new ArgumentNullException(nameof(createContent));
        }

        public string Id { get; }
        public string Title { get; }
        public string Icon { get; }
        public bool Scrollable { get; }

        public VisualElement CreateContent() => _createContent();
    }
}
