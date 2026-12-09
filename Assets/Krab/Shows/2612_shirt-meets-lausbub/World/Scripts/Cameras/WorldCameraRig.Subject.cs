using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cameras
{
    // The subject shots: one Cinemachine camera of the rig's own, placed by script each frame to film the subject
    // (IWorldCameraSubject, the arrangement) or, without one, the world's focus. Around circles it from outside,
    // Inside looks out from its middle, Along goes beside its things in their order, Close circles one of them.
    public sealed partial class WorldCameraRig
    {
        private const float SubjectFieldOfView = 50f;

        private static readonly string[] SubjectShotNames = { "Around", "Inside", "Along", "Close" };

        [Tooltip("What the subject shots film: an IWorldCameraSubject (WorldArrangement); else the world's focus.")]
        [SerializeField] private MonoBehaviour _subject;

        private CinemachineCamera _subjectShot;

        // Where the subject shot is in its motion, 0 to 1; a jump moves it on.
        private float _subjectPhase;

        /// <summary>What the subject shots film; must be an <see cref="IWorldCameraSubject"/>.</summary>
        public MonoBehaviour Subject
        {
            get => _subject;
            set => _subject = value;
        }

        /// <summary>True while a subject shot is live.</summary>
        public bool FilmsSubject => ActiveShot >= Styles.Length;

        private void StartSubjectShot()
        {
            var shotObject = new GameObject("Subject Shot") { hideFlags = HideFlags.DontSave };
            shotObject.transform.SetParent(transform, false);
            _subjectShot = shotObject.AddComponent<CinemachineCamera>();
            _subjectShot.Lens = _shots[0].Lens;
            _subjectShot.Priority = 0;
        }

        private void StopSubjectShot()
        {
            if (_subjectShot) Destroy(_subjectShot.gameObject);
        }

        private void UpdateSubjectShot(double beat, int active)
        {
            if (!_subjectShot) return;

            var live = active >= Styles.Length;
            _subjectShot.Priority = live ? ActivePriority : 0;
            if (!live) return;

            _subjectShot.Lens.FieldOfView = Mathf.Clamp(SubjectFieldOfView * Mathf.Max(0.05f, _zoom.Get()), 5f, 150f);
            _subjectShot.Lens.Dutch = _dutch.Get() + _rollAngle;

            var subject = _subject as IWorldCameraSubject;
            var hasSubject = subject is { HasSubject: true };
            var center = hasSubject ? subject.SubjectCenter : Focus;
            var extent = hasSubject ? subject.SubjectExtent : ((IWorldStage)_stage).AreaRadius * 0.15f;
            var points = hasSubject ? subject.SubjectPoints : null;
            var size = hasSubject ? subject.SubjectSize : 4f;
            var shot = active - Styles.Length;
            if (shot >= 2 && (points == null || points.Count < 2)) shot = 0;

            var beats = (float)beat;
            Vector3 position;
            Vector3 target;
            switch (shot)
            {
                case 1:
                {
                    // From the middle, turning slowly, looking out and a little down.
                    var yaw = beats * 3f + _subjectPhase * 360f;
                    position = center;
                    target = center + Quaternion.Euler(8f, yaw, 0f) * Vector3.forward * 10f;
                    break;
                }
                case 2:
                    Along(points, beats, out position, out target);
                    break;
                case 3:
                {
                    // Close to one of them, going round it.
                    var index = Mathf.Min((int)(_subjectPhase * points.Count), points.Count - 1);
                    target = points[index];
                    position = target + Quaternion.Euler(15f, beats * 6f, 0f) * Vector3.back * (size * 1.6f + 2f);
                    break;
                }
                default:
                {
                    // Around the whole from outside, a little above.
                    var angle = beats * 2f + _subjectPhase * 360f;
                    target = center;
                    position = center + Quaternion.Euler(15f, angle, 0f) * Vector3.back * (extent * 1.5f + 6f);
                    break;
                }
            }

            var forward = target - position;
            var rotation = forward.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(forward, Vector3.up)
                : _subjectShot.transform.rotation;
            _subjectShot.transform.SetPositionAndRotation(position, rotation);
        }

        // Beside the things in their order, a little above, looking a few ahead.
        private void Along(IReadOnlyList<Vector3> points, float beats, out Vector3 position, out Vector3 target)
        {
            var count = points.Count;
            var along = Mathf.Repeat(beats / 64f + _subjectPhase, 1f) * (count - 1);
            var index = Mathf.Min((int)along, count - 2);
            var point = Vector3.Lerp(points[index], points[index + 1], along - index);
            var ahead = points[Mathf.Min(index + 3, count - 1)];
            var side = Vector3.Cross(Vector3.up, ahead - point);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.back;
            position = point + side.normalized * 7f + Vector3.up * 2.5f;
            target = (ahead - point).sqrMagnitude > 1e-4f ? ahead : point;
        }

        // The orbit shot's target: the world's focus, moved to each world.
        private Vector3 Focus
        {
            get
            {
                var orbit = _shots[^1];
                return orbit && orbit.Target.TrackingTarget ? orbit.Target.TrackingTarget.position : Vector3.zero;
            }
        }
    }
}
