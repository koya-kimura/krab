using System;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using Pose = Krab.Labs.Camerawork.CameraworkShot.Pose;

namespace Krab.Labs.Camerawork
{
    /// <summary>
    /// Points this camera at one of the subjects by the textbook terms: a size (long, middle, close-up), an angle
    /// (eye level, high, low), a camera move repeated back and forth, a handheld shake, and cut sequences that join
    /// two shots. Every choice is a setting in the UI with its meaning next to it (<see cref="CameraworkTerms"/>).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Camerawork")]
    public sealed partial class CameraworkRig : MonoBehaviour, IUiTarget
    {
        private const float HighElevation = 50f;
        private const float LowElevation = -25f;
        private const float CutSeconds = 3f;
        private const float MatchAimHeight = 1.5f;
        private const float MatchFrameHeight = 3.2f;
        private const float MinPeriod = 1f;

        [SerializeField] private Subject[] _subjects = Array.Empty<Subject>();

        private readonly PrefsInt _subject = new("Camerawork Subject", 0);
        private readonly PrefsInt _size = new("Camerawork Size", (int)ShotSize.Middle);
        private readonly PrefsInt _angle = new("Camerawork Angle", (int)ShotAngle.EyeLevel);
        private readonly PrefsFloat _heading = new("Camerawork Heading", 20f);
        private readonly PrefsFloat _fieldOfView = new("Camerawork Field Of View", 40f);
        private readonly PrefsInt _move = new("Camerawork Move", (int)CameraMove.None);
        private readonly PrefsFloat _moveAmount = new("Camerawork Move Amount", 0.6f);
        private readonly PrefsFloat _movePeriod = new("Camerawork Move Period", 8f);
        private readonly PrefsFloat _handheld = new("Camerawork Handheld", 0f);
        private readonly PrefsFloat _blendSeconds = new("Camerawork Blend Seconds", 0f);

        private Camera _camera;
        private Pose _base;
        private Vector3 _aim;
        private bool _hasBase;
        private int _lastStep;
        private float _moveTime;
        private CutSequence _sequence;
        private float _sequenceTime;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            if (_subjects.Length == 0) return;

            var deltaTime = Time.deltaTime;
            _moveTime += deltaTime;
            _sequenceTime += deltaTime;

            // A sequence cuts on its own, whatever the blend.
            var (target, aim, cut) = SequenceShot();
            var blend = _blendSeconds.Get();
            var t = !_hasBase || cut || blend <= 0f ? 1f : 1f - Mathf.Exp(-deltaTime * 4f / blend);
            _base = CameraworkShot.Blend(_base, target, t);
            _aim = Vector3.Lerp(_aim, aim, t);
            _hasBase = true;

            var period = Mathf.Max(_movePeriod.Get(), MinPeriod);
            var swing = Mathf.Sin(_moveTime / period * Mathf.PI * 2f);
            var pose = CameraworkShot.Move(_base, _aim, (CameraMove)_move.Get(), swing, _moveTime / period,
                Mathf.Clamp01(_moveAmount.Get()));
            pose = CameraworkShot.Handheld(pose, Time.time, _handheld.Get());

            transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            _camera.fieldOfView = pose.FieldOfView;
        }

        public Subject[] Subjects
        {
            get => _subjects;
            set => _subjects = value;
        }

        private ShotSize Size => (ShotSize)Mathf.Clamp(_size.Get(), 0, 2);
        private ShotAngle Angle => (ShotAngle)Mathf.Clamp(_angle.Get(), 0, 2);
        private int SubjectIndex => Mathf.Clamp(_subject.Get(), 0, _subjects.Length - 1);

        // The shot the settings or the playing sequence ask for, the point it looks at, and whether it just cut.
        private (Pose shot, Vector3 aim, bool cut) SequenceShot()
        {
            var step = Mathf.FloorToInt(_sequenceTime / CutSeconds);
            var cut = step != _lastStep;
            _lastStep = step;
            switch (_sequence)
            {
                case CutSequence.LongToCloseUp:
                    var (shot, aim) = Framed(_subjects[SubjectIndex], step % 2 == 0 ? ShotSize.Long : ShotSize.CloseUp,
                        Angle);
                    return (shot, aim, cut);
                case CutSequence.MatchCut:
                    // The trunk and the pillar at the same place in the frame: only the world around them changes.
                    var subject = FindSubject(step % 2 == 0 ? SubjectKind.Tree : SubjectKind.Pillar);
                    var trunk = subject.Target.position + Vector3.up * MatchAimHeight;
                    return (CameraworkShot.Frame(trunk, MatchFrameHeight, 0f, Heading(subject), _fieldOfView.Get()),
                        trunk, cut);
                default:
                    var (framed, framedAim) = Framed(_subjects[SubjectIndex], Size, Angle);
                    return (framed, framedAim, false);
            }
        }

        private (Pose shot, Vector3 aim) Framed(Subject subject, ShotSize size, ShotAngle angle)
        {
            var height = subject.Height;
            // The height in the frame and where it centers, as fractions of the subject's height: a long shot takes
            // in at least 14 m of the place around, a middle shot gives the subject half the frame, a close-up the
            // top fifth of it (the face).
            var (aimHeight, frameHeight) = size switch
            {
                ShotSize.Long => (0.5f, Mathf.Max(height * 3f, 14f) / height),
                ShotSize.CloseUp => (0.92f, 0.2f),
                _ => (0.5f, 2f)
            };
            var elevation = angle switch
            {
                ShotAngle.High => HighElevation,
                ShotAngle.Low => LowElevation,
                _ => 0f
            };
            var aim = subject.Target.position + Vector3.up * (height * aimHeight);
            return (CameraworkShot.Frame(aim, height * frameHeight, elevation, Heading(subject), _fieldOfView.Get()),
                aim);
        }

        private float Heading(Subject subject) => subject.Target.eulerAngles.y + _heading.Get();

        private Subject FindSubject(SubjectKind kind)
        {
            foreach (var subject in _subjects)
                if (subject.Kind == kind)
                    return subject;

            return _subjects[0];
        }

        private void Play(CutSequence sequence)
        {
            _sequence = sequence;
            _sequenceTime = 0f;
        }

        public enum SubjectKind
        {
            Person = 0,
            Tree = 1,
            Pillar = 2,
            Tower = 3
        }

        /// <summary>Something to film: where it stands (facing its forward) and how tall it is.</summary>
        [Serializable]
        public sealed class Subject
        {
            [SerializeField] private SubjectKind _kind;
            [SerializeField] private Transform _target;
            [SerializeField] private float _height = 1.75f;

            public Subject(SubjectKind kind, Transform target, float height)
            {
                _kind = kind;
                _target = target;
                _height = height;
            }

            public SubjectKind Kind => _kind;
            public Transform Target => _target;
            public float Height => _height;
        }
    }
}
