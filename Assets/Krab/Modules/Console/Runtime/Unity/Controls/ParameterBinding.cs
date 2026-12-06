using System;
using Krab.Console.Core.Parameters;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>Subscribes an element to a parameter only while it is attached to a panel, so removed controls do not leak.</summary>
    internal static class ParameterBinding
    {
        public static void Bind(VisualElement element, ConsoleParameter parameter, Action<ConsoleParameter, ParameterSource> onChanged)
        {
            element.RegisterCallback<AttachToPanelEvent>(_ => parameter.Changed += onChanged);
            element.RegisterCallback<DetachFromPanelEvent>(_ => parameter.Changed -= onChanged);
        }
    }
}
