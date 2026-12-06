using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Short grass blades on the ground around the camera: one thin tapered blade per cell of a world-aligned grid,
    /// placed by hashing the cell, so the grass stays put as the camera moves and nothing is stored.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ArborGrass : MonoBehaviour, IConsoleSettings
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborGrass";
        private const string MidiPrefix = "World.Arbor.";
        private const int VerticesPerBlade = 9;
        private const int MaxGrid = 800;
        private const float BoundsSize = 100000f;

        private static readonly int ForestRingId = Shader.PropertyToID("_ArborForestRing");

        private static readonly int GrassGridId = Shader.PropertyToID("_GrassGrid");
        private static readonly int GrassShapeId = Shader.PropertyToID("_GrassShape");
        private static readonly int GrassWindId = Shader.PropertyToID("_GrassWind");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int TipColorId = Shader.PropertyToID("_TipColor");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _on = new("Arbor Grass", true);
        private readonly PrefsInt _grid = new("Arbor Grass Grid", 480);
        private readonly PrefsFloat _radius = new("Arbor Grass Radius", 45f);
        private readonly PrefsFloat _height = new("Arbor Grass Height", 0.3f);
        private readonly PrefsFloat _heightJitter = new("Arbor Grass Height Jitter", 0.6f);
        private readonly PrefsFloat _width = new("Arbor Grass Width", 0.01f);
        private readonly PrefsFloat _lean = new("Arbor Grass Lean", 0.4f);
        private readonly PrefsFloat _patchiness = new("Arbor Grass Patchiness", 0.6f);
        private readonly PrefsFloat _patchScale = new("Arbor Grass Patch Scale", 0.08f);
        private readonly PrefsFloat _wind = new("Arbor Grass Wind", 0.7f);
        private readonly PrefsColor _color = new("Arbor Grass Color", new Color(0.28f, 0.26f, 0.21f));
        private readonly PrefsColor _tipColor = new("Arbor Grass Tip Color", new Color(0.56f, 0.5f, 0.38f));

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private MidiBindingManager _midiBindings;
        private float _time;
        private GraphicsBuffer _argsBuffer;
        private readonly GraphicsBuffer.IndirectDrawArgs[] _args = new GraphicsBuffer.IndirectDrawArgs[1];
        private int _drawnGrid;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborGrass)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
                GraphicsBuffer.IndirectDrawArgs.size);
            RegisterMidi();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            var grid = Mathf.Clamp(_grid.Get(), 0, MaxGrid);
            _drawnGrid = _on.Get() && _argsBuffer != null ? grid : 0;
            if (_drawnGrid == 0) return;

            _material.SetVector(GrassGridId,
                new Vector4(grid, Mathf.Max(1f, _radius.Get()), _height.Get(), _heightJitter.Get()));
            _material.SetVector(GrassShapeId,
                new Vector4(_width.Get(), _lean.Get(), _patchiness.Get(), _patchScale.Get()));
            _material.SetVector(GrassWindId, new Vector4(_wind.Get(), _time, 0f, 0f));
            _material.SetColor(ColorId, _color.Get());
            _material.SetColor(TipColorId, _tipColor.Get());

            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize)
            };
            Graphics.RenderPrimitivesIndirect(renderParams, MeshTopology.Triangles, _argsBuffer);
        }

        // Where the camera is as it renders (after this frame's cut), so the grass is never skipped for a shot that
        // needs it.
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _drawnGrid == 0) return;

            var skip = InsideForestRing(_drawnGrid);
            _args[0] = new GraphicsBuffer.IndirectDrawArgs
            {
                vertexCountPerInstance = skip ? 0u : (uint)(_drawnGrid * _drawnGrid * VerticesPerBlade),
                instanceCount = 1
            };
            _argsBuffer.SetData(_args);
        }

        // The grass grows only from the forest ring's inner radius outward (ArborGrass.shader): while the camera's patch
        // lies wholly inside it (the city, the bath, the sea), every blade would have no height.
        private bool InsideForestRing(int grid)
        {
            var inner = Shader.GetGlobalVector(ForestRingId).x;
            if (inner <= 0f) return false;

            var radius = Mathf.Max(1f, _radius.Get());
            var cell = 2f * radius / grid;
            var position = _camera.transform.position;
            var reach = new Vector2(position.x, position.z).magnitude + radius * Mathf.Sqrt(2f) + cell;
            return reach < inner;
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            _argsBuffer?.Release();
            Destroy(_material);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public string SettingsTitle => "Arbor Grass";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Grass", MidiPrefix + "Grass", "Grass On / Off"),
                ui.Label(StatusText),
                ui.Slider(_grid, "Grid (blades per side)", 0, MaxGrid),
                ui.Slider(_radius, "Radius (around camera)", 5f, 150f),
                ui.Slider(_height, "Height", 0.02f, 2f),
                ui.Slider(_heightJitter, "Height Jitter", 0f, 1f),
                ui.Slider(_width, "Width", 0.002f, 0.2f),
                ui.Slider(_lean, "Lean", 0f, 1.5f),
                ui.Slider(_patchiness, "Patchiness (bare ground)", 0f, 1f),
                ui.Slider(_patchScale, "Patch Scale", 0.005f, 0.5f),
                ui.Slider(_wind, "Wind", 0f, 1.5f),
                ui.Color(_color, "Root Color"),
                ui.Color(_tipColor, "Tip Color"));
        }

        private string StatusText()
        {
            var grid = Mathf.Clamp(_grid.Get(), 0, MaxGrid);
            var blades = grid * grid;
            return $"{blades:N0} blades, {blades * 3:N0} triangles";
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midiBindings = midi?.Bindings;
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            const string id = MidiPrefix + "Grass";
            var pressed = new Param<bool>(false);

            // A press flips the setting, so the pad never disagrees with the checkbox.
            pressed.Changed += value =>
            {
                if (value) _on.Set(!_on.Get());
            };
            _midiBindings.RegisterOneShot(id, pressed);
            _midiActionIds.Add(id);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }
    }
}
