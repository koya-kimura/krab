using UnityEngine.UIElements;

namespace Krab.Common.Views
{
    /// <summary>A floating window made by <see cref="ISettingsUi.Window"/>.</summary>
    public interface ISettingsWindow
    {
        public bool IsOpen { get; }

        /// <summary>Shows the window beside anchor, which must be shown; already open, it comes to the front.</summary>
        public void Open(VisualElement anchor);

        public void Close();
    }
}
