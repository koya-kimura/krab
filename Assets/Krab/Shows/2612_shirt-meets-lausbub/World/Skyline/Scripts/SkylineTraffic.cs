using System.Collections.Generic;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Skyline
{
    /// <summary>
    /// The streets of <see cref="SkylineCity"/> come alive: traffic lights at the crossings, signs along the curbs,
    /// and cars with now and then a bus driving through them (<see cref="SkylineVehicles"/>). All of it is clay like
    /// the buildings, except the lamps of the traffic lights. Laid out again whenever the city is.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [RequireComponent(typeof(SkylineCity))]
    [DisallowMultipleComponent]
    public sealed class SkylineTraffic : MonoBehaviour, IConsoleSettings, IWorldCutoutSubjects
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece";
        private const float MaxStep = 0.05f;
        private const float BoundsHeight = 40f;

        private const string IdPassName = "SkylinePieceId";

        private static readonly int PiecesId = Shader.PropertyToID("_Pieces");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");
        private static readonly Color Unlit = new(0.1f, 0.1f, 0.11f);
        private static readonly Color Red = new(1f, 0.16f, 0.1f);
        private static readonly Color Amber = new(1f, 0.62f, 0.08f);
        private static readonly Color Green = new(0.15f, 1f, 0.6f);

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _on = new("Skyline Traffic", true);
        private readonly PrefsInt _count = new("Skyline Traffic Vehicles", 250);
        private readonly PrefsFloat _busShare = new("Skyline Traffic Bus Share", 0.1f);
        private readonly PrefsFloat _speed = new("Skyline Traffic Speed", 12f);
        private readonly PrefsFloat _green = new("Skyline Traffic Green Seconds", 12f);
        private readonly PrefsFloat _amber = new("Skyline Traffic Amber Seconds", 3f);
        private readonly PrefsFloat _allRed = new("Skyline Traffic All Red Seconds", 1.5f);
        private readonly PrefsBool _signs = new("Skyline Traffic Signs", true);

        private readonly List<SkylinePiece> _staticPieces = new();
        private readonly List<SkylineSigns.Lamp> _lamps = new();
        private readonly List<SkylinePiece> _movingPieces = new();
        private readonly SkylineVehicles _vehicles = new();

        private Camera _camera;
        private SkylineCity _city;
        private Material _material;
        private MaterialPropertyBlock _staticProperties;
        private MaterialPropertyBlock _movingProperties;
        private MaterialPropertyBlock _idProperties;
        private GraphicsBuffer _staticBuffer;
        private GraphicsBuffer _movingBuffer;
        private SkylineSignals _signals;
        private int _builtLayout = -1;
        private int _builtCount;
        private float _builtBusShare;
        private float _clock;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _city = GetComponent<SkylineCity>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(SkylineTraffic)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _staticProperties = new MaterialPropertyBlock();
            _movingProperties = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (!_material || _city.Streets == null) return;

            if (_builtLayout != _city.LayoutVersion) Build();
            if (_builtCount != Mathf.Max(0, _count.Get()) || !Mathf.Approximately(_builtBusShare, _busShare.Get()))
                Respawn();

            _signals.GreenSeconds = Mathf.Max(1f, _green.Get());
            _signals.AmberSeconds = Mathf.Max(0f, _amber.Get());
            _signals.AllRedSeconds = Mathf.Max(0f, _allRed.Get());

            // Lights and cars keep one clock, so pausing the traffic pauses the lights too.
            if (_on.Get())
            {
                var step = Mathf.Min(WorldClock.DeltaTime, MaxStep);
                _clock += step;
                _vehicles.Step(step, _clock, Mathf.Max(1f, _speed.Get()));
            }

            Draw();
        }

        private void OnDestroy()
        {
            _staticBuffer?.Release();
            _movingBuffer?.Release();
            Destroy(_material);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        /// <summary>Leaves the cars and buses out of the picture (they keep driving), while shown elsewhere.</summary>
        public bool VehiclesHidden { get; set; }

        /// <summary>The cars and buses (WorldCutoutIds.Vehicles + index), the first pieces of this frame's draw.</summary>
        public void DrawIds(RasterCommandBuffer commands)
        {
            var count = Mathf.Min(_vehicles.Count,
                WorldCutoutIds.Capacity(WorldCutoutIds.Vehicles, WorldCutoutIds.Bath));
            if (!_material || _movingBuffer == null || count == 0 || VehiclesHidden) return;

            _idProperties ??= new MaterialPropertyBlock();
            _idProperties.SetBuffer(PiecesId, _movingBuffer);
            _idProperties.SetFloat(CutoutIdBaseId, WorldCutoutIds.Vehicles);
            commands.DrawProcedural(Matrix4x4.identity, _material, _material.FindPass(IdPassName),
                MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, count, _idProperties);
        }

        public string SettingsTitle => "Skyline Traffic";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_vehicles.Count} vehicles ({_vehicles.Buses} buses) · {_lamps.Count / 3} traffic lights · " +
                               $"{_staticPieces.Count} street pieces"),
                ui.Toggle(_on, "Traffic (moving)"),
                ui.Slider(_count, "Vehicles", 0, 500),
                ui.Slider(_busShare, "Bus Share", 0f, 0.5f),
                ui.Slider(_speed, "Speed (m/s)", 3f, 25f),
                ui.Fold("Traffic Lights",
                    ui.Slider(_green, "Green (seconds)", 2f, 40f),
                    ui.Slider(_amber, "Amber (seconds)", 0f, 6f),
                    ui.Slider(_allRed, "All Red (seconds)", 0f, 5f)),
                ui.Toggle(_signs, "Signs and Traffic Lights"),
                ui.Button("Respawn", Respawn));
        }

        private void Build()
        {
            _builtLayout = _city.LayoutVersion;
            var streets = _city.Streets;
            _signals = new SkylineSignals(streets, _city.Seed);
            SkylineSigns.Build(streets, _city.Seed, _staticPieces, _lamps);
            _staticBuffer?.Release();
            _staticBuffer = null;
            if (_staticPieces.Count > 0)
            {
                _staticBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _staticPieces.Count,
                    SkylinePiece.Stride);
                _staticBuffer.SetData(_staticPieces);
            }

            Respawn();
        }

        private void Respawn()
        {
            if (_signals == null) return;

            _builtCount = Mathf.Max(0, _count.Get());
            _builtBusShare = _busShare.Get();
            _vehicles.Reset(_city.Streets, _signals, _city.Seed + 101, _builtCount, _builtBusShare);
        }

        private void Draw()
        {
            _city.ApplyLook(_material);
            var bounds = new Bounds(Vector3.up * BoundsHeight * 0.5f,
                new Vector3(_city.AreaRadius * 2f + 100f, BoundsHeight, _city.AreaRadius * 2f + 100f));

            _movingPieces.Clear();
            if (!VehiclesHidden) _vehicles.Write(_movingPieces);
            if (_signs.Get())
            {
                foreach (var lamp in _lamps)
                {
                    var lit = _signals.State(lamp.Node, lamp.Direction, _clock) == lamp.Light;
                    _movingPieces.Add(lamp.Piece.WithLamp(lit ? LampColor(lamp.Light) : Unlit));
                }

                if (_staticBuffer != null)
                    Render(_staticBuffer, _staticProperties, _staticPieces.Count, bounds);
            }

            if (_movingPieces.Count == 0) return;

            if (_movingBuffer == null || _movingBuffer.count < _movingPieces.Count)
            {
                _movingBuffer?.Release();
                _movingBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured,
                    Mathf.NextPowerOfTwo(_movingPieces.Count), SkylinePiece.Stride);
            }

            _movingBuffer.SetData(_movingPieces);
            Render(_movingBuffer, _movingProperties, _movingPieces.Count, bounds);
        }

        private void Render(GraphicsBuffer buffer, MaterialPropertyBlock properties, int count, Bounds bounds)
        {
            properties.SetBuffer(PiecesId, buffer);
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = bounds,
                matProps = properties
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, count);
        }

        private static Color LampColor(SignalLight light) => light switch
        {
            SignalLight.Red => Red,
            SignalLight.Amber => Amber,
            _ => Green
        };
    }
}
