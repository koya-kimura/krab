using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Krab.Console.Core.Layout
{
    /// <summary>
    /// A short text form of a layout, for presets in the Inspector and saved layouts:
    /// <c>1.7;program:3,worlds:1.3|1;camera,mpd:2:c</c> — columns split by '|', a column is
    /// <c>weight;panel,panel</c>, a panel is <c>id[:weight][:c]</c> where 'c' marks it collapsed.
    /// </summary>
    public static class DockLayoutText
    {
        private const string CollapsedMark = "c";

        public static string Format(DockLayout layout)
        {
            return string.Join("|", layout.Columns.Select(column =>
                FormatNumber(column.Weight) + ";" + string.Join(",", column.Panels.Select(FormatPanel))));
        }

        public static bool TryParse(string text, out DockLayout layout)
        {
            layout = null;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var columns = new List<DockColumn>();
            foreach (var columnText in text.Split('|'))
            {
                var parts = columnText.Split(';');
                if (parts.Length != 2 || !TryParseNumber(parts[0], out var weight)) return false;

                var column = new DockColumn(weight);
                foreach (var panelText in parts[1].Split(',').Select(part => part.Trim()).Where(part => part.Length > 0))
                {
                    if (!TryParsePanel(panelText, out var panel)) return false;

                    column.Panels.Add(panel);
                }

                columns.Add(column);
            }

            layout = new DockLayout(columns);
            return true;
        }

        private static string FormatPanel(DockPanel panel)
        {
            var text = panel.Id + ":" + FormatNumber(panel.Weight);
            return panel.Collapsed ? text + ":" + CollapsedMark : text;
        }

        private static bool TryParsePanel(string text, out DockPanel panel)
        {
            panel = null;
            var parts = text.Split(':').Select(part => part.Trim()).ToArray();
            if (parts.Length > 3 || parts[0].Length == 0) return false;

            var weight = 1.0;
            if (parts.Length >= 2 && !TryParseNumber(parts[1], out weight)) return false;
            if (parts.Length == 3 && parts[2] != CollapsedMark) return false;

            panel = new DockPanel(parts[0], weight, parts.Length == 3);
            return true;
        }

        private static string FormatNumber(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static bool TryParseNumber(string text, out double value) =>
            double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0;
    }
}
