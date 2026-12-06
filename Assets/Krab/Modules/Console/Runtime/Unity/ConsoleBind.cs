using System.Runtime.CompilerServices;
using Krab.Console.Core.Parameters;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>
    /// Marks elements as things a controller can be bound to: a trigger id (buttons, cards, chips) or a parameter
    /// (knobs and faders mark themselves). A MIDI learn clicks an element and reads its mark with TryFind.
    /// </summary>
    public static class ConsoleBind
    {
        public const string BindableClass = "kc-bindable";
        public const string TriggerClass = "kc-bindable--trigger";
        public const string ParameterClass = "kc-bindable--parameter";

        private static readonly ConditionalWeakTable<VisualElement, object> Targets = new();

        public static T Trigger<T>(T element, string id) where T : VisualElement => Mark(element, id, TriggerClass);

        public static T Parameter<T>(T element, ConsoleParameter parameter) where T : VisualElement =>
            Mark(element, parameter, ParameterClass);

        public static void Clear(VisualElement element)
        {
            Targets.Remove(element);
            element.RemoveFromClassList(BindableClass);
            element.RemoveFromClassList(TriggerClass);
            element.RemoveFromClassList(ParameterClass);
        }

        /// <summary>The nearest marked element from <paramref name="element"/> up to the root.</summary>
        public static bool TryFind(VisualElement element, out VisualElement marked, out string triggerId,
            out ConsoleParameter parameter)
        {
            for (marked = element; marked != null; marked = marked.parent)
            {
                if (!Targets.TryGetValue(marked, out var target)) continue;

                triggerId = target as string;
                parameter = target as ConsoleParameter;
                return true;
            }

            triggerId = null;
            parameter = null;
            return false;
        }

        private static T Mark<T>(T element, object target, string kindClass) where T : VisualElement
        {
            Clear(element);
            Targets.AddOrUpdate(element, target);
            element.AddToClassList(BindableClass);
            element.AddToClassList(kindClass);
            return element;
        }
    }
}
