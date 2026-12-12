using Krab.Console.Core.Parameters;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A horizontal or vertical slider bound to a ConsoleParameter. Click or drag to set; double-click to reset;
    /// right-click for its range (<see cref="RangePopup"/>, kept by <see cref="ParameterRanges"/>).
    /// </summary>
    public sealed class Fader : VisualElement
    {
        private readonly VisualElement _fill;
        private readonly VisualElement _thumb;
        private readonly bool _vertical;

        public Fader(ConsoleParameter parameter, bool vertical = false, ConsoleAccent accent = ConsoleAccent.Accent)
        {
            Parameter = parameter;
            ParameterRanges.Apply(parameter);
            _vertical = vertical;
            AddToClassList("kc-fader");
            if (vertical) AddToClassList("kc-fader--vertical");

            var color = ConsolePalette.Get(accent);
            var track = new VisualElement();
            track.AddToClassList("kc-fader__track");
            _fill = new VisualElement();
            _fill.AddToClassList("kc-fader__fill");
            _fill.style.backgroundColor = color;
            _thumb = new VisualElement();
            _thumb.AddToClassList("kc-fader__thumb");
            _thumb.style.backgroundColor = color;
            _thumb.pickingMode = PickingMode.Ignore;
            track.Add(_fill);
            Add(track);
            Add(_thumb);

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<ClickEvent>(OnClick);
            ParameterBinding.Bind(this, parameter, (_, _) => Refresh());
            ConsoleBind.Parameter(this, parameter);
            Refresh();
        }

        public ConsoleParameter Parameter { get; }

        private void Refresh()
        {
            var percent = (float)Parameter.Normalized * 100f;
            if (_vertical)
            {
                _fill.style.height = Length.Percent(percent);
                _thumb.style.bottom = Length.Percent(percent);
                _thumb.style.left = Length.Percent(50);
                _thumb.style.marginLeft = -8;
                _thumb.style.marginBottom = -4;
            }
            else
            {
                _fill.style.width = Length.Percent(percent);
                _thumb.style.left = Length.Percent(percent);
                _thumb.style.top = Length.Percent(50);
                _thumb.style.marginLeft = -6;
                _thumb.style.marginTop = -6;
            }
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button == 1)
            {
                RangePopup.Show(this, Parameter);
                evt.StopPropagation();
                return;
            }

            if (evt.button != 0) return;

            this.CapturePointer(evt.pointerId);
            SetFromPointer(evt.position);
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (this.HasPointerCapture(evt.pointerId)) SetFromPointer(evt.position);
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (this.HasPointerCapture(evt.pointerId)) this.ReleasePointer(evt.pointerId);
        }

        private void OnClick(ClickEvent evt)
        {
            if (evt.clickCount == 2) Parameter.Reset(ParameterSource.Ui);
        }

        private void SetFromPointer(Vector2 worldPosition)
        {
            var local = this.WorldToLocal(worldPosition);
            var size = layout.size;
            var position = _vertical
                ? 1f - local.y / Mathf.Max(1f, size.y)
                : local.x / Mathf.Max(1f, size.x);
            Parameter.SetNormalized(position, ParameterSource.Ui);
        }
    }
}
