using System;
using System.Collections.Generic;
using System.Linq;

namespace Krab.Console.Core.Layout
{
    /// <summary>
    /// Columns of stacked panels, sized by relative weights. Every edit keeps the layout valid:
    /// each panel id appears once, and empty columns are removed except for a single placeholder column.
    /// </summary>
    public sealed class DockLayout
    {
        public const double MinWeight = 0.01;

        private readonly List<DockColumn> _columns = new();

        public DockLayout(IEnumerable<DockColumn> columns = null)
        {
            var seen = new HashSet<string>();
            foreach (var column in columns ?? Enumerable.Empty<DockColumn>())
            {
                column.Panels.RemoveAll(panel => !seen.Add(panel.Id));
                _columns.Add(column);
            }

            Prune();
        }

        public IReadOnlyList<DockColumn> Columns => _columns;
        public IEnumerable<string> PanelIds => _columns.SelectMany(column => column.Panels).Select(panel => panel.Id);

        public bool Contains(string id) => TryFind(id, out _, out _);

        public bool TryFind(string id, out int column, out int index)
        {
            for (column = 0; column < _columns.Count; column++)
            {
                index = _columns[column].Panels.FindIndex(panel => panel.Id == id);
                if (index >= 0) return true;
            }

            column = -1;
            index = -1;
            return false;
        }

        public DockPanel Find(string id) => TryFind(id, out var column, out var index) ? _columns[column].Panels[index] : null;

        /// <summary>Adds the panel to the column with the fewest panels. Does nothing if it is already placed.</summary>
        public bool Add(string id, double weight = 1)
        {
            if (Contains(id)) return false;

            var target = _columns.OrderBy(column => column.Panels.Count).First();
            target.Panels.Add(new DockPanel(id, weight));
            return true;
        }

        public bool Remove(string id)
        {
            if (!TryFind(id, out var column, out var index)) return false;

            _columns[column].Panels.RemoveAt(index);
            Prune();
            return true;
        }

        /// <summary>Removes panels whose id is not accepted, e.g. ids saved by an older version.</summary>
        public void RemoveWhere(Func<string, bool> predicate)
        {
            foreach (var column in _columns) column.Panels.RemoveAll(panel => predicate(panel.Id));
            Prune();
        }

        public bool Move(string id, DockDropTarget target)
        {
            if (!TryFind(id, out var fromColumn, out var fromIndex)) return false;

            if (target.Kind == DockDropKind.Insert)
            {
                if (target.Column < 0 || target.Column >= _columns.Count) return false;

                var index = Math.Clamp(target.Index, 0, _columns[target.Column].Panels.Count);
                if (target.Column == fromColumn && (index == fromIndex || index == fromIndex + 1)) return false;

                var panel = _columns[fromColumn].Panels[fromIndex];
                _columns[fromColumn].Panels.RemoveAt(fromIndex);
                if (target.Column == fromColumn && index > fromIndex) index--;
                _columns[target.Column].Panels.Insert(index, panel);
            }
            else
            {
                var columnIndex = Math.Clamp(target.Column, 0, _columns.Count);
                var alone = _columns[fromColumn].Panels.Count == 1;
                if (alone && (columnIndex == fromColumn || columnIndex == fromColumn + 1)) return false;

                var panel = _columns[fromColumn].Panels[fromIndex];
                _columns[fromColumn].Panels.RemoveAt(fromIndex);
                var weight = _columns.Average(column => column.Weight);
                _columns.Insert(columnIndex, new DockColumn(weight, new[] { panel }));
            }

            // Pruning after the insert keeps the target indices valid even when the source column empties.
            Prune();
            return true;
        }

        /// <summary>Splits the combined weight of two neighbouring columns; share is the left column's part (0..1).</summary>
        public void ResizeColumns(int left, int right, double share)
        {
            if (!IsValidPair(_columns.Count, left, right)) return;

            var (leftWeight, rightWeight) = Split(_columns[left].Weight + _columns[right].Weight, share);
            _columns[left].Weight = leftWeight;
            _columns[right].Weight = rightWeight;
        }

        /// <summary>Splits the combined weight of two panels in one column; share is the upper panel's part (0..1).</summary>
        public void ResizePanels(int column, int upper, int lower, double share)
        {
            if (column < 0 || column >= _columns.Count) return;

            var panels = _columns[column].Panels;
            if (!IsValidPair(panels.Count, upper, lower)) return;

            var (upperWeight, lowerWeight) = Split(panels[upper].Weight + panels[lower].Weight, share);
            panels[upper].Weight = upperWeight;
            panels[lower].Weight = lowerWeight;
        }

        public bool ToggleCollapsed(string id)
        {
            var panel = Find(id);
            if (panel == null) return false;

            panel.Collapsed = !panel.Collapsed;
            return true;
        }

        public DockLayout Clone() => new(_columns.Select(column => column.Clone()));

        internal static double SanitizeWeight(double weight) =>
            double.IsNaN(weight) || double.IsInfinity(weight) ? 1 : Math.Max(MinWeight, weight);

        private void Prune()
        {
            _columns.RemoveAll(column => column.Panels.Count == 0);
            if (_columns.Count == 0) _columns.Add(new DockColumn());
        }

        private static bool IsValidPair(int count, int first, int second) =>
            first >= 0 && second >= 0 && first < count && second < count && first != second;

        private static (double First, double Second) Split(double total, double share)
        {
            var first = Math.Clamp(total * share, MinWeight, Math.Max(MinWeight, total - MinWeight));
            return (first, Math.Max(MinWeight, total - first));
        }
    }
}
