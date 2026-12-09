using System;

namespace Krab.Common.Views
{
    /// <summary>
    /// Where a <see cref="ISettingsTarget"/> appears in the <see cref="UiBuilder"/> window: "/" separated, the first
    /// part a heading and the rest nested folds. Smaller orders come first; equal orders sort by title.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true)]
    public sealed class SettingsCategoryAttribute : Attribute
    {
        public string Path { get; }
        public int Order { get; }

        public SettingsCategoryAttribute(string path, int order = 0)
        {
            Path = path;
            Order = order;
        }
    }
}
