using System;
using System.Collections.Generic;

namespace Krab.Console.Core.Logging
{
    /// <summary>
    /// A bounded history of short messages from anywhere (MIDI, UI, keys, Unity's own log). Views read the history
    /// when they open and follow Added afterwards, so a log panel can be closed and reopened without losing lines.
    /// </summary>
    public sealed class ConsoleLog
    {
        private readonly List<ConsoleLogEntry> _entries = new();
        private readonly Func<DateTime> _clock;

        public ConsoleLog(int capacity = 500, Func<DateTime> clock = null)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));

            Capacity = capacity;
            _clock = clock ?? (() => DateTime.Now);
        }

        public event Action<ConsoleLogEntry> Added;
        public event Action Cleared;

        public int Capacity { get; }

        /// <summary>Oldest first.</summary>
        public IReadOnlyList<ConsoleLogEntry> Entries => _entries;

        public ConsoleLogEntry Add(string source, string message, ConsoleLogLevel level = ConsoleLogLevel.Info)
        {
            var entry = new ConsoleLogEntry(_clock(), source, message, level);
            _entries.Add(entry);
            if (_entries.Count > Capacity) _entries.RemoveRange(0, _entries.Count - Capacity);
            Added?.Invoke(entry);
            return entry;
        }

        public void Clear()
        {
            _entries.Clear();
            Cleared?.Invoke();
        }
    }
}
