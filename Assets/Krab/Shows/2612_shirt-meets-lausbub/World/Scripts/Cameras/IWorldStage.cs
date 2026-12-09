namespace Krab.Shows.ShirtMeetsLausbub.World.Cameras
{
    /// <summary>
    /// A world the Arbor cameras can film: the forest, or another world built the same way (the Skyline city).
    /// </summary>
    public interface IWorldStage
    {
        /// <summary>World radius around the origin that the world fills.</summary>
        float AreaRadius { get; }
    }
}
