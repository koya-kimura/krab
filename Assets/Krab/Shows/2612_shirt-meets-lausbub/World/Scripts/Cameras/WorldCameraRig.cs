using System;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cameras
{
    /// <summary>
    /// Picks one Cinemachine shot at a time and drives every shot from the beat. Dolly shots travel each world's path
    /// (each at its own height, angle and pace); the orbit shot circles the whole world from outside; the subject
    /// shots film one thing up close (<see cref="IWorldCameraSubject"/>, the arrangement, else the focus). Shots change
    /// with a cut (or a blend), and a shot may jump to another point of its own motion at once; both by hand or every
    /// few beats on the beat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class WorldCameraRig : MonoBehaviour, ISettingsTarget
    {
        private const string MidiPrefix = "World.Arbor.Camera.";
        private const float BeatsPerBar = 4f;
        private const int ActivePriority = 10;
        private const int WalkShot = 0;
        private const int AutoLitMode = 3;

        private static readonly string[] SwitchNames = { "カット", "なめらか" };
        private static readonly int[] AutoBeats = { 1, 2, 4, 8, 16, 32 };
        private static readonly string[] AutoBeatNames = { "1拍", "2拍", "4拍", "8拍", "16拍", "32拍" };
        // ライト: a shot with the hung lights (LitShot), another of them each time.
        private static readonly string[] AutoModeNames = { "ショット", "時間", "両方", "ライト" };

        // Dolly shots first, in the order of the camera children; the last is the orbit.
        private static readonly ShotStyle[] Styles =
        {
            new("Walk", 2.5f, 0f, 0f, 55f, 1f),
            new("Low", 0.6f, -22f, 0f, 75f, 0.7f),
            new("Truck", 4f, 0f, 90f, 40f, 0.6f),
            new("Canopy", 32f, 30f, 0f, 50f, 0.5f, true),
            new("Orbit", 0f, 0f, 0f, 45f, 1f, true)
        };

        [Tooltip("The world being filmed: a component that is an IWorldStage (the forest, the city).")]
        [FormerlySerializedAs("_forest")]
        [SerializeField] private MonoBehaviour _stage;
        [SerializeField] private CinemachineCamera[] _shots = Array.Empty<CinemachineCamera>();

        private readonly PrefsInt _shot = new("Arbor Camera Shot", 0);
        private readonly PrefsFloat _loopBeats = new("Arbor Camera Loop Beats", 256f);
        private readonly PrefsFloat _zoom = new("Arbor Camera Zoom", 1f);
        private readonly PrefsFloat _heightOffset = new("Arbor Camera Height Offset", 0f);
        private readonly PrefsFloat _tiltOffset = new("Arbor Camera Tilt Offset", 0f);
        private readonly PrefsFloat _dutch = new("Arbor Camera Dutch", 0f);
        // Degrees a beat the picture keeps turning by, on top of Dutch; the same angle carries over every cut.
        private readonly PrefsFloat _roll = new("Arbor Camera Roll", 0f);
        private readonly PrefsFloat _noise = new("Arbor Camera Noise", 0.4f);
        private readonly PrefsInt _switch = new("Arbor Camera Switch", 0);
        private readonly PrefsFloat _blendSeconds = new("Arbor Camera Blend Seconds", 2f);
        // Whether the camera changes by itself, apart from how often (_autoEvery) and what (_autoMode).
        private readonly PrefsBool _autoOn = new("Arbor Camera Auto On", false);
        private readonly PrefsInt _autoEvery = new("Arbor Camera Auto Every", 2);
        // Before: the interval with オフ first (0 off, 1 = 1拍 …); moved into the two above once, then left at 0.
        private readonly PrefsInt _autoBeats = new("Arbor Camera Auto Beats", 0);
        private readonly PrefsInt _autoMode = new("Arbor Camera Auto Mode", 2);
        private readonly PrefsFloat _orbitDistance = new("Arbor Camera Orbit Distance", 1.3f);
        private readonly PrefsFloat _orbitElevation = new("Arbor Camera Orbit Elevation", 12f);
        private readonly PrefsFloat _orbitDegreesPerBeat = new("Arbor Camera Orbit Degrees Per Beat", 1f);

        private readonly WorldMidiActions _midi = new();
        private readonly System.Random _random = new();

        private float[] _pathPositions = Array.Empty<float>();
        private IBPMManager _bpmManager;
        private double _lastBeat;
        private long _autoStep = long.MinValue;
        private float _orbitDegrees;
        private CinemachineBrain _brain;
        private bool _frozen;
        private bool _wasNeutral;
        // The camera's own beats: they stop while it is frozen.
        private double _cameraBeat;
        // How far the roll has turned, shared by every shot.
        private float _rollAngle;

        private void Start()
        {
            MoveOldAuto();
            if (!_brain || _stage is not IWorldStage || _shots.Length != Styles.Length)
            {
                Debug.LogError($"{nameof(WorldCameraRig)} requires a {nameof(CinemachineBrain)}, an " +
                               $"{nameof(IWorldStage)} and {Styles.Length} shots.", this);
                enabled = false;
                return;
            }

            _pathPositions = new float[_shots.Length];
            _lastBeat = CurrentBeat();
            StartSubjectShot();
            RegisterMidi();
        }

        // Runs before the Brain's LateUpdate, so this frame's settings are what it blends.
        private void Update()
        {
            var beat = CurrentBeat();
            var beatDelta = (float)Math.Max(0.0, beat - _lastBeat);
            _lastBeat = beat;
            // Frozen: every shot stays where it is (no path, orbit, roll, shake or beat cuts) until let go.
            if (_frozen || Neutral) beatDelta = 0f;
            else UpdateAuto(beat);
            if (beatDelta <= 4f) _cameraBeat += beatDelta;
            // A jump of the clock (a new BPM base, a long freeze) does not turn it.
            if (beatDelta <= 4f) _rollAngle = Mathf.Repeat(_rollAngle + beatDelta * _roll.Get(), 360f);
            var dutch = Neutral ? 0f : _dutch.Get() + _rollAngle;

            // Into and out of the neutral view at once.
            var blendSeconds = _blendSeconds.Get();
            var cut = Neutral || _wasNeutral;
            _wasNeutral = Neutral;
            _brain.DefaultBlend = cut || _switch.Get() == 0 || blendSeconds <= 0f
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendSeconds);

            var active = ActiveShot;
            UpdateSubjectShot(_cameraBeat, active);
            var loopBeats = Mathf.Max(1f, _loopBeats.Get());
            for (var i = 0; i < _shots.Length; i++)
            {
                var shot = _shots[i];
                var style = Styles[i];
                shot.Priority = i == active ? ActivePriority : 0;
                shot.Lens.FieldOfView = style.FieldOfView;

                if (shot.TryGetComponent<CinemachineRecomposer>(out var recomposer))
                {
                    recomposer.Tilt = style.Tilt + (Neutral ? 0f : _tiltOffset.Get());
                    recomposer.Pan = style.Pan;
                    recomposer.Dutch = dutch;
                    recomposer.ZoomScale = Neutral ? 1f : Mathf.Max(0.05f, _zoom.Get());
                }

                if (shot.TryGetComponent<CinemachineBasicMultiChannelPerlin>(out var noise))
                    noise.AmplitudeGain = _frozen || Neutral ? 0f : _noise.Get();

                if (shot.TryGetComponent<CinemachineSplineDolly>(out var dolly))
                {
                    _pathPositions[i] = (_pathPositions[i] + beatDelta * style.Pace / loopBeats) % 1f;
                    dolly.CameraPosition = _pathPositions[i];
                    dolly.SplineOffset = new Vector3(0f,
                        style.Height * HeightScale + (Neutral ? 0f : _heightOffset.Get()), 0f);
                }

                if (shot.TryGetComponent<CinemachineOrbitalFollow>(out var orbit))
                {
                    _orbitDegrees = (_orbitDegrees + beatDelta * _orbitDegreesPerBeat.Get()) % 360f;
                    orbit.Radius = ((IWorldStage)_stage).AreaRadius * _orbitDistance.Get();
                    orbit.HorizontalAxis.Value = Mathf.Repeat(_orbitDegrees + 180f, 360f) - 180f;
                    orbit.VerticalAxis.Value = _orbitElevation.Get();
                }
            }
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            StopSubjectShot();
        }

        public CinemachineBrain Brain => _brain;

        /// <summary>True while the camera is held still.</summary>
        public bool Frozen
        {
            get => _frozen;
            set => _frozen = value;
        }

        /// <summary>
        /// The plain view to light by: the walking shot, still where it is, with none of the settings on top (zoom,
        /// height, tilt, dutch, roll, shake, beat cuts). The settings themselves are left as they are; let go, the
        /// shot set is back at once.
        /// </summary>
        public bool Neutral { get; set; }

        /// <summary>Holds the camera still, or lets it go on from where it stopped.</summary>
        public void ToggleFreeze() => _frozen = !_frozen;

        /// <summary>The world being filmed; must be an <see cref="IWorldStage"/>.</summary>
        public MonoBehaviour Stage
        {
            get => _stage;
            set => _stage = value;
        }

        public CinemachineCamera[] Shots
        {
            get => _shots;
            set => _shots = value;
        }

        public int ShotCount => Styles.Length + SubjectShotNames.Length;
        public int CurrentShot => ActiveShot;

        /// <summary>True on a shot that looks down from high above (Canopy, Orbit).</summary>
        public bool LooksDown => ActiveShot < Styles.Length && Styles[ActiveShot].FromAbove;

        /// <summary>True on a shot where lights hung at the top of the picture look wrong: from above, and Around.</summary>
        public bool HidesHungLights => LooksDown || ActiveShot >= Styles.Length;

        public float Zoom
        {
            get => _zoom.Get();
            set => _zoom.Set(value);
        }

        public float HeightOffset
        {
            get => _heightOffset.Get();
            set => _heightOffset.Set(value);
        }

        public float TiltOffset
        {
            get => _tiltOffset.Get();
            set => _tiltOffset.Set(value);
        }

        /// <summary>Scales each shot's own height above the path (0 keeps every shot on the path), per world.</summary>
        public float HeightScale { get; set; } = 1f;

        /// <summary>Back to no roll (Dutch alone); the speed stays.</summary>
        public void ResetRoll() => _rollAngle = 0f;

        public float Dutch
        {
            get => _dutch.Get();
            set => _dutch.Set(value);
        }

        public float Noise
        {
            get => _noise.Get();
            set => _noise.Set(value);
        }

        public float BlendSeconds
        {
            get => _blendSeconds.Get();
            set => _blendSeconds.Set(value);
        }

        public float LoopBeats
        {
            get => _loopBeats.Get();
            set => _loopBeats.Set(value);
        }

        public string ShotName(int index) =>
            index < Styles.Length ? Styles[index].Name : SubjectShotNames[index - Styles.Length];

        public void Select(int index) => SelectShot(Mathf.Clamp(index, 0, ShotCount - 1));

        public void Next() => NextShot();

        /// <summary>Cuts to another shot, picked at random.</summary>
        public void Shuffle() => CutToRandomShot();

        /// <summary>Cuts to another of the shots the hung lights show on (Walk, Low, Truck).</summary>
        public void ShuffleLit() => CutToRandomLitShot();

        /// <summary>Jumps the shot to another point of its motion at once.</summary>
        public void Jump() => JumpTime();

        public string SettingsTitle => "Arbor Camera";

        /// <summary>The keys of the cuts for the show console, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] CutLive => new[]
        {
            ("切り替え", new[] { "Arbor Camera Switch|切り替え", "Arbor Camera Blend Seconds|なめらかの秒" }),
            ("拍ごとに", new[]
            {
                "Arbor Camera Auto On|拍ごとに切り替える", "Arbor Camera Auto Every|間隔",
                "Arbor Camera Auto Mode|変えるもの"
            })
        };

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"Shot: {ShotName(ActiveShot)}"),
                ui.Choice("ショット", Enumerable.Range(0, ShotCount).Select(ShotName).ToArray(), () => ActiveShot,
                    SelectShot),
                ui.Choice(_switch, "切り替え", SwitchNames),
                ui.Slider(_blendSeconds, "なめらかの秒", 0f, 8f),
                ui.Toggle(_autoOn, "拍ごとに切り替える", MidiPrefix + "Auto", "Camera Auto On / Off"),
                ui.Choice(_autoEvery, "拍ごとに：間隔", AutoBeatNames),
                ui.Choice(_autoMode, "拍ごとに：変えるもの（時間は同じショットのまま動きの別の時点へ）", AutoModeNames),
                ui.Section("パッド（押すたびに）"),
                ui.Row(
                    ui.Button("次のショット", NextShot, MidiPrefix + "Next", "Camera Next Shot"),
                    ui.Button("静止", ToggleFreeze, MidiPrefix + "Freeze", "Camera Freeze"),
                    ui.Button("別のショットへ", CutToRandomShot, MidiPrefix + "Shuffle", "Camera Random Shot"),
                    ui.Button("ライトのショットへ", CutToRandomLitShot, MidiPrefix + "Lit Shuffle",
                        "Camera Random Lit Shot"),
                    ui.Button("時間を飛ばす", JumpTime, MidiPrefix + "Jump", "Camera Jump Time"),
                    ui.Button("ロールを戻す", ResetRoll, MidiPrefix + "Roll Reset", "Camera Roll Reset")),
                ui.Section("構図"),
                ui.Slider(_zoom, "Zoom (< 1 close, > 1 wide)", 0.3f, 2.5f),
                ui.Slider(_heightOffset, "Height Offset", -5f, 60f),
                ui.Slider(_tiltOffset, "Tilt Offset (- up, + down)", -45f, 45f),
                ui.Slider(_dutch, "Dutch (roll)", -45f, 45f),
                ui.Slider(_roll, "ロール（度／拍、カットをまたいで続く）", -90f, 90f),
                ui.Slider(_noise, "Handheld Noise", 0f, 3f),
                ui.Slider(_loopBeats, "Loop Beats (path once around)", 16f, 4096f),
                ui.Fold("Orbit",
                    ui.Slider(_orbitDistance, "Distance (x area)", 0.3f, 3f),
                    ui.Slider(_orbitElevation, "Elevation", -10f, 80f),
                    ui.Slider(_orbitDegreesPerBeat, "Degrees Per Beat", -10f, 10f)));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi, [Nullable] CinemachineBrain brain)
        {
            _brain = brain;
            _bpmManager = bpmManager;
            _midi.Bind(midi);
        }

        private int ActiveShot => Neutral ? WalkShot : Mathf.Clamp(_shot.Get(), 0, ShotCount - 1);

        // On every N-th beat (counted from beat 0, so it lands on the grid), a cut, a jump or either.
        private void UpdateAuto(double beat)
        {
            if (!_autoOn.Get())
            {
                _autoStep = long.MinValue;
                return;
            }

            var beats = AutoBeats[Mathf.Clamp(_autoEvery.Get(), 0, AutoBeats.Length - 1)];
            var step = (long)Math.Floor(beat / beats);
            if (_autoStep != long.MinValue && step != _autoStep)
            {
                var mode = Mathf.Clamp(_autoMode.Get(), 0, AutoModeNames.Length - 1);
                if (mode == AutoLitMode) CutToRandomLitShot();
                else if (mode == 0 || (mode == 2 && _random.NextDouble() < 0.5)) CutToRandomShot();
                else JumpTime();
            }

            _autoStep = step;
        }

        // The old interval (オフ first) as on/off and an interval, once (also when a build brings an old one back).
        private void MoveOldAuto()
        {
            var old = _autoBeats.Get();
            if (old <= 0) return;

            _autoOn.Set(true);
            _autoEvery.Set(Mathf.Clamp(old - 1, 0, AutoBeats.Length - 1));
            _autoBeats.Set(0);
        }

        private void SelectShot(int index)
        {
            var changed = index != ActiveShot;
            if (changed) Snap(index);
            _shot.Set(index);
        }

        private void NextShot() => SelectShot((ActiveShot + 1) % ShotCount);

        private void CutToRandomShot()
        {
            var index = _random.Next(ShotCount - 1);
            SelectShot(index >= ActiveShot ? index + 1 : index);
        }

        // Another of the shots the hung lights show on (Walk, Low, Truck); from any other shot, one of them.
        private void CutToRandomLitShot()
        {
            var active = ActiveShot;
            var others = 0;
            for (var i = 0; i < Styles.Length; i++)
            {
                if (LitShot(i) && i != active) others++;
            }

            if (others == 0) return;

            var pick = _random.Next(others);
            for (var i = 0; i < Styles.Length; i++)
            {
                if (!LitShot(i) || i == active) continue;
                if (pick-- > 0) continue;

                SelectShot(i);
                return;
            }
        }

        // A shot the hung lights show on (HidesHungLights is false there): a dolly shot that does not look down.
        private static bool LitShot(int index) => index < Styles.Length && !Styles[index].FromAbove;

        // The active shot to another point of its own motion, a quarter to three quarters of the way round, at once.
        private void JumpTime()
        {
            var active = ActiveShot;
            var offset = 0.25f + (float)_random.NextDouble() * 0.5f;
            if (active >= Styles.Length)
                _subjectPhase = (_subjectPhase + offset) % 1f;
            else if (active < _pathPositions.Length && _shots[active].TryGetComponent<CinemachineSplineDolly>(out _))
                _pathPositions[active] = (_pathPositions[active] + offset) % 1f;
            else
                _orbitDegrees = (_orbitDegrees + offset * 360f) % 360f;
            Snap(active);
        }

        // Forget where the shot was, so it lands on its new place this frame instead of gliding there (damping).
        private void Snap(int index)
        {
            if (index >= 0 && index < _shots.Length && _shots[index]) _shots[index].PreviousStateIsValid = false;
            if (index >= Styles.Length && _subjectShot) _subjectShot.PreviousStateIsValid = false;
        }

        // The world's beat, which stops while the world is frozen.
        private double CurrentBeat() => WorldClock.Beat(_bpmManager);

        private void RegisterMidi()
        {
            for (var i = 0; i < ShotCount; i++)
            {
                var index = i;
                _midi.Add(MidiPrefix + $"Shot.{index}", () => SelectShot(index));
            }

            _midi.Add(MidiPrefix + "Next", NextShot);
            _midi.Add(MidiPrefix + "Freeze", ToggleFreeze);
            _midi.Add(MidiPrefix + "Shuffle", CutToRandomShot);
            _midi.Add(MidiPrefix + "Lit Shuffle", CutToRandomLitShot);
            _midi.Add(MidiPrefix + "Jump", JumpTime);
            _midi.AddToggle(MidiPrefix + "Auto", () => _autoOn.Get(), value => _autoOn.Set(value));
            _midi.Add(MidiPrefix + "Roll Reset", ResetRoll);
        }

        private void UnregisterMidi()
        {
            _midi.Clear();
        }

        /// <summary>
        /// A shot's framing: height above the path, tilt (+ down), pan (+ right), lens and pace, and whether it looks
        /// down from high above (the canopy, the orbit high over the world).
        /// </summary>
        private readonly struct ShotStyle
        {
            public ShotStyle(string name, float height, float tilt, float pan, float fieldOfView, float pace,
                bool fromAbove = false)
            {
                FromAbove = fromAbove;
                Name = name;
                Height = height;
                Tilt = tilt;
                Pan = pan;
                FieldOfView = fieldOfView;
                Pace = pace;
            }

            public string Name { get; }

            public float Height { get; }

            public float Tilt { get; }

            public float Pan { get; }

            public float FieldOfView { get; }

            public float Pace { get; }

            public bool FromAbove { get; }
        }
    }
}
