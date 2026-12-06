using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// Frustum and distance culling for the procedural draws of the world: tested against the camera as it is about to
    /// render, so a cut never shows a frame culled for the previous shot.
    /// </summary>
    public sealed class WorldCulling
    {
        private readonly Plane[] _planes = new Plane[6];
        private Vector3 _eye;
        private float _maxDistanceSquared;

        /// <summary>Takes the camera's frustum; <paramref name="maxDistance"/> 0 or less culls by the frustum only.</summary>
        public void Begin(Camera camera, float maxDistance)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            _eye = camera.transform.position;
            _maxDistanceSquared = maxDistance > 0f ? maxDistance * maxDistance : float.PositiveInfinity;
        }

        public bool IsVisible(Bounds bounds)
        {
            return bounds.SqrDistance(_eye) <= _maxDistanceSquared && GeometryUtility.TestPlanesAABB(_planes, bounds);
        }
    }
}
