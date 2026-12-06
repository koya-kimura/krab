using System;

namespace Krab.Console.Core.Logging
{
    public readonly struct ConsoleLogEntry
    {
        public ConsoleLogEntry(DateTime time, string source, string message, ConsoleLogLevel level)
        {
            Time = time;
            Source = source ?? string.Empty;
            Message = message ?? string.Empty;
            Level = level;
        }

        public DateTime Time { get; }

        /// <summary>Short origin tag shown in its own column, e.g. midi, ui, key, unity.</summary>
        public string Source { get; }

        public string Message { get; }
        public ConsoleLogLevel Level { get; }
    }
}
