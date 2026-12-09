using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Krab.Common.Views
{
    /// <summary>
    /// What a <see cref="UiBuilder"/> draws with: a component on the same GameObject (the RosettaSettingsWindow and
    /// Console SettingsWindow prefabs each provide one), so Common does not depend on a UI library.
    /// </summary>
    public interface ISettingsUiProvider
    {
        /// <summary>
        /// The settings window: headings in order, each with categories and targets, and a Save button that calls save.
        /// The result goes into root.
        /// </summary>
        public VisualElement CreateWindow(VisualElement root, string title, IReadOnlyList<SettingsNode> headings,
            Action save);
    }
}
