using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    /// <summary>A component whose settings appear in the show console's Settings panel.</summary>
    public interface IShowSettings
    {
        public string SettingsTitle { get; }

        public VisualElement CreateSettings(SettingsUi ui);
    }
}
