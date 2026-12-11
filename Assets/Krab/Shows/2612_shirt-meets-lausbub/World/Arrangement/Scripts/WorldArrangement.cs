using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    /// <summary>
    /// Takes things of the world out of their order (cars and buses, fish, small things, trees, animals, buildings)
    /// and floats them in front of the camera, placed by one of <see cref="ArrangementSamplers"/> (one, a row,
    /// a circle, a grid), each tumbling on its own. They are
    /// held in front of the camera (its distance ahead, turned with it), so they stay put on the screen, and drawn
    /// over the world like a layer on top (their depth pulled near, WorldOverlay.hlsl). On the subject shots of
    /// <see cref="WorldCameraRig"/> they are left in the world where they were, for the rig to film, still drawn over
    /// the world (nothing of it hides them); back on another shot they follow the camera again. Drawn with the world's own shaders, so they keep their look; their ids
    /// (<see cref="WorldCutoutIds.Arranged"/> on) put them all in the subject layer.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class WorldArrangement : MonoBehaviour, IWorldCutoutSubjects, IWorldCameraSubject
    {
        private const string PieceShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece";
        private const string LifeShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/LakeLife";
        private const string BuildingShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylineBuilding";
        // Their depth, nearest to farthest, is squeezed between these many times the camera's near plane.
        private const float OverlayNear = 1.2f;
        private const float OverlayFar = 2.5f;
        // The lens the things are drawn through while held (the walking shot's), whatever the camera's.
        private const float ReferenceFieldOfView = 55f;
        // Each kind's ids from WorldCutoutIds.Arranged; ranges of more than MaxCount each.
        private const int IdRange = 400;
        // How far ahead of the camera the middle is held (m).
        private const float AheadDistance = 40f;
        // Around's camera (WorldCameraRig.Subject.cs): its lens, and how far out it stands: extent * scale + margin.
        private const float AroundFieldOfView = 50f;
        private const float AroundExtentScale = 1.5f;
        private const float AroundMargin = 6f;

        // Referenced so player builds include them.
        [SerializeField] private Shader _pieceShader;
        [SerializeField] private Shader _lifeShader;
        [SerializeField] private Shader _buildingShader;
        private WorldZones _zones;

        private readonly List<Pose> _poses = new();
        private readonly List<Thing> _things = new();
        private readonly List<Vector3> _positions = new();

        private Camera _camera;
        private SkylineCity _city;
        private LakeWater _lake;
        private ArborForest _forest;
        private ArborFauna _fauna;
        private WorldCameraRig _rig;
        // Held in front of the camera; dropped and still falling; dropped and landed (see WorldArrangement.Drop.cs).
        private ArrangementCopySet _held;
        private ArrangementCopySet _falling;
        private ArrangementCopySet _landed;
        private IBPMManager _bpmManager;

        private Pose _frame;
        private bool _hasFrame;
        private float _nearest;
        private float _farthest;
        private float _extent;
        private float _spacing;
        private bool _drawn;
        private double _flowDone;
        private double _flowBeat = double.NaN;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _city = GetComponent<SkylineCity>();
            _lake = GetComponent<LakeWater>();
            _forest = GetComponent<ArborForest>();
            _fauna = GetComponent<ArborFauna>();
        }

        private void Start()
        {
            // A saved layout from the longer list is off.
            if (_layout.Get() < 0 || _layout.Get() > ArrangementSamplers.All.Length) _layout.Set(0);
            var piece = FindShader(_pieceShader, PieceShaderName);
            var life = FindShader(_lifeShader, LifeShaderName);
            var building = FindShader(_buildingShader, BuildingShaderName);
            if (!piece || !life || !building)
            {
                enabled = false;
                return;
            }

            _held = new ArrangementCopySet(piece, life, building, _forest, _fauna, WorldCutoutIds.Arranged, IdRange);
            _falling = new ArrangementCopySet(piece, life, building, _forest, _fauna, WorldCutoutIds.Falling,
                FallingIdRange);
            _landed = new ArrangementCopySet(piece, life, building, _forest, _fauna, WorldCutoutIds.Dropped,
                DroppedIdRange);
            // Fading where they were held, among the falling ones' ids (the ranges are full).
            _stuckCopies = new ArrangementCopySet(piece, life, building, _forest, _fauna, WorldCutoutIds.Falling,
                FallingIdRange);
            CreateGround();

            _rig = _zones ? _zones.Rig : null;
            RegisterMidi();
        }

        private void OnEnable()
        {
            CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
        }

        private void OnDisable()
        {
            CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
            _drawn = false;
        }

        private void Update()
        {
            var beat = CurrentBeat();
            UpdateAuto(beat);
            UpdateCycle(beat);
            UpdateFlow(beat);
            if (!IsOn) _hasFrame = false;
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            DestroyDropped();
            _held?.Dispose();
            _falling?.Dispose();
            _landed?.Dispose();
            _stuckCopies?.Dispose();
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi, [Nullable] WorldZones zones)
        {
            _zones = zones;
            _bpmManager = bpmManager;
            _midi.Bind(midi);
        }

        public Shader PieceShader
        {
            get => _pieceShader;
            set => _pieceShader = value;
        }

        public Shader LifeShader
        {
            get => _lifeShader;
            set => _lifeShader = value;
        }

        public Shader BuildingShader
        {
            get => _buildingShader;
            set => _buildingShader = value;
        }

        /// <summary>Its camera rig, whose subject shots leave the arrangement in the world.</summary>
        public WorldZones Zones => _zones;

        /// <summary>
        /// Where the arrangement's middle is this frame and how it is turned, for the stage lights: held in front of
        /// the given camera, or where it was left during a subject shot. False while it is off.
        /// </summary>
        public bool TryGetStage(Transform view, out Pose stage)
        {
            stage = default;
            if (!IsOn || !enabled) return false;

            var held = !_rig || !_rig.FilmsSubject;
            stage = held || !_hasFrame
                ? new Pose(view.position + view.forward * Ahead, view.rotation)
                : _frame;
            return true;
        }

        public bool HasSubject => _drawn && _positions.Count > 0;

        /// <summary>Nothing of it drawn for now (held, falling or stuck), whatever the settings say.</summary>
        public bool Hidden { get; set; }

        /// <summary>Where the arranged objects are this frame (world space); empty while the arrangement is off.</summary>
        public IReadOnlyList<Vector3> Positions => _drawn ? _positions : System.Array.Empty<Vector3>();
        public Vector3 SubjectCenter => _frame.position;

        /// <summary>
        /// How far Around's camera is to stand out, given as a reach: it stands (reach * 1.5 + 6) away, which is
        /// worked backwards from the distance at which its lens shows the arrangement as big as the held lens does
        /// (the held distance, seen through ReferenceFieldOfView), so a cut to Around keeps its size.
        /// </summary>
        public float SubjectExtent
        {
            get
            {
                var zoom = _rig ? Mathf.Max(0.05f, _rig.Zoom) : 1f;
                var fieldOfView = Mathf.Clamp(AroundFieldOfView * zoom, 5f, 150f);
                var distance = Ahead * Mathf.Tan(ReferenceFieldOfView * 0.5f * Mathf.Deg2Rad) /
                               Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
                return Mathf.Max(0f, (distance - AroundMargin) / AroundExtentScale);
            }
        }

        public void DrawIds(RasterCommandBuffer commands)
        {
            if (_droppedDrawn)
            {
                _falling.DrawIds(commands);
                _landed.DrawIds(commands);
            }

            if (_stuckDrawn) _stuckCopies.DrawIds(commands);

            if (_drawn) _held.DrawIds(commands);
        }

        // After the brain has moved the camera this frame, so the arrangement keeps to where it looks now.
        private void OnCameraUpdated(CinemachineBrain brain)
        {
            if (!brain || brain.gameObject != gameObject || _held == null) return;

            if (Hidden)
            {
                _drawn = _droppedDrawn = _stuckDrawn = false;
                return;
            }

            UpdateKeyLight(_camera.transform);
            DrawDropped();
            DrawStuck();
            _drawn = IsOn;
            if (!_drawn) return;

            // Held by the camera, or left where it was while a subject shot films it.
            var view = _camera.transform;
            var held = !_rig || !_rig.FilmsSubject;
            if (held || !_hasFrame)
            {
                _frame = new Pose(view.position + view.forward * Ahead, view.rotation);
                _hasFrame = true;
            }

            // Drawn over the world either way: left in the world for a subject shot (Around), buildings between the
            // camera and them would hide them otherwise. Only held, through the held lens.
            Arrange(CurrentBeat(), view);
            Draw(OverlayDepth(), held ? 1f : 0f);
        }

        // The straight map of clip depth that takes the copies' depths (nearest to farthest, a whole length of room
        // each side) into a slab just past the near plane: in front of all but the world's nearest few tens of
        // centimetres. Worked out with the camera's own projection, so it holds whichever way the depth runs.
        private Vector4 OverlayDepth()
        {
            var projection = GL.GetGPUProjectionMatrix(_camera.projectionMatrix, true);
            var near = Mathf.Max(_camera.nearClipPlane, 0.01f);
            var nearest = Mathf.Max(_nearest, near * 1.01f);
            var farthest = Mathf.Max(_farthest, nearest + 0.01f);
            var from = Depth(nearest);
            var span = Depth(farthest) - from;
            if (Mathf.Abs(span) < 1e-9f) return new Vector4(1f, 0f, 0f, 0f);

            var to = Depth(near * OverlayNear);
            var scale = (Depth(near * OverlayFar) - to) / span;
            return new Vector4(1f, 0f, scale, to - scale * from);

            // z / w of a point this far ahead.
            float Depth(float distance) => (-projection.m22 * distance + projection.m23) / distance;
        }

        // How far ahead the middle is. Held, they are drawn through a lens of ReferenceFieldOfView whatever the
        // camera's (WorldOverlay.hlsl), so every shot and zoom shows them the same: a cut is a match cut.
        private static float Ahead => AheadDistance;

        // How wide the camera sees at the arrangement's distance.
        private float FrameWidth()
        {
            var height = 2f * Ahead * Mathf.Tan(ReferenceFieldOfView * 0.5f * Mathf.Deg2Rad);
            return height * Mathf.Max(1f, _camera.aspect);
        }

        // The things and their poses, all again each frame (a few hundred at most), so every setting shows at once.
        private void Arrange(double beat, Transform view)
        {
            if (_city)
            {
                _held.Buildings.Use(_city.Boxes);
                _falling.Buildings.Use(_city.Boxes);
                _landed.Buildings.Use(_city.Boxes);
            }

            var count = Mathf.Clamp(_count.Get(), 1, MaxCount);
            var random = new System.Random(_seed);
            var objects = Objects;
            var scale = Mathf.Max(0.05f, _size.Get());
            _things.Clear();
            _spacing = 0f;
            for (var i = 0; i < count; i++)
            {
                var thing = Thing.Pick(objects, random, scale, this);
                _things.Add(thing);
                _spacing = Mathf.Max(_spacing, thing.Length);
            }

            _poses.Clear();
            var sampler = ArrangementSamplers.All[Layout - 1];
            sampler.Sample(new ArrangementShape(count, Mathf.Max(0.1f, _radius.Get()), _spacing, (float)_flowDone,
                BaseSize, FrameWidth()), _poses);

            var beats = (float)beat;
            var tumble = _tumble.Get();
            // Standing facing the camera turns the layout's level up into the frame, and the turning with it.
            var facing = _facing.Get() == 1 ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            var flip = FlipTurn();
            var appear = AppearScale(beat);
            var shown = Mathf.Min(_things.Count, _poses.Count);
            ClearCopies();
            _positions.Clear();
            _extent = 1f;
            _nearest = float.MaxValue;
            _farthest = 0f;
            _now.Clear();
            _placed.Clear();
            for (var i = 0; i < shown; i++)
            {
                var thing = appear < 1f ? _things[i].Scaled(appear) : _things[i];
                _things[i] = thing;
                var pose = _poses[i];
                var offset = pose.position;
                var local = flip * (facing * offset);
                var position = _frame.position + _frame.rotation * local;
                var localTurn = flip * facing * pose.rotation *
                                Quaternion.AngleAxis(beats * tumble * thing.TumbleRate, thing.Axis);
                var turn = _frame.rotation * localTurn;
                Remember(local, localTurn);
                _positions.Add(position);
                _extent = Mathf.Max(_extent, offset.magnitude + thing.Length * 0.5f);
                var ahead = Vector3.Dot(position - view.position, view.forward);
                _nearest = Mathf.Min(_nearest, ahead - thing.Length);
                _farthest = Mathf.Max(_farthest, ahead + thing.Length);
                thing.AddTo(_held, position, turn);
                _placed.Add((thing, position, turn));
            }

            AddTrail(beat, view);
        }

        // The flow goes on by the beats since the last frame, so changing its speed never jumps the objects; a jump
        // of the clock (a new BPM base, a long freeze) is not counted. Not wrapped.
        private void UpdateFlow(double beat)
        {
            var delta = double.IsNaN(_flowBeat) ? 0.0 : beat - _flowBeat;
            _flowBeat = beat;
            if (delta <= 0.0 || delta > 4.0) return;

            UpdateFlip(delta);

            _flowDone += delta * _flow.Get() / FlowBeats;
        }

        private void ClearCopies() => _held.Clear();

        private void Draw(Vector4 look, float lens)
        {
            var bounds = new Bounds(_frame.position, Vector3.one * (_extent * 2f + _spacing * 2f));
            _held.Draw(_camera, gameObject.layer, bounds, look, lens, _city, _lake);
        }

        private Shader FindShader(Shader assigned, string shaderName)
        {
            var shader = assigned ? assigned : Shader.Find(shaderName);
            if (shader) return shader;

            Debug.LogError($"{nameof(WorldArrangement)} could not find the shader {shaderName}.", this);
            return null;
        }

        // The world's beat, which stops while the world is frozen.
        private double CurrentBeat() => WorldClock.Beat(_bpmManager);
    }
}
