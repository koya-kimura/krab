using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A newest-first list of short messages, e.g. incoming MIDI and UI actions.</summary>
    public sealed class LogView : VisualElement
    {
        private readonly int _maxRows;

        public LogView(int maxRows = 200)
        {
            _maxRows = Mathf.Max(1, maxRows);
            AddToClassList("kc-log");
        }

        public void Append(string source, string message, Color? sourceColor = null)
        {
            var row = new VisualElement();
            row.AddToClassList("kc-log-row");
            row.Add(CreateLabel(DateTime.Now.ToString("HH:mm:ss"), "kc-log-row__time"));
            var sourceLabel = CreateLabel(source, "kc-log-row__source");
            if (sourceColor.HasValue) sourceLabel.style.color = sourceColor.Value;
            row.Add(sourceLabel);
            row.Add(CreateLabel(message, "kc-log-row__message"));
            Insert(0, row);

            while (childCount > _maxRows) RemoveAt(childCount - 1);
        }

        private static Label CreateLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
