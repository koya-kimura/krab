using System;

namespace Krab.Console.Core.Layout
{
    /// <summary>One panel slot in a column. Weight is relative to the other panels of the same column.</summary>
    public sealed class DockPanel
    {
        // These characters separate items in DockLayoutText.
        private static readonly char[] ReservedCharacters = { '|', ';', ',', ':' };

        public DockPanel(string id, double weight = 1, bool collapsed = false)
        {
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(ReservedCharacters) >= 0)
            {
                throw new ArgumentException($"Panel id must be non-empty and must not contain '|;,:': '{id}'.", nameof(id));
            }

            Id = id;
            Weight = DockLayout.SanitizeWeight(weight);
            Collapsed = collapsed;
        }

        public string Id { get; }
        public double Weight { get; set; }
        public bool Collapsed { get; set; }

        public DockPanel Clone() => new(Id, Weight, Collapsed);
    }
}
