using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Console.Core.Logging;
using NUnit.Framework;

namespace Krab.Console.Tests.Editor
{
    public sealed class ConsoleLogTests
    {
        [Test]
        public void KeepsNewestWithinCapacity()
        {
            var log = new ConsoleLog(3);

            for (var index = 0; index < 5; index++) log.Add("ui", index.ToString());

            Assert.That(log.Entries.Select(entry => entry.Message), Is.EqualTo(new[] { "2", "3", "4" }));
        }

        [Test]
        public void AddedCarriesEntryWithClockTime()
        {
            var time = new DateTime(2026, 12, 12, 20, 0, 0);
            var log = new ConsoleLog(clock: () => time);
            var received = new List<ConsoleLogEntry>();
            log.Added += received.Add;

            log.Add("midi", "pad", ConsoleLogLevel.Warning);

            Assert.That(received.Count, Is.EqualTo(1));
            Assert.That(received[0].Time, Is.EqualTo(time));
            Assert.That(received[0].Source, Is.EqualTo("midi"));
            Assert.That(received[0].Level, Is.EqualTo(ConsoleLogLevel.Warning));
        }

        [Test]
        public void NullTextBecomesEmpty()
        {
            var entry = new ConsoleLog().Add(null, null);

            Assert.That(entry.Source, Is.Empty);
            Assert.That(entry.Message, Is.Empty);
        }

        [Test]
        public void ClearEmptiesAndNotifies()
        {
            var log = new ConsoleLog();
            var cleared = 0;
            log.Cleared += () => cleared++;
            log.Add("ui", "a");

            log.Clear();

            Assert.That(log.Entries, Is.Empty);
            Assert.That(cleared, Is.EqualTo(1));
        }

        [Test]
        public void InvalidCapacityThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ConsoleLog(0));
        }
    }
}
