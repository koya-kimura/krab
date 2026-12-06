using System.Collections.Generic;
using System.Linq;

namespace Krab.Console.Core.Layout
{
    /// <summary>A vertical stack of panels. Weight is relative to the other columns.</summary>
    public sealed class DockColumn
    {
        public DockColumn(double weight = 1, IEnumerable<DockPanel> panels = null)
        {
            Weight = DockLayout.SanitizeWeight(weight);
            if (panels != null) Panels.AddRange(panels);
        }

        public double Weight { get; set; }
        public List<DockPanel> Panels { get; } = new();

        public DockColumn Clone() => new(Weight, Panels.Select(panel => panel.Clone()));
    }
}
