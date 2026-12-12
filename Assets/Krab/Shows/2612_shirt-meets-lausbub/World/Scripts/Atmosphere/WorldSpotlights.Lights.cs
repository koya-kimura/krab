using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    // The lights' slots, shared by the spots and the moving beams after them, and the screen plane they are cut at.
    public sealed partial class WorldSpotlights
    {
        /// <summary>
        /// Puts a light in slot index for this frame (the spots fill theirs, then the moving beams): where it leaves
        /// its lens, where it points, its right (the shapes' horizontal), whether it is plain (a moving beam from the
        /// ground: round whatever the shape, a hard beam, its circle coming down from the picture's top), its cone's
        /// half angle (radians) and reach, its color, brightness (0–1), strength on the world, and its beam's strength
        /// and length. Its circle on the screen plane comes with it, and the light handed to the circle is taken from
        /// both the world's and the beam's.
        /// </summary>
        public void SetLight(int index, Vector3 lens, Vector3 direction, Vector3 right, bool plain, float halfAngle,
            float reach, Color hue, float level, float strength, float beam, float beamLength) =>
            SetLight(index, lens, direction, right, plain, halfAngle, reach, hue, level, strength, beam, beamLength,
                lens, direction, right, _camera.fieldOfView);

        // As above, with the circle worked out from another lens, direction and right (the head's before the shape's
        // turn), seen through a lens of circleFieldOfView degrees.
        private void SetLight(int index, Vector3 lens, Vector3 direction, Vector3 right, bool plain, float halfAngle,
            float reach, Color hue, float level, float strength, float beam, float beamLength, Vector3 circleLens,
            Vector3 circleDirection, Vector3 circleRight, float circleFieldOfView)
        {
            var share = Circle(index, circleLens, circleDirection, _screenDistance, halfAngle, circleFieldOfView);
            var inverse = Quaternion.Inverse(_camera.transform.rotation);
            _circleRights[index] = inverse * circleRight;
            _circleUps[index] = inverse * Vector3.Cross(circleDirection, circleRight);
            var lit = hue * (level * (1f - share));
            var color = lit * strength;
            var shaft = lit * beam;
            _positions[index] = new Vector4(lens.x, lens.y, lens.z, reach);
            _directions[index] = new Vector4(direction.x, direction.y, direction.z, Mathf.Cos(halfAngle));
            _rights[index] = new Vector4(right.x, right.y, right.z, plain ? 1f : 0f);
            // Not turned unless the caller says so (the spots set theirs after this).
            _restRights[index] = right;
            _colors[index] = new Vector4(color.r, color.g, color.b, Mathf.Cos(halfAngle * (plain ? 0.8f : 0.6f)));
            _beamColors[index] = new Vector4(shaft.r, shaft.g, shaft.b, beamLength);
            _circleShares[index] = share;
            _hues[index] = hue;
            _levels[index] = level;
        }

        // The screen plane: where it is this frame, for the shaders and the circles.
        private void SetScreen()
        {
            var view = _camera.transform;
            var forward = view.forward;
            _screenDistance = ScreenDistance();
            Shader.SetGlobalVector(ScreenId,
                new Vector4(forward.x, forward.y, forward.z, -(Vector3.Dot(forward, view.position) + _screenDistance)));
        }

        // Where the light's axis crosses the screen plane and how wide its cone is there, in the picture seen through a
        // lens of fieldOfView degrees; returns how
        // far that circle has come up past the picture's bottom edge (0 when the light does not reach the plane). Only
        // that edge: a circle off a side or the top is still the light turned to the audience, none of it the
        // world's. The spots and the beams both hang at the top, so their circles come up from the bottom.
        private float Circle(int i, Vector3 lens, Vector3 direction, float screen, float halfAngle, float fieldOfView)
        {
            var view = _camera.transform;
            var inverse = Quaternion.Inverse(view.rotation);
            var from = inverse * (lens - view.position);
            var along = inverse * direction;
            if (along.z > -1e-4f || from.z <= screen) return 0f;

            var distance = (from.z - screen) / -along.z;
            var hit = from + along * distance;
            var halfHeight = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * screen;
            var halfWidth = halfHeight * _camera.aspect;
            var center = new Vector2(0.5f + hit.x / (2f * halfWidth), 0.5f + hit.y / (2f * halfHeight));
            var size = distance * Mathf.Tan(halfAngle) / halfHeight;
            _circleCenters[i] = center;
            _circleSizes[i] = size;

            var radius = Mathf.Max(size * 0.5f, 1e-4f);
            return Mathf.Clamp01((center.y + radius) / (2f * radius));
        }

        private float ScreenDistance() => Mathf.Clamp(_screen.Get(), 0.3f, Mathf.Max(0.3f, _depth.Get() - 0.3f));
    }
}
