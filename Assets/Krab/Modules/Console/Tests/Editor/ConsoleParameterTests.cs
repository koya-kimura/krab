using System;
using System.Collections.Generic;
using Krab.Console.Core.Parameters;
using NUnit.Framework;

namespace Krab.Console.Tests.Editor
{
    public sealed class ConsoleParameterTests
    {
        [Test]
        public void LinearMapsRangeAndClamps()
        {
            var parameter = new ConsoleParameter("beats", "Beats", 0, 16, 8);

            Assert.That(parameter.Normalized, Is.EqualTo(0.5).Within(1e-9));

            parameter.SetNormalized(2, ParameterSource.Ui);
            Assert.That(parameter.Value, Is.EqualTo(16).Within(1e-9));

            parameter.SetValue(-3, ParameterSource.Ui);
            Assert.That(parameter.Normalized, Is.EqualTo(0));
        }

        [Test]
        public void ExponentialCentreIsGeometricMean()
        {
            var parameter = new ConsoleParameter("zoom", "Zoom", 0.44, 2.3, curve: ParameterCurve.Exponential);

            parameter.SetNormalized(0.5, ParameterSource.Code);

            Assert.That(parameter.Value, Is.EqualTo(Math.Sqrt(0.44 * 2.3)).Within(1e-9));
            Assert.That(parameter.ToNormalized(parameter.Value), Is.EqualTo(0.5).Within(1e-9));
        }

        [Test]
        public void ChangedFiresOnlyOnRealChangeWithSource()
        {
            var parameter = new ConsoleParameter("p", "P");
            var sources = new List<ParameterSource>();
            parameter.Changed += (_, source) => sources.Add(source);

            parameter.SetNormalized(0, ParameterSource.Ui);
            parameter.SetNormalized(0.3, ParameterSource.Midi);
            parameter.SetNormalized(0.3, ParameterSource.Ui);
            parameter.SetNormalized(double.NaN, ParameterSource.Ui);

            Assert.That(sources, Is.EqualTo(new[] { ParameterSource.Midi }));
        }

        [Test]
        public void MidiValueCoversFullRange()
        {
            var parameter = new ConsoleParameter("p", "P");

            parameter.SetMidi(127);
            Assert.That(parameter.Normalized, Is.EqualTo(1));

            parameter.SetMidi(-5);
            Assert.That(parameter.Normalized, Is.EqualTo(0));
        }

        [Test]
        public void ResetReturnsToDefault()
        {
            var parameter = new ConsoleParameter("p", "P", 0, 10, 4);

            parameter.SetValue(9, ParameterSource.Ui);
            parameter.Reset(ParameterSource.Ui);

            Assert.That(parameter.Value, Is.EqualTo(4).Within(1e-9));
        }

        [Test]
        public void ParametersAreIndependent()
        {
            var first = new ConsoleParameter("a", "A");
            var second = new ConsoleParameter("b", "B");

            first.SetNormalized(0.9, ParameterSource.Ui);

            Assert.That(second.Normalized, Is.EqualTo(0));
        }

        [Test]
        public void FormatUsesCustomFormatterOrInvariantDefault()
        {
            var custom = new ConsoleParameter("p", "P", 0, 1, 0.5, format: value => $"{value * 100:0}%");
            var plain = new ConsoleParameter("q", "Q", 0, 1, 0.25);

            Assert.That(custom.FormattedValue, Is.EqualTo("50%"));
            Assert.That(plain.FormattedValue, Is.EqualTo("0.25"));
        }

        [Test]
        public void InvalidRangesThrow()
        {
            Assert.Throws<ArgumentException>(() => new ConsoleParameter("p", "P", 1, 1));
            Assert.Throws<ArgumentException>(() => new ConsoleParameter("p", "P", 0, 1, curve: ParameterCurve.Exponential));
            Assert.Throws<ArgumentException>(() => new ConsoleParameter(" ", "P"));
        }

        [Test]
        public void SetRangeKeepsValueInsideAndReportsAsCode()
        {
            var parameter = new ConsoleParameter("size", "Size", 0, 10, 4);
            var sources = new List<ParameterSource>();
            parameter.Changed += (_, source) => sources.Add(source);

            parameter.SetRange(2, 6, ParameterSource.Ui);

            Assert.That(parameter.Value, Is.EqualTo(4).Within(1e-9));
            Assert.That(parameter.Normalized, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(parameter.BaseMin, Is.EqualTo(0));
            Assert.That(parameter.BaseMax, Is.EqualTo(10));
            Assert.That(sources, Is.EqualTo(new[] { ParameterSource.Code }));
        }

        [Test]
        public void SetRangeBringsValueOutsideToNearerEndWithSource()
        {
            var parameter = new ConsoleParameter("size", "Size", 0, 10, 9);
            var sources = new List<ParameterSource>();
            parameter.Changed += (_, source) => sources.Add(source);

            parameter.SetRange(0, 5, ParameterSource.Ui);

            Assert.That(parameter.Value, Is.EqualTo(5).Within(1e-9));
            Assert.That(sources, Is.EqualTo(new[] { ParameterSource.Ui }));
            // The default keeps its value; Reset clamps it to the range.
            parameter.Reset(ParameterSource.Ui);
            Assert.That(parameter.Value, Is.EqualTo(5).Within(1e-9));
        }

        [Test]
        public void SetRangeRefusesBadRanges()
        {
            var linear = new ConsoleParameter("a", "A", 0, 1, 0.5);
            linear.SetRange(1, 1, ParameterSource.Ui);
            linear.SetRange(2, 1, ParameterSource.Ui);
            linear.SetRange(double.NaN, 1, ParameterSource.Ui);
            Assert.That(linear.Min, Is.EqualTo(0));
            Assert.That(linear.Max, Is.EqualTo(1));

            var exponential = new ConsoleParameter("b", "B", 0.5, 4, curve: ParameterCurve.Exponential);
            exponential.SetRange(0, 4, ParameterSource.Ui);
            Assert.That(exponential.Min, Is.EqualTo(0.5));
            exponential.SetRange(1, 8, ParameterSource.Ui);
            Assert.That(exponential.Max, Is.EqualTo(8));
        }
    }
}
