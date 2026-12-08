using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cameras;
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
    /// placed again in front of the camera when turned on, on each cut of <see cref="ArborCameraRig"/> to a shot of
    /// its own, and by hand; the rig's subject shots film them. While shown, the moving originals (cars, fish,
    /// animals) are hidden. Drawn with the world's own shaders, so they keep their look and their cutout ids.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class WorldArrangement : MonoBehaviour, IWorldCutoutSubjects, IArborCameraSubject
    {
        private const string PieceShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece";
        private const string LifeShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/LakeLife";
        private const string BuildingShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylineBuilding";
        // Placed again when the camera is this far past the arrangement's reach (after a move to another world).
        private const float LostDistance = 4f;

        // Fish, rocks and weed take ids after the lake's own life; tubs and boxes those of the old bathhouse.
        private const int LifeIdBase = WorldCutoutIds.Sea + 2000;

        // Referenced so player builds include them.
        [SerializeField] private Shader _pieceShader;
        [SerializeField] private Shader _lifeShader;
        [SerializeField] private Shader _buildingShader;
        [SerializeField] private WorldZones _zones;

        private readonly List<Pose> _poses = new();
        private readonly List<Thing> _things = new();
        private readonly List<Vector3> _positions = new();

        private Camera _camera;
        private SkylineCity _city;
        private SkylineTraffic _traffic;
        private LakeWater _lake;
        private ArborForest _forest;
        private ArborFauna _fauna;
        private ArborCameraRig _rig;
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
        private Vector3 _anchor;
        private Vector3 _center;
        private float _extent;
        private float _spacing;
        private bool _placeAgain = true;
        private bool _drawn;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _city = GetComponent<SkylineCity>();
            _traffic = GetComponent<SkylineTraffic>();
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

            _vehicles = new PieceCopies(_pieceMaterial, WorldCutoutIds.Vehicles);
            _pieces = new PieceCopies(_pieceMaterial, WorldCutoutIds.Bath);
            _life = new LifeCopies(_lifeMaterial, LifeIdBase);
            _buildings = new BuildingCopies(_buildingMaterial);
            if (_forest) _trees = new ArborForest.Copies(_forest);
            if (_fauna) _animals = new ArborFauna.Copies(_fauna);

            _rig = _zones ? _zones.Rig : null;
            if (_rig) _rig.Cut += OnRigCut;
            RegisterMidi();
        }

        private void OnEnable()
        {
            CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
        }

        private void OnDisable()
        {
            CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
            Hide(false, false, false);
            _drawn = false;
        }

        private void Update()
        {
            var beat = CurrentBeat();
            UpdateAuto(beat);
            if (!IsOn) _placeAgain = true;

            var objects = Objects;
            Hide(IsOn && Shows(objects, Kind.Car), IsOn && Shows(objects, Kind.Fish),
                IsOn && Shows(objects, Kind.Animal));
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            if (_rig) _rig.Cut -= OnRigCut;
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
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi)
        {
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

        /// <summary>Its camera rig, whose cuts place the arrangement again.</summary>
        public WorldZones Zones
        {
            get => _zones;
            set => _zones = value;
        }

        public bool HasSubject => _drawn && _positions.Count > 0;
        public Vector3 SubjectCenter => _center;
        public float SubjectExtent => _extent;
        public IReadOnlyList<Vector3> SubjectPoints => _positions;
        public float SubjectSize => _spacing;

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

        // After the brain has moved the camera this frame, so "in front of the camera" is where it looks now.
        private void OnCameraUpdated(CinemachineBrain brain)
        {
            if (!brain || brain.gameObject != gameObject || !_pieceMaterial) return;

            _drawn = IsOn;
            if (!_drawn) return;

            var view = _camera.transform;
            var distance = Mathf.Max(1f, _distance.Get());
            if (_placeAgain || (view.position - _anchor).magnitude > (_extent + distance) * LostDistance)
            {
                _anchor = view.position + view.forward * distance;
                _placeAgain = false;
            }

            Arrange(CurrentBeat());
            Draw();
        }

        // Placed again in front of the camera on a cut, unless the cut is to a shot that films the arrangement.
        private void OnRigCut(bool shotChanged)
        {
            if (!_rig.FilmsSubject) _placeAgain = true;
        }

        private void PlaceAgain() => _placeAgain = true;

        private void Hide(bool vehicles, bool fish, bool animals)
        {
            if (_traffic) _traffic.VehiclesHidden = vehicles;
            if (_lake) _lake.FishHidden = fish;
            if (_fauna) _fauna.Hidden = animals;
        }

        // The things and their poses, all again each frame (a few hundred at most), so every setting shows at once.
        private void Arrange(double beat)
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
                .Sample(new ArrangementShape(count, Mathf.Max(1f, _radius.Get()), _spacing, _seed), _poses);

            _center = _anchor;
            var beats = (float)beat;
            var spin = Quaternion.Euler(0f, beats * _spin.Get(), 0f);
            var tumble = _tumble.Get();
            var bob = _float.Get();
            ClearCopies();
            _positions.Clear();
            _extent = 1f;
            for (var i = 0; i < _things.Count && i < _poses.Count; i++)
            {
                var thing = _things[i];
                var pose = _poses[i];
                var offset = spin * pose.position;
                var position = _center + offset +
                               Vector3.up * (Mathf.Sin(beats * Mathf.PI * 0.5f + thing.Phase * 6.28f) * bob);
                var turn = spin * pose.rotation * Quaternion.AngleAxis(beats * tumble * thing.TumbleRate, thing.Axis);
                _positions.Add(position);
                _extent = Mathf.Max(_extent, offset.magnitude + thing.Length * 0.5f);
                thing.AddTo(this, position, turn);
            }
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

        private void Draw()
        {
            var bounds = new Bounds(_center, Vector3.one * (_extent * 2f + _spacing * 2f));
            var layer = gameObject.layer;
            if (_city)
            {
                _city.ApplyLook(_pieceMaterial);
                _city.ApplyLook(_buildingMaterial);
            }

            if (_lake) _lake.ApplyLook(_lifeMaterial);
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
