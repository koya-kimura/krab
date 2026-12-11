using Krab.Common.Timing;
using NUnit.Framework;

namespace Krab.Common.Tests.Editor.Timing
{
    public sealed class TapTempoCounterTests
    {
        [Test]
        public void FirstTapGivesNoTempo()
        {
            var counter = new TapTempoCounter();

            Assert.That(counter.Tap(10.0, 4, out _), Is.False);
            Assert.That(counter.Count, Is.EqualTo(1));
        }

        [Test]
        public void EvenTapsGiveTheirTempo()
        {
            var counter = new TapTempoCounter();
            var bpm = 0f;
            for (var i = 0; i < 4; i++) counter.Tap(10.0 + i * 0.5, 4, out bpm);

            Assert.That(bpm, Is.EqualTo(120f).Within(1e-3f));
        }

        [Test]
        public void OnlyTheLastTapCountTapsAreAveraged()
        {
            var counter = new TapTempoCounter();
            counter.Tap(0.0, 3, out _);
            counter.Tap(1.0, 3, out _);
            counter.Tap(1.5, 3, out _);
            counter.Tap(2.0, 3, out var bpm);

            Assert.That(counter.Count, Is.EqualTo(3));
            Assert.That(bpm, Is.EqualTo(120f).Within(1e-3f));
        }

        [Test]
        public void APressReadTwiceCountsOnce()
        {
            var counter = new TapTempoCounter();
            counter.Tap(10.0, 4, out _);
            Assert.That(counter.Tap(10.0, 4, out _), Is.False);
            counter.Tap(10.5, 4, out _);
            Assert.That(counter.Tap(10.5, 4, out _), Is.False);
            counter.Tap(11.0, 4, out var bpm);

            Assert.That(counter.Count, Is.EqualTo(3));
            Assert.That(bpm, Is.EqualTo(120f).Within(1e-3f));
        }

        [Test]
        public void APauseLongerThanTheTimeoutStartsOver()
        {
            var counter = new TapTempoCounter();
            counter.Tap(0.0, 4, out _);
            counter.Tap(0.5, 4, out _);

            Assert.That(counter.Tap(0.5 + TapTempoCounter.TimeoutSeconds + 0.1, 4, out _), Is.False);
            Assert.That(counter.Count, Is.EqualTo(1));
        }

        [Test]
        public void ExpireForgetsOnlyAfterTheTimeout()
        {
            var counter = new TapTempoCounter();
            counter.Tap(0.0, 4, out _);

            counter.Expire(TapTempoCounter.TimeoutSeconds);
            Assert.That(counter.Count, Is.EqualTo(1));
            counter.Expire(TapTempoCounter.TimeoutSeconds + 0.01);
            Assert.That(counter.Count, Is.Zero);
        }

        [Test]
        public void ATapCountBelowTwoAveragesTwo()
        {
            var counter = new TapTempoCounter();
            counter.Tap(0.0, 0, out _);
            Assert.That(counter.Tap(0.25, 0, out var bpm), Is.True);
            Assert.That(bpm, Is.EqualTo(240f).Within(1e-3f));
        }
    }
}
