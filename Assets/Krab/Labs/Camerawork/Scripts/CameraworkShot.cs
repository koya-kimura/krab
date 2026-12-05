using UnityEngine;

namespace Krab.Labs.Camerawork
{
    /// <summary>
    /// The geometry of a shot: where the camera stands to fit a height of the subject in the frame from an angle, and
    /// how each camera move changes that pose. Meters and degrees; the field of view is vertical.
    /// </summary>
    public static class CameraworkShot
    {
        private const float MinCameraHeight = 0.15f;
        private const float MaxLowHeight = 1.2f;
        private const float PanDegrees = 40f;
        private const float TiltDegrees = 25f;
        private const float CraneMeters = 10f;
        private const float MaxZoom = 3f;
        private const float DollyZoomNearest = 0.3f;

        /// <summary>
        /// The pose that fits <paramref name="frameHeight"/> meters around <paramref name="aim"/> into the frame,
        /// looking from <paramref name="elevation"/> degrees above the horizontal (negative from below) and from
        /// <paramref name="heading"/> degrees around the vertical (0 looks along -Z, from the +Z side).
        /// </summary>
        public static Pose Frame(Vector3 aim, float frameHeight, float elevation, float heading, float fieldOfView)
        {
            var distance = Distance(frameHeight, fieldOfView);
            var direction = Quaternion.Euler(-elevation, heading, 0f) * Vector3.forward;
            var position = aim + direction * distance;
            // From below, the camera stays down near the ground and looks up, however tall the subject.
            if (elevation < 0f) position.y = Mathf.Min(position.y, MaxLowHeight);
            position.y = Mathf.Max(position.y, MinCameraHeight);
            return new Pose(position, Quaternion.LookRotation(aim - position), fieldOfView);
        }

        /// <summary>How far away a camera fits the height into its frame.</summary>
        public static float Distance(float frameHeight, float fieldOfView)
        {
            return frameHeight * 0.5f / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        /// <summary>
        /// The pose moved by one camera move. <paramref name="swing"/> goes back and forth from -1 to 1;
        /// <paramref name="turns"/> counts whole turns for the orbit; <paramref name="amount"/> scales the move 0..1.
        /// </summary>
        public static Pose Move(Pose pose, Vector3 aim, CameraMove move, float swing, float turns, float amount)
        {
            var position = pose.Position;
            var rotation = pose.Rotation;
            var fieldOfView = pose.FieldOfView;
            var distance = Vector3.Distance(position, aim);
            var rise = (swing + 1f) * 0.5f * amount;

            switch (move)
            {
                case CameraMove.Pan:
                    rotation = Quaternion.AngleAxis(swing * PanDegrees * amount, Vector3.up) * rotation;
                    break;
                case CameraMove.Tilt:
                    rotation *= Quaternion.Euler(-swing * TiltDegrees * amount, 0f, 0f);
                    break;
                case CameraMove.Dolly:
                    // Up to most of the way to the subject and as far back again.
                    position += rotation * Vector3.forward * (swing * distance * 0.6f * amount);
                    break;
                case CameraMove.Truck:
                    position += rotation * Vector3.right * (swing * Mathf.Max(distance, 2f) * 0.8f * amount);
                    break;
                case CameraMove.Crane:
                    position.y += rise * CraneMeters;
                    rotation = Quaternion.LookRotation(aim - position);
                    break;
                case CameraMove.Orbit:
                    position = aim + Quaternion.AngleAxis(turns * 360f * Mathf.Max(amount, 0.05f), Vector3.up) *
                        (position - aim);
                    rotation = Quaternion.LookRotation(aim - position);
                    break;
                case CameraMove.Zoom:
                    fieldOfView = Narrow(fieldOfView, Mathf.Lerp(1f, MaxZoom, rise));
                    break;
                case CameraMove.DollyZoom:
                    // Closer by the scale, and wider by as much, so the subject keeps its size and the background
                    // stretches away behind it.
                    var scale = Mathf.Lerp(1f, DollyZoomNearest, rise);
                    position = aim + (position - aim) * scale;
                    fieldOfView = Narrow(fieldOfView, scale);
                    break;
            }

            return new Pose(position, rotation, fieldOfView);
        }

        /// <summary>A small, slow shake like a camera held by hand; amount 0..1.</summary>
        public static Pose Handheld(Pose pose, float time, float amount)
        {
            if (amount <= 0f) return pose;

            float Noise(float x, float y) => Mathf.PerlinNoise(x, y) * 2f - 1f;
            var shake = Quaternion.Euler(Noise(time * 0.9f, 0.3f) * 1.6f * amount,
                Noise(2.7f, time * 0.8f) * 1.6f * amount, Noise(time * 0.5f, 7.1f) * 0.8f * amount);
            var sway = new Vector3(Noise(time * 0.6f, 4.2f), Noise(9.1f, time * 0.7f), 0f) * (0.03f * amount);
            return new Pose(pose.Position + pose.Rotation * sway, pose.Rotation * shake, pose.FieldOfView);
        }

        /// <summary>Partway from one pose to another, for soft changes between shots.</summary>
        public static Pose Blend(Pose from, Pose to, float t)
        {
            return new Pose(Vector3.Lerp(from.Position, to.Position, t), Quaternion.Slerp(from.Rotation, to.Rotation, t),
                Mathf.Lerp(from.FieldOfView, to.FieldOfView, t));
        }

        // The field of view that magnifies by the factor (> 1 closer).
        private static float Narrow(float fieldOfView, float factor)
        {
            var half = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) / factor;
            return Mathf.Clamp(2f * Mathf.Atan(half) * Mathf.Rad2Deg, 1f, 150f);
        }

        public readonly struct Pose
        {
            public Pose(Vector3 position, Quaternion rotation, float fieldOfView)
            {
                Position = position;
                Rotation = rotation;
                FieldOfView = fieldOfView;
            }

            public Vector3 Position { get; }
            public Quaternion Rotation { get; }
            public float FieldOfView { get; }
        }
    }
}
