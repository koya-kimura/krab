using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>A dockable panel. ConsoleRoot calls CreateContent once, the first time the panel is shown.</summary>
    public interface IConsolePanel
    {
        /// <summary>Stable id used by saved layouts and presets. Must not contain '|', ';', ',' or ':'.</summary>
        public string Id { get; }

        public string Title { get; }

        public string Icon => "·";

        /// <summary>False for content that fills the panel itself, such as a preview.</summary>
        public bool Scrollable => true;

        public VisualElement CreateContent();
    }
}
