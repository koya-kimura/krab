namespace Krab.Console.Core.Layout
{
    /// <summary>Where a dragged panel lands. Indices refer to the layout before the panel is removed.</summary>
    public readonly struct DockDropTarget
    {
        private DockDropTarget(DockDropKind kind, int column, int index)
        {
            Kind = kind;
            Column = column;
            Index = index;
        }

        public DockDropKind Kind { get; }
        public int Column { get; }
        public int Index { get; }

        public static DockDropTarget Insert(int column, int index) => new(DockDropKind.Insert, column, index);

        public static DockDropTarget NewColumn(int column) => new(DockDropKind.NewColumn, column, 0);
    }
}
