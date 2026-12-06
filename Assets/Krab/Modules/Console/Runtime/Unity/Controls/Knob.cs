using Krab.Console.Core.Parameters;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A rotary control bound to a ConsoleParameter. Drag up/down (Shift for fine), scroll, or double-click to reset.
    /// </summary>
    public sealed class Knob : VisualElement
    {
        private const float StartDegrees = 135f;
        private const float SweepDegrees = 270f;
        private const float PixelsPerTurn = 150f;
        private const float FinePixelsPerTurn = 600f;

        private readonly VisualElement _dial;
        private readonly Label _value;
        private readonly Label _name;
        private readonly Color _color;
        private float _dragStartY;
        private double _dragStartValue;

        public Knob(ConsoleParameter parameter, string label = null, ConsoleAccent accent = ConsoleAccent.Accent)
        {
            Parameter = parameter;
            _color = ConsolePalette.Get(accent);
            AddToClassList("kc-knob");

            _dial = new VisualElement();
            _dial.AddToClassList("kc-knob__dial");
            _dial.generateVisualContent += OnGenerateVisualContent;
            _value = new Label();
            _value.AddToClassList("kc-knob__value");
            _value.style.color = _color;
            _name = new Label(label ?? parameter.Label);
            _name.AddToClassList("kc-knob__label");
            Add(_dial);
            Add(_value);
            Add(_name);

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<WheelEvent>(OnWheel);
            RegisterCallback<ClickEvent>(OnClick);
            ParameterBinding.Bind(this, parameter, (_, _) => Refresh());
            ConsoleBind.Parameter(this, parameter);
            Refresh();
        }

        public ConsoleParameter Parameter { get; }

        /// <summary>Replaces the name under the knob with a text field (see InlineEdit).</summary>
        public void BeginRename(string text, System.Action<string> commit) => InlineEdit.Begin(_name, text, commit);

        private void Refresh()
        {
            _value.text = Parameter.FormattedValue;
            _dial.MarkDirtyRepaint();
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0) return;

            _dragStartY = evt.position.y;
            _dragStartValue = Parameter.Normalized;
            this.CapturePointer(evt.pointerId);
            AddToClassList("kc-knob--touched");
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (!this.HasPointerCapture(evt.pointerId)) return;

            var pixels = evt.shiftKey ? FinePixelsPerTurn : PixelsPerTurn;
            Parameter.SetNormalized(_dragStartValue + (_dragStartY - evt.position.y) / pixels, ParameterSource.Ui);
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (this.HasPointerCapture(evt.pointerId)) this.ReleasePointer(evt.pointerId);
        }

        private void OnWheel(WheelEvent evt)
        {
            Parameter.SetNormalized(Parameter.Normalized - evt.delta.y / 100f, ParameterSource.Ui);
            evt.StopPropagation();
        }

        private void OnClick(ClickEvent evt)
        {
            if (evt.clickCount == 2) Parameter.Reset(ParameterSource.Ui);
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            var rect = _dial.contentRect;
            var center = rect.center;
            var radius = Mathf.Min(rect.width, rect.height) * 0.5f - 4f;
            if (radius <= 0) return;

            var painter = context.painter2D;
            painter.lineWidth = 4f;
            painter.lineCap = LineCap.Round;
            Stroke(painter, center, radius, StartDegrees + SweepDegrees, ConsolePalette.Panel3);

            var position = (float)Parameter.Normalized;
            var end = StartDegrees + SweepDegrees * position;
            if (position > 0.002f) Stroke(painter, center, radius, end, _color);

            var radians = end * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            painter.lineWidth = 2f;
            painter.strokeColor = ConsolePalette.Foreground;
            painter.BeginPath();
            painter.MoveTo(center + direction * 3f);
            painter.LineTo(center + direction * (radius - 5f));
            painter.Stroke();
        }

        private static void Stroke(Painter2D painter, Vector2 center, float radius, float endDegrees, Color color)
        {
            painter.strokeColor = color;
            painter.BeginPath();
            painter.Arc(center, radius, Angle.Degrees(StartDegrees), Angle.Degrees(endDegrees % 360f));
            painter.Stroke();
        }
    }
}
