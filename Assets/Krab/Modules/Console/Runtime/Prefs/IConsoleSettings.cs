using UnityEngine.UIElements;

namespace Krab.Console.Prefs
{
    /// <summary>A component whose settings appear in the show console's Settings panel.</summary>
    public interface IConsoleSettings
    {
        public string SettingsTitle { get; }

        public VisualElement CreateSettings(ConsoleSettingsUi ui);
    }
}
