using Krab.Common.Timing;
using NUnit.Framework;

namespace Krab.Common.Tests.Editor.Timing
{
    public sealed class BeatAlignmentTests
    {
        [Test]
        public void OnTheHeadKeepsTheTempo()
        {
            var rate = BeatAlignment.Rate(8.0, 120f, out var target);

            Assert.That(target, Is.EqualTo(9.0));
            Assert.That(rate, Is.EqualTo(2.0).Within(1e-9));
        }

        [Test]
        public void ATapAfterTheHeadSlowsDownToTheNextHead()
        {
            var rate = BeatAlignment.Rate(8.3, 120f, out var target);

            Assert.That(target, Is.EqualTo(9.0));
            Assert.That(rate, Is.EqualTo(0.7 * 2.0).Within(1e-9));
        }

        [Test]
        public void ATapBeforeTheHeadHurriesToTheOneAfter()
        {
            var rate = BeatAlignment.Rate(7.8, 120f, out var target);

            Assert.That(target, Is.EqualTo(9.0));
            Assert.That(rate, Is.EqualTo(1.2 * 2.0).Within(1e-9));
        }

        [Test]
        public void TheHeadIsReachedOnePeriodAfterTheTap([Values(0.0, 0.25, 0.49, 0.51, 0.75, 0.99)] double into)
        {
            const float bpm = 90f;
            var beat = 3.0 + into;
            var rate = BeatAlignment.Rate(beat, bpm, out var target);

            Assert.That(beat + rate * 60.0 / bpm, Is.EqualTo(target).Within(1e-9));
        }

        [Test]
        public void ItNeverRunsBackwardOrMoreThanHalfOff([Values(0.0, 0.2, 0.5, 0.5001, 0.8, 0.9999)] double into)
        {
            const float bpm = 140f;
            var rate = BeatAlignment.Rate(12.0 + into, bpm, out _);

            Assert.That(rate, Is.GreaterThanOrEqualTo(0.5 * bpm / 60.0 - 1e-9));
            Assert.That(rate, Is.LessThanOrEqualTo(1.5 * bpm / 60.0 + 1e-9));
        }
    }
}
