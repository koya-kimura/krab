using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A small on/off chip with a colour mark, e.g. for cut-out IDs or layer tags.</summary>
    public sealed class ToggleChip : VisualElement
    {
        private readonly Color _color;
        private bool _value;

        public ToggleChip(string label, Color color, string trailing = null, bool value = false)
        {
            _color = color;
            AddToClassList("kc-chip");

            var mark = new VisualElement();
            mark.AddToClassList("kc-chip__mark");
            mark.style.backgroundColor = color;
            var text = new Label(label);
            text.AddToClassList("kc-chip__label");
            Add(mark);
            Add(text);
            if (!string.IsNullOrEmpty(trailing))
            {
                var number = new Label(trailing);
                number.AddToClassList("kc-chip__number");
                Add(number);
            }

            RegisterCallback<ClickEvent>(_ => SetValue(!_value, true));
            SetValue(value, false);
        }

        public event Action<ToggleChip, bool> ValueChanged;

        public bool Value
        {
            get => _value;
            set => SetValue(value, true);
        }

        public void SetValueWithoutNotify(bool value) => SetValue(value, false);

        private void SetValue(bool value, bool notify)
        {
            var changed = value != _value;
            _value = value;
            style.backgroundColor = value ? ConsolePalette.Tint(_color) : new StyleColor(StyleKeyword.Null);
            var border = value ? new StyleColor(_color) : new StyleColor(StyleKeyword.Null);
            style.borderTopColor = border;
            style.borderBottomColor = border;
            style.borderLeftColor = border;
            style.borderRightColor = border;
            if (notify && changed) ValueChanged?.Invoke(this, value);
        }
    }
}
