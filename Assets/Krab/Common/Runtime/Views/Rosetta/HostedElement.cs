using RosettaUI;
using RosettaUI.UIToolkit;
using RosettaUI.UIToolkit.Builder;
using UnityEngine.UIElements;

namespace Krab.Common.Views.Rosetta
{
    /// <summary>
    /// A UI Toolkit element that is already built (a control of <see cref="RosettaSettingsUi"/> or one made by hand)
    /// placed inside a RosettaUI group such as a column, fold or window.
    /// </summary>
    internal sealed class HostedElement : Element
    {
        private static bool _registered;

        public HostedElement(VisualElement content)
        {
            Content = content;
        }

        public VisualElement Content { get; }

        /// <summary>Teaches RosettaUI's builder to show a HostedElement; safe to call more than once.</summary>
        public static void Register()
        {
            if (_registered) return;

            _registered = true;
            UIToolkitBuilder.Instance.RegisterBuildBindFunc(typeof(HostedElement),
                new BuildBindFunc<WrapElement>(null, Bind));
        }

        private static bool Bind(Element element, VisualElement visualElement)
        {
            if (element is not HostedElement hosted || visualElement is not WrapElement wrap) return false;

            wrap.Clear();
            if (hosted.Content != null) wrap.Add(hosted.Content);
            return true;
        }
    }
}
