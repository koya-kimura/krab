using System;
using Krab.Console.Core.Logging;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A newest-first list of short messages. Given a ConsoleLog it shows the history and follows new entries while it
    /// is on a panel; without one, Append adds rows directly.
    /// </summary>
    public sealed class LogView : VisualElement
    {
        private readonly ConsoleLog _log;
        private readonly Func<string, Color?> _sourceColor;
        private readonly int _maxRows;

        public LogView(ConsoleLog log = null, Func<string, Color?> sourceColor = null, int maxRows = 200)
        {
            _log = log;
            _sourceColor = sourceColor;
            _maxRows = Mathf.Max(1, maxRows);
            AddToClassList("kc-log");
            if (_log == null) return;

            RegisterCallback<AttachToPanelEvent>(_ => Follow());
            RegisterCallback<DetachFromPanelEvent>(_ => Unfollow());
        }

        public void Append(string source, string message, Color? sourceColor = null) =>
            Append(new ConsoleLogEntry(DateTime.Now, source, message, ConsoleLogLevel.Info), sourceColor);

        public void Append(ConsoleLogEntry entry, Color? sourceColor = null)
        {
            var row = new VisualElement();
            row.AddToClassList("kc-log-row");
            row.EnableInClassList("kc-log-row--warning", entry.Level == ConsoleLogLevel.Warning);
            row.EnableInClassList("kc-log-row--error", entry.Level == ConsoleLogLevel.Error);
            row.Add(CreateLabel(entry.Time.ToString("HH:mm:ss"), "kc-log-row__time"));
            var sourceLabel = CreateLabel(entry.Source, "kc-log-row__source");
            var color = sourceColor ?? _sourceColor?.Invoke(entry.Source);
            if (color.HasValue) sourceLabel.style.color = color.Value;
            row.Add(sourceLabel);
            row.Add(CreateLabel(entry.Message, "kc-log-row__message"));
            Insert(0, row);

            while (childCount > _maxRows) RemoveAt(childCount - 1);
        }

        private void Follow()
        {
            Unfollow();
            Clear();
            var entries = _log.Entries;
            for (var index = Mathf.Max(0, entries.Count - _maxRows); index < entries.Count; index++) Append(entries[index]);

            _log.Added += OnAdded;
            _log.Cleared += Clear;
        }

        private void Unfollow()
        {
            _log.Added -= OnAdded;
            _log.Cleared -= Clear;
        }

        private void OnAdded(ConsoleLogEntry entry) => Append(entry);

        private static Label CreateLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
