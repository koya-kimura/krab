namespace Krab.Console.Core.Layout
{
    public enum DockDropKind
    {
        /// <summary>Insert into an existing column before the panel at Index.</summary>
        Insert,

        /// <summary>Create a new column at Column, pushing the existing one to the right.</summary>
        NewColumn,
    }
}
