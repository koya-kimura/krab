using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// Frustum and distance culling for the procedural draws of the world: tested against the camera as it is about to
    /// render, so a cut never shows a frame culled for the previous shot. With <see cref="FogCulling"/>, also skips
    /// what the Arbor fog hides completely (under water, the city and the forest around the bath).
    /// </summary>
    public sealed class WorldCulling
    {
        // Fog over 99.9 % (exp(-7)): within one step of an 8-bit color from the fog color itself.
        private const float HiddenOpticalDepth = 7f;
        private const float MinFalloff = 1e-4f;

        private static readonly int FogParamsId = Shader.PropertyToID("_ArborFogParams");

        private readonly Plane[] _planes = new Plane[6];
        private Vector3 _eye;
        private float _maxDistanceSquared;
        private bool _fogged;
        private float _fogFalloff;
        private float _fogStartDensity;

        /// <summary>
        /// Set each frame by ArborAtmosphere: on while the fog is fully in and the sky is drawn (with the sky off a
        /// culled box would show the layers behind instead of the fog).
        /// </summary>
        public static bool FogCulling { get; set; }

        /// <summary>Takes the camera's frustum; <paramref name="maxDistance"/> 0 or less culls by the frustum only.</summary>
        public void Begin(Camera camera, float maxDistance)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            _eye = camera.transform.position;
            _maxDistanceSquared = maxDistance > 0f ? maxDistance * maxDistance : float.PositiveInfinity;

            // The same fog as ArborFogAmount in ArborAtmosphere.hlsl.
            var fog = Shader.GetGlobalVector(FogParamsId);
            _fogged = FogCulling && fog.x > 0f && fog.w >= 1f;
            _fogFalloff = Mathf.Max(fog.y, MinFalloff);
            _fogStartDensity = fog.x * Mathf.Exp(-_fogFalloff * (_eye.y - fog.z));
        }

        public bool IsVisible(Bounds bounds)
        {
            var distanceSquared = bounds.SqrDistance(_eye);
            return distanceSquared <= _maxDistanceSquared && GeometryUtility.TestPlanesAABB(_planes, bounds) &&
                   !IsHiddenByFog(bounds, distanceSquared);
        }

        // The least fog any point of the box can have: its nearest distance, and the thin fog toward its top.
        private bool IsHiddenByFog(Bounds bounds, float distanceSquared)
        {
            if (!_fogged) return false;

            var k = _fogFalloff * (bounds.max.y - _eye.y);
            var along = Mathf.Abs(k) > MinFalloff ? (1f - Mathf.Exp(-k)) / k : 1f;
            return _fogStartDensity * Mathf.Sqrt(distanceSquared) * along >= HiddenOpticalDepth;
        }
    }
}
