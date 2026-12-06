using System;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>A bar item defined inline.</summary>
    public sealed class ConsoleBarItem : IConsoleBarItem
    {
        private readonly Func<VisualElement> _createElement;

        public ConsoleBarItem(ConsoleBarSlot slot, Func<VisualElement> createElement, int order = 0)
        {
            Slot = slot;
            Order = order;
            _createElement = createElement ?? throw new ArgumentNullException(nameof(createElement));
        }

        public ConsoleBarSlot Slot { get; }
        public int Order { get; }

        public VisualElement CreateElement() => _createElement();
    }
}
