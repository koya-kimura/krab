using System;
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
    /// Dust motes floating around the camera that catch the light: brighter when looking toward the light, with
    /// glints as flakes turn. Drawn additively as camera-facing quads; out-of-focus motes become soft discs.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Dust")]
    public sealed class ArborDust : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborDust";
        private const string MidiPrefix = "World.Arbor.";
        private const int MaxMotes = 50_000;
        private const float BoundsSize = 100000f;

        private static readonly int DustParamsId = Shader.PropertyToID("_DustParams");
        private static readonly int DustLookId = Shader.PropertyToID("_DustLook");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _on = new("Arbor Dust", true);
        private readonly PrefsInt _count = new("Arbor Dust Count", 8000);
        private readonly PrefsFloat _box = new("Arbor Dust Box", 40f);
        private readonly PrefsFloat _size = new("Arbor Dust Size", 0.03f);
        private readonly PrefsFloat _brightness = new("Arbor Dust Brightness", 1f);
        private readonly PrefsFloat _sparkle = new("Arbor Dust Sparkle", 0.5f);
        private readonly PrefsFloat _forwardScatter = new("Arbor Dust Forward Scatter", 0.6f);
        private readonly PrefsFloat _drift = new("Arbor Dust Drift", 1f);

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
                Debug.LogError($"{nameof(ArborDust)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RegisterMidi();
        }

        private void Update()
        {
            _time += Time.deltaTime * _drift.Get();
            var count = Mathf.Clamp(_count.Get(), 0, MaxMotes);
            if (!_on.Get() || count == 0) return;

            _material.SetVector(DustParamsId,
                new Vector4(Mathf.Max(1f, _box.Get()), _size.Get(), _time, _brightness.Get()));
            _material.SetVector(DustLookId, new Vector4(_sparkle.Get(), _forwardScatter.Get(), 0f, 0f));

            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize)
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, count * 6);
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
                UI.Row(_on.CreateElement("Dust"), MidiButton("Dust", "Dust On / Off")),
                _count.CreateSlider("Count", 0, MaxMotes),
                _box.CreateSlider("Box (around camera)", 5f, 200f),
                _size.CreateSlider("Size", 0.005f, 0.3f),
                _brightness.CreateSlider("Brightness", 0f, 5f),
                _sparkle.CreateSlider("Sparkle", 0f, 2f),
                _forwardScatter.CreateSlider("Forward Scatter (toward light)", 0f, 0.95f),
                _drift.CreateSlider("Drift", 0f, 5f));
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

            const string id = MidiPrefix + "Dust";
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
