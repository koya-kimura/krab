using UnityEngine.UIElements;

namespace Krab.Common.Views
{
    /// <summary>
    /// A component whose settings appear in a settings window (<see cref="UiBuilder"/>) or another view of the scene's
    /// settings. The controls come from <see cref="ISettingsUi"/>, so the component does not depend on how they look.
    /// </summary>
    public interface ISettingsTarget
    {
        public string SettingsTitle { get; }

        public VisualElement CreateSettings(ISettingsUi ui);
    }
}
