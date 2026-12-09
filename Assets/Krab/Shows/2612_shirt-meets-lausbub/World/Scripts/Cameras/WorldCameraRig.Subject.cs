using Unity.Cinemachine;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cameras
{
    // The subject shots: one Cinemachine camera of the rig's own, placed by script each frame to film the subject
    // (IWorldCameraSubject, the arrangement) or, without one, the world's focus. Around circles it from outside.
    public sealed partial class WorldCameraRig
    {
        private const float SubjectFieldOfView = 50f;

        private static readonly string[] SubjectShotNames = { "Around" };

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
            var beats = (float)beat;
            // Around the whole from outside, a little above.
            var angle = beats * 2f + _subjectPhase * 360f;
            var target = center;
            var position = center + Quaternion.Euler(15f, angle, 0f) * Vector3.back * (extent * 1.5f + 6f);

            var forward = target - position;
            var rotation = forward.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(forward, Vector3.up)
                : _subjectShot.transform.rotation;
            _subjectShot.transform.SetPositionAndRotation(position, rotation);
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
