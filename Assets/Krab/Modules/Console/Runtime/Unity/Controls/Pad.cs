using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>One drum pad. Fires on pointer down (not on release) so it feels like the hardware.</summary>
    public sealed class Pad : VisualElement
    {
        public const string EmptyLabel = "未割り当て";

        private const long FlashMilliseconds = 90;

        private readonly Label _note;
        private readonly Label _label;
        private readonly VisualElement _bar;
        private Color _color = ConsolePalette.Faint;
        private bool _latched;

        public Pad(int index)
        {
            Index = index;
            AddToClassList("kc-pad");

            var top = new VisualElement();
            top.AddToClassList("kc-pad__top");
            var number = new Label((index + 1).ToString());
            number.AddToClassList("kc-pad__number");
            _note = new Label();
            _note.AddToClassList("kc-pad__note");
            top.Add(number);
            top.Add(_note);
            _label = new Label();
            _label.AddToClassList("kc-pad__label");
            _bar = new VisualElement();
            _bar.AddToClassList("kc-pad__bar");
            _bar.pickingMode = PickingMode.Ignore;
            Add(top);
            Add(_label);
            Add(_bar);

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            SetAssignment(null, null);
        }

        public event Action<Pad> Pressed;

        /// <summary>Right-click, with the pointer position in world space.</summary>
        public event Action<Pad, Vector2> ContextRequested;

        public int Index { get; }
        public bool IsEditing => InlineEdit.IsEditing(_label);

        /// <summary>Label null or empty shows the pad as unassigned. Note is shown in the corner when given.</summary>
        public void SetAssignment(string label, Color? color, int? note = null)
        {
            var empty = string.IsNullOrEmpty(label);
            _label.text = empty ? EmptyLabel : label;
            EnableInClassList("kc-pad--empty", empty);
            _color = color ?? ConsolePalette.Faint;
            _bar.style.backgroundColor = _color;
            _note.text = note.HasValue ? note.Value.ToString() : string.Empty;
            SetLatched(_latched);
        }

        public void Flash()
        {
            AddToClassList("kc-pad--hit");
            style.backgroundColor = _color;
            schedule.Execute(() =>
            {
                RemoveFromClassList("kc-pad--hit");
                style.backgroundColor = StyleKeyword.Null;
            }).StartingIn(FlashMilliseconds);
        }

        /// <summary>Outlines the pad in its colour, for toggles that stay on.</summary>
        public void SetLatched(bool latched)
        {
            _latched = latched;
            EnableInClassList("kc-pad--latched", latched);
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor =
                latched ? new StyleColor(_color) : new StyleColor(StyleKeyword.Null);
        }

        /// <summary>Replaces the label with a text field (see InlineEdit).</summary>
        public void BeginEdit(string text, Action<string> commit) => InlineEdit.Begin(_label, text, commit);

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button == 1)
            {
                ContextRequested?.Invoke(this, evt.position);
                evt.StopPropagation();
                return;
            }

            if (evt.button != 0 || IsEditing) return;

            Pressed?.Invoke(this);
            evt.StopPropagation();
        }
    }
}
