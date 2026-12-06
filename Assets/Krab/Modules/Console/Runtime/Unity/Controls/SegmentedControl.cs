using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A row of mutually exclusive buttons. Value may be null when nothing is selected.</summary>
    public sealed class SegmentedControl : VisualElement
    {
        private const string OnClass = "kc-segmented__item--on";

        private readonly Dictionary<string, Button> _buttons = new();

        public SegmentedControl(IEnumerable<(string Value, string Label)> items, string value = null, bool fullWidth = false)
        {
            AddToClassList("kc-segmented");
            if (fullWidth) AddToClassList("kc-segmented--full");

            foreach (var (itemValue, label) in items)
            {
                var button = new Button(() => Select(itemValue)) { text = label };
                _buttons.Add(itemValue, button);
                Add(button);
            }

            _buttons.Values.LastOrDefault()?.AddToClassList("kc-segmented__item--last");
            SetValueWithoutNotify(value ?? _buttons.Keys.FirstOrDefault());
        }

        public event Action<string> ValueChanged;

        public string Value { get; private set; }

        public void SetValueWithoutNotify(string value)
        {
            Value = value != null && _buttons.ContainsKey(value) ? value : null;
            foreach (var (key, button) in _buttons) button.EnableInClassList(OnClass, key == Value);
        }

        private void Select(string value)
        {
            if (value == Value) return;

            SetValueWithoutNotify(value);
            ValueChanged?.Invoke(value);
        }
    }
}
