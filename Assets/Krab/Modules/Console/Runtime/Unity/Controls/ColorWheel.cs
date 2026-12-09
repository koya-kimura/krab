using System;
using Krab.Console.Core.Parameters;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A hue and saturation wheel (hue round it, saturation out from the middle) with a value fader under it. Click or
    /// drag on the wheel to pick; the color keeps its alpha.
    /// </summary>
    public sealed class ColorWheel : VisualElement
    {
        private const int TextureSize = 128;
        private const float WheelSize = 160f;
        private const float MarkerSize = 10f;

        private static Texture2D _disc;

        private readonly VisualElement _wheel;
        private readonly VisualElement _marker;
        private readonly ConsoleParameter _value;
        private float _hue;
        private float _saturation;
        private float _alpha = 1f;
        private bool _dragging;

        public ColorWheel(string id, Color color)
        {
            AddToClassList("kc-stack");
            _wheel = new VisualElement();
            _wheel.style.width = WheelSize;
            _wheel.style.height = WheelSize;
            _wheel.style.backgroundImage = Disc();
            _marker = new VisualElement { pickingMode = PickingMode.Ignore };
            _marker.style.position = Position.Absolute;
            _marker.style.width = MarkerSize;
            _marker.style.height = MarkerSize;
            SetBorder(_marker, Color.white, 2f);
            _wheel.Add(_marker);
            Add(_wheel);

            _value = new ConsoleParameter(id + " Value", "V", 0, 1, 1);
            _value.Changed += (_, source) =>
            {
                if (source != ParameterSource.Code) Changed?.Invoke(Value);
            };
            Add(ConsoleUi.Field("明るさ", new Fader(_value)));

            _wheel.RegisterCallback<PointerDownEvent>(evt =>
            {
                _dragging = true;
                _wheel.CapturePointer(evt.pointerId);
                Pick(evt.localPosition);
            });
            _wheel.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_dragging) Pick(evt.localPosition);
            });
            _wheel.RegisterCallback<PointerUpEvent>(evt =>
            {
                _dragging = false;
                _wheel.ReleasePointer(evt.pointerId);
            });

            SetValueWithoutNotify(color);
        }

        /// <summary>Raised when the user picks a color.</summary>
        public event Action<Color> Changed;

        public Color Value
        {
            get
            {
                var color = Color.HSVToRGB(_hue, _saturation, (float)_value.Value);
                color.a = _alpha;
                return color;
            }
        }

        public void SetValueWithoutNotify(Color color)
        {
            Color.RGBToHSV(color, out var h, out var s, out var v);
            _hue = h;
            _saturation = s;
            _alpha = color.a;
            _value.SetValue(v, ParameterSource.Code);
            PlaceMarker();
        }

        private void Pick(Vector2 local)
        {
            var half = WheelSize * 0.5f;
            var offset = new Vector2(local.x - half, half - local.y) / half;
            _saturation = Mathf.Clamp01(offset.magnitude);
            _hue = Mathf.Repeat(Mathf.Atan2(offset.y, offset.x) / (Mathf.PI * 2f), 1f);
            PlaceMarker();
            Changed?.Invoke(Value);
        }

        private void PlaceMarker()
        {
            var half = WheelSize * 0.5f;
            var angle = _hue * Mathf.PI * 2f;
            _marker.style.left = half + Mathf.Cos(angle) * _saturation * half - MarkerSize * 0.5f;
            _marker.style.top = half - Mathf.Sin(angle) * _saturation * half - MarkerSize * 0.5f;
        }

        private static void SetBorder(VisualElement element, Color color, float width)
        {
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
            var radius = new Length(50f, LengthUnit.Percent);
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        // Full value; outside the circle clear.
        private static Texture2D Disc()
        {
            if (_disc) return _disc;

            _disc = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            var half = TextureSize * 0.5f;
            var pixels = new Color32[TextureSize * TextureSize];
            for (var y = 0; y < TextureSize; y++)
            {
                for (var x = 0; x < TextureSize; x++)
                {
                    var offset = new Vector2(x + 0.5f - half, y + 0.5f - half) / half;
                    var radius = offset.magnitude;
                    var hue = Mathf.Repeat(Mathf.Atan2(offset.y, offset.x) / (Mathf.PI * 2f), 1f);
                    var color = Color.HSVToRGB(hue, Mathf.Clamp01(radius), 1f);
                    color.a = Mathf.Clamp01((1f - radius) * half);
                    pixels[y * TextureSize + x] = color;
                }
            }

            _disc.SetPixels32(pixels);
            _disc.Apply();
            return _disc;
        }
    }
}
