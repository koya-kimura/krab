using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Short grass blades on the ground around the camera: one thin tapered blade per cell of a world-aligned grid,
    /// placed by hashing the cell, so the grass stays put as the camera moves and nothing is stored.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Grass")]
    public sealed class ArborGrass : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborGrass";
        private const string MidiPrefix = "World.Arbor.";
        private const int VerticesPerBlade = 9;
        private const int MaxGrid = 800;
        private const float BoundsSize = 100000f;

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
        private IMidiBindingUi _midiUi;
        private float _time;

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
            RegisterMidi();
        }

        private void Update()
        {
            _time += Time.deltaTime;
            var grid = Mathf.Clamp(_grid.Get(), 0, MaxGrid);
            if (!_on.Get() || grid == 0) return;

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
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, grid * grid * VerticesPerBlade);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Destroy(_material);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Row(_on.CreateElement("Grass"), MidiButton("Grass", "Grass On / Off")),
                UI.Label(StatusText),
                _grid.CreateSlider("Grid (blades per side)", 0, MaxGrid),
                _radius.CreateSlider("Radius (around camera)", 5f, 150f),
                _height.CreateSlider("Height", 0.02f, 2f),
                _heightJitter.CreateSlider("Height Jitter", 0f, 1f),
                _width.CreateSlider("Width", 0.002f, 0.2f),
                _lean.CreateSlider("Lean", 0f, 1.5f),
                _patchiness.CreateSlider("Patchiness (bare ground)", 0f, 1f),
                _patchScale.CreateSlider("Patch Scale", 0.005f, 0.5f),
                _wind.CreateSlider("Wind", 0f, 1.5f),
                _color.CreateElement("Root Color"),
                _tipColor.CreateElement("Tip Color"));
        }

        private string StatusText()
        {
            var grid = Mathf.Clamp(_grid.Get(), 0, MaxGrid);
            var blades = grid * grid;
            return $"{blades:N0} blades, {blades * 3:N0} triangles";
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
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
