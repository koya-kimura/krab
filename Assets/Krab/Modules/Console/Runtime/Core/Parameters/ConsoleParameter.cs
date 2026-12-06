using System;
using System.Globalization;

namespace Krab.Console.Core.Parameters
{
    /// <summary>
    /// A continuous value shared by every control bound to it (a panel knob and a MIDI knob move together).
    /// The stored state is the normalized position 0..1; Value maps it onto Min..Max through the curve.
    /// </summary>
    public sealed class ConsoleParameter
    {
        private readonly Func<double, string> _format;

        public ConsoleParameter(string id, string label, double min = 0, double max = 1, double defaultValue = double.NaN,
            ParameterCurve curve = ParameterCurve.Linear, Func<double, string> format = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Parameter id must not be empty.", nameof(id));
            if (!(max > min)) throw new ArgumentException($"Max ({max}) must be greater than min ({min}).", nameof(max));
            if (curve == ParameterCurve.Exponential && min <= 0)
            {
                throw new ArgumentException("An exponential parameter needs a positive range.", nameof(min));
            }

            Id = id;
            Label = string.IsNullOrEmpty(label) ? id : label;
            Min = min;
            Max = max;
            Curve = curve;
            _format = format;
            DefaultNormalized = double.IsNaN(defaultValue) ? 0 : ToNormalized(defaultValue);
            Normalized = DefaultNormalized;
        }

        /// <summary>Raised after the value changed, with the source of the change.</summary>
        public event Action<ConsoleParameter, ParameterSource> Changed;

        public string Id { get; }
        public string Label { get; }
        public double Min { get; }
        public double Max { get; }
        public ParameterCurve Curve { get; }
        public double DefaultNormalized { get; }
        public double Normalized { get; private set; }
        public double Value => ToValue(Normalized);
        public string FormattedValue => Format(Value);

        public void SetNormalized(double normalized, ParameterSource source)
        {
            if (double.IsNaN(normalized)) return;

            var clamped = Math.Clamp(normalized, 0, 1);
            if (clamped.Equals(Normalized)) return;

            Normalized = clamped;
            Changed?.Invoke(this, source);
        }

        public void SetValue(double value, ParameterSource source) => SetNormalized(ToNormalized(value), source);

        public void Reset(ParameterSource source) => SetNormalized(DefaultNormalized, source);

        /// <summary>Sets the position from a 7-bit MIDI CC value (0..127).</summary>
        public void SetMidi(int value, ParameterSource source = ParameterSource.Midi) =>
            SetNormalized(Math.Clamp(value, 0, 127) / 127.0, source);

        public double ToValue(double normalized)
        {
            var position = Math.Clamp(normalized, 0, 1);
            return Curve == ParameterCurve.Exponential
                ? Min * Math.Pow(Max / Min, position)
                : Min + (Max - Min) * position;
        }

        public double ToNormalized(double value)
        {
            var clamped = Math.Clamp(value, Min, Max);
            return Curve == ParameterCurve.Exponential
                ? Math.Log(clamped / Min) / Math.Log(Max / Min)
                : (clamped - Min) / (Max - Min);
        }

        public string Format(double value) =>
            _format != null ? _format(value) : value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
