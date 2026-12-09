using UnityEngine.UIElements;

namespace Krab.Common.Views
{
    /// <summary>
    /// What a <see cref="UiBuilder"/> draws with: a component on the same GameObject (the Console module's settings
    /// window prefab provides one), so Common does not depend on a UI library.
    /// </summary>
    public interface ISettingsUiProvider
    {
        public ISettingsUi CreateUi();

        /// <summary>The window around the settings: styled, scrolling, with the title on top.</summary>
        public VisualElement CreateWindow(VisualElement root, string title, VisualElement body);
    }
}
