using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Krab.Common.Views
{
    /// <summary>
    /// One place in the settings window that <see cref="UiBuilder"/> hands to an <see cref="ISettingsUiProvider"/>:
    /// a heading or category (with <see cref="Children"/>, in order), or a target whose settings
    /// <see cref="Create"/> builds. How they are shown (sections, tabs, folds, separate windows) is the provider's.
    /// </summary>
    public sealed class SettingsNode
    {
        private static readonly IReadOnlyList<SettingsNode> NoChildren = Array.Empty<SettingsNode>();

        private SettingsNode(string name, IReadOnlyList<SettingsNode> children, Func<ISettingsUi, VisualElement> create)
        {
            Name = name;
            Children = children;
            Create = create;
        }

        public string Name { get; }

        public IReadOnlyList<SettingsNode> Children { get; }

        /// <summary>Builds a target's settings; null for a heading or category.</summary>
        public Func<ISettingsUi, VisualElement> Create { get; }

        public bool IsTarget => Create != null;

        public static SettingsNode Group(string name, IReadOnlyList<SettingsNode> children) =>
            new(name, children ?? NoChildren, null);

        public static SettingsNode Target(string name, Func<ISettingsUi, VisualElement> create) =>
            new(name, NoChildren, create ?? throw new ArgumentNullException(nameof(create)));
    }
}
