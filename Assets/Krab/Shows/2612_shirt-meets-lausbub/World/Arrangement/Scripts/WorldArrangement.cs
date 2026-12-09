using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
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
    /// and floats them in front of the camera, placed by one of <see cref="ArrangementSamplers"/> (a circle, a wave,
    /// a helix, a row, a grid, a ball, a tower, scattered), turning together and each tumbling on its own. They are
    /// held in front of the camera (its distance ahead, turned with it), so they stay put on the screen, and drawn
    /// over the world like a layer on top (their depth pulled near, WorldOverlay.hlsl). On the subject shots of
    /// <see cref="WorldCameraRig"/> they are left in the world where they were, for the rig to film; back on another
    /// shot they follow the camera again. Drawn with the world's own shaders, so they keep their look; their ids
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
        // Held in front, they take the fog of this share of their distance: a layer on top, clear of the world's.
        private const float OverlayFog = 0.15f;
        // Each kind's ids from WorldCutoutIds.Arranged; ranges of more than MaxCount each.
        private const int IdRange = 400;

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
        private Material _pieceMaterial;
        private Material _lifeMaterial;
        private Material _buildingMaterial;
        private PieceCopies _vehicles;
        private PieceCopies _pieces;
        private LifeCopies _life;
        private BuildingCopies _buildings;
        private ArborForest.Copies _trees;
        private ArborFauna.Copies _animals;
        private IBPMManager _bpmManager;
        private static readonly int OverlayDepthId = Shader.PropertyToID("_OverlayDepth");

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
            _pieceMaterial = CreateMaterial(_pieceShader, PieceShaderName);
            _lifeMaterial = CreateMaterial(_lifeShader, LifeShaderName);
            _buildingMaterial = CreateMaterial(_buildingShader, BuildingShaderName);
            if (!_pieceMaterial || !_lifeMaterial || !_buildingMaterial)
            {
                enabled = false;
                return;
            }

            const int ids = WorldCutoutIds.Arranged;
            _vehicles = new PieceCopies(_pieceMaterial, ids);
            _pieces = new PieceCopies(_pieceMaterial, ids + IdRange);
            _life = new LifeCopies(_lifeMaterial, ids + IdRange * 2);
            _buildings = new BuildingCopies(_buildingMaterial, ids + IdRange * 3);
            if (_forest) _trees = new ArborForest.Copies(_forest, ids + IdRange * 4);
            if (_fauna) _animals = new ArborFauna.Copies(_fauna, ids + IdRange * 5);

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
            UpdateFlow(beat);
            if (!IsOn) _hasFrame = false;
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            _vehicles?.Dispose();
            _pieces?.Dispose();
            _life?.Dispose();
            _buildings?.Dispose();
            _trees?.Dispose();
            _animals?.Dispose();
            Destroy(_pieceMaterial);
            Destroy(_lifeMaterial);
            Destroy(_buildingMaterial);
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
                ? new Pose(view.position + view.forward * Mathf.Max(1f, _distance.Get()), view.rotation)
                : _frame;
            return true;
        }

        public bool HasSubject => _drawn && _positions.Count > 0;
        public Vector3 SubjectCenter => _frame.position;
        public float SubjectExtent => _extent;

        public void DrawIds(RasterCommandBuffer commands)
        {
            if (!_drawn) return;

            _vehicles.DrawIds(commands);
            _pieces.DrawIds(commands);
            _life.DrawIds(commands);
            _buildings.DrawIds(commands);
            _trees?.DrawIds(commands);
            _animals?.DrawIds(commands);
        }

        // After the brain has moved the camera this frame, so the arrangement keeps to where it looks now.
        private void OnCameraUpdated(CinemachineBrain brain)
        {
            if (!brain || brain.gameObject != gameObject || !_pieceMaterial) return;

            _drawn = IsOn;
            if (!_drawn) return;

            // Held by the camera, or left where it was while a subject shot films it.
            var view = _camera.transform;
            var held = !_rig || !_rig.FilmsSubject;
            if (held || !_hasFrame)
            {
                _frame = new Pose(view.position + view.forward * Mathf.Max(1f, _distance.Get()), view.rotation);
                _hasFrame = true;
            }

            Arrange(CurrentBeat(), view);
            Draw(held ? OverlayDepth() : Vector4.zero);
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
            if (Mathf.Abs(span) < 1e-9f) return Vector4.zero;

            var to = Depth(near * OverlayNear);
            var scale = (Depth(near * OverlayFar) - to) / span;
            return new Vector4(scale, to - scale * from, OverlayFog, 1f);

            // z / w of a point this far ahead.
            float Depth(float distance) => (-projection.m22 * distance + projection.m23) / distance;
        }

        // How wide the camera sees at the arrangement's distance.
        private float FrameWidth()
        {
            var height = 2f * Mathf.Max(1f, _distance.Get()) * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return height * Mathf.Max(1f, _camera.aspect);
        }

        // The things and their poses, all again each frame (a few hundred at most), so every setting shows at once.
        private void Arrange(double beat, Transform view)
        {
            if (_city) _buildings.Use(_city.Boxes);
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
            ArrangementSamplers.All[Layout - 1]
                .Sample(new ArrangementShape(count, Mathf.Max(1f, _radius.Get()), _spacing, _seed, (float)_flowDone,
                    Mathf.Max(1f, _distance.Get()), FrameWidth()), _poses);

            var beats = (float)beat;
            var spin = Quaternion.Euler(0f, beats * _spin.Get(), 0f);
            var tumble = _tumble.Get();
            var bob = _float.Get();
            // Standing facing the camera turns the layout's level up into the frame, and the turning with it.
            var facing = _facing.Get() == 1 ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            var flip = FlipTurn();
            var shown = Mathf.Min(_things.Count, _poses.Count);
            ClearCopies();
            _positions.Clear();
            _extent = 1f;
            _nearest = float.MaxValue;
            _farthest = 0f;
            _now.Clear();
            for (var i = 0; i < shown; i++)
            {
                var thing = _things[i];
                var pose = _poses[i];
                var offset = spin * pose.position;
                var lift = Mathf.Sin(beats * Mathf.PI * 0.5f + thing.Phase * 6.28f) * bob -
                           Sink(i, shown, beats, Mathf.Max(thing.Length * 2f, _spacing * 1.5f));
                var local = flip * (facing * offset + Vector3.up * lift);
                var position = _frame.position + _frame.rotation * local;
                var localTurn = flip * facing * spin * pose.rotation * Flap(i, shown, beats) *
                                Quaternion.AngleAxis(beats * tumble * thing.TumbleRate, thing.Axis);
                var turn = _frame.rotation * localTurn;
                Remember(local, localTurn);
                _positions.Add(position);
                _extent = Mathf.Max(_extent, offset.magnitude + thing.Length * 0.5f);
                var ahead = Vector3.Dot(position - view.position, view.forward);
                _nearest = Mathf.Min(_nearest, ahead - thing.Length);
                _farthest = Mathf.Max(_farthest, ahead + thing.Length);
                thing.AddTo(this, position, turn);
            }

            AddTrail(beat, view);
        }

        // The flow goes on by the beats since the last frame, so changing its speed never jumps the objects; a jump
        // of the clock (a new BPM base, a long freeze) is not counted. Not wrapped: the ball and the drift move on
        // at speeds of their own.
        private void UpdateFlow(double beat)
        {
            var delta = double.IsNaN(_flowBeat) ? 0.0 : beat - _flowBeat;
            _flowBeat = beat;
            if (delta <= 0.0 || delta > 4.0) return;

            UpdateFlip(delta);

            _flowDone += delta * _flow.Get() / FlowBeats;
        }

        private void ClearCopies()
        {
            _vehicles.Clear();
            _pieces.Clear();
            _life.Clear();
            _buildings.Clear();
            _trees?.Clear();
            _animals?.Clear();
        }

        private void Draw(Vector4 overlayDepth)
        {
            var bounds = new Bounds(_frame.position, Vector3.one * (_extent * 2f + _spacing * 2f));
            var layer = gameObject.layer;
            if (_city)
            {
                _city.ApplyLook(_pieceMaterial);
                _city.ApplyLook(_buildingMaterial);
            }

            if (_lake) _lake.ApplyLook(_lifeMaterial);
            _pieceMaterial.SetVector(OverlayDepthId, overlayDepth);
            _lifeMaterial.SetVector(OverlayDepthId, overlayDepth);
            _buildingMaterial.SetVector(OverlayDepthId, overlayDepth);
            if (_trees != null) _trees.OverlayDepth = overlayDepth;
            if (_animals != null) _animals.OverlayDepth = overlayDepth;
            _vehicles.Draw(_camera, layer, bounds);
            _pieces.Draw(_camera, layer, bounds);
            _life.Draw(_camera, layer, bounds);
            _buildings.Draw(_camera, layer, bounds);
            _trees?.Draw(_camera, layer, bounds);
            _animals?.Draw(_camera, layer, bounds);
        }

        private Material CreateMaterial(Shader assigned, string shaderName)
        {
            var shader = assigned ? assigned : Shader.Find(shaderName);
            if (shader) return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            Debug.LogError($"{nameof(WorldArrangement)} could not find the shader {shaderName}.", this);
            return null;
        }

        // The world's beat, which stops while the world is frozen.
        private double CurrentBeat() => WorldClock.Beat(_bpmManager);
    }
}
