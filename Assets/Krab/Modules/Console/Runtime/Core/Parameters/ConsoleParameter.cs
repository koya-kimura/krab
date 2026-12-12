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
            Min = BaseMin = min;
            Max = BaseMax = max;
            Curve = curve;
            _format = format;
            DefaultValue = double.IsNaN(defaultValue) ? min : defaultValue;
            Normalized = DefaultNormalized;
        }

        /// <summary>Raised after the value changed, with the source of the change.</summary>
        public event Action<ConsoleParameter, ParameterSource> Changed;

        public string Id { get; }
        public string Label { get; }
        public double Min { get; private set; }
        public double Max { get; private set; }

        /// <summary>The range it was made with, before <see cref="SetRange"/>.</summary>
        public double BaseMin { get; }

        public double BaseMax { get; }
        public ParameterCurve Curve { get; }
        public double DefaultValue { get; }
        public double DefaultNormalized => ToNormalized(DefaultValue);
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

        /// <summary>True when the range can be min..max (max above min; above 0 on an exponential curve).</summary>
        public bool CanHaveRange(double min, double max) =>
            !double.IsNaN(min) && !double.IsNaN(max) && !double.IsInfinity(min) && !double.IsInfinity(max) &&
            max > min && (Curve != ParameterCurve.Exponential || min > 0);

        /// <summary>
        /// Moves the ends of the range, the value staying where it is. A value outside the new range is brought to
        /// its nearer end and reported with <paramref name="source"/> (so what it sets follows); otherwise only the
        /// position changes, reported as Code.
        /// </summary>
        public void SetRange(double min, double max, ParameterSource source)
        {
            if (!CanHaveRange(min, max) || (min.Equals(Min) && max.Equals(Max))) return;

            var value = Value;
            Min = min;
            Max = max;
            var clamped = Math.Clamp(value, min, max);
            Normalized = ToNormalized(clamped);
            Changed?.Invoke(this, clamped.Equals(value) ? ParameterSource.Code : source);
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
