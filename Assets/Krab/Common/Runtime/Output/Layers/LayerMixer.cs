using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Output.Layers
{
    /// <summary>
    /// Shows, hides and reorders the drawing layers stacked on the output camera from one settings page.
    /// Each layer is an <see cref="OverlayLayerCamera"/>; the saved order is a list of layer names, front first.
    /// </summary>
    [SettingsCategory("Layers", 0)]
    public sealed class LayerMixer : MonoBehaviour, ISettingsTarget
    {
        private const int OrderStep = 10;
        private const char NameSeparator = ',';

        [Tooltip("Front to back. Used until an order is saved; layers missing from the saved order go to the back.")]
        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();

        private readonly PrefsString _order = new("Layers Order", string.Empty);
        private readonly List<Layer> _frontToBack = new();
        private readonly HashSet<string> _hidden = new();

        private string _appliedOrder;

        // The saved visibility applies from the first frame, and its settings exist before other Starts list them.
        private void Awake()
        {
            foreach (var layer in _layers)
                layer.ApplyVisibility(false);
        }

        private void Start()
        {
            foreach (var layer in _layers)
            {
                if (!layer.Camera)
                    Debug.LogError($"{nameof(LayerMixer)} requires an {nameof(OverlayLayerCamera)} for {layer.Name}.",
                        this);
            }
        }

        // Polled so values loaded or reset through PrefsGUI apply the same way as edits from the page.
        private void Update()
        {
            var order = _order.Get();
            if (order != _appliedOrder) ApplyOrder(order);

            foreach (var layer in _layers)
                layer.ApplyVisibility(_hidden.Contains(layer.Name));
        }

        /// <summary>
        /// Hides a layer for now, whatever its saved visibility says (which is left as it is), or lets it show by that
        /// again.
        /// </summary>
        public void SetHidden(string layerName, bool hidden)
        {
            if (hidden) _hidden.Add(layerName);
            else _hidden.Remove(layerName);
        }

        public string SettingsTitle => "Layers";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(ui.Label("Top draws in front."),
                ui.Dynamic(() => _appliedOrder, () => ui.Column(_frontToBack.Select(layer => CreateRow(ui, layer)).ToArray())));
        }

        private void ApplyOrder(string order)
        {
            _frontToBack.Clear();
            foreach (var name in order.Split(NameSeparator))
            {
                var layer = Array.Find(_layers, candidate => candidate.Name == name.Trim());
                if (layer != null && !_frontToBack.Contains(layer)) _frontToBack.Add(layer);
            }

            foreach (var layer in _layers)
            {
                if (!_frontToBack.Contains(layer)) _frontToBack.Add(layer);
            }

            for (int index = 0; index < _frontToBack.Count; index++)
            {
                var camera = _frontToBack[index].Camera;
                if (camera) camera.Order = (_frontToBack.Count - 1 - index) * OrderStep;
            }

            _appliedOrder = order;
        }

        private VisualElement CreateRow(ISettingsUi ui, Layer layer)
        {
            return ui.Row(ui.Button("Up", () => Move(layer, -1)), ui.Button("Down", () => Move(layer, 1)),
                ui.Toggle(layer.Visible, layer.Name));
        }

        private void Move(Layer layer, int offset)
        {
            int index = _frontToBack.IndexOf(layer);
            int target = index + offset;
            if (index < 0 || target < 0 || target >= _frontToBack.Count) return;

            var names = _frontToBack.Select(item => item.Name).ToList();
            (names[index], names[target]) = (names[target], names[index]);
            var order = string.Join(NameSeparator, names);
            _order.Set(order);
            ApplyOrder(order);
        }

        [Serializable]
        private sealed class Layer
        {
            [Tooltip("Shown on the page and used as the saved key; renaming it drops the saved settings.")]
            [SerializeField] private string _name;
            [SerializeField] private OverlayLayerCamera _camera;

            private PrefsBool _visible;

            public string Name => _name;

            public OverlayLayerCamera Camera => _camera;

            public PrefsBool Visible => _visible ??= new PrefsBool($"Layers {_name} Visible", true);

            public void ApplyVisibility(bool hidden)
            {
                if (!_camera) return;

                var visible = !hidden && Visible.Get();
                if (_camera.enabled != visible) _camera.enabled = visible;
            }
        }
    }
}
