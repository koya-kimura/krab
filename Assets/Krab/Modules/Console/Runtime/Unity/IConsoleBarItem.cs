using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>An element in the title bar or status bar, such as BPM, a timer or a device status.</summary>
    public interface IConsoleBarItem
    {
        public ConsoleBarSlot Slot { get; }

        /// <summary>Lower comes first within the slot.</summary>
        public int Order => 0;

        public VisualElement CreateElement();
    }
}
