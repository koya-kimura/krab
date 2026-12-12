using System.Globalization;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    // How large the console's parts are: a scale over the panel settings' own, from the title bar's − / + (and
    // whatever shortcut the scene binds to ZoomIn / ZoomOut), remembered per layout key. The panel settings are
    // copied so the asset is not changed.
    public sealed partial class ConsoleRoot
    {
        private const string ScalePrefsPrefix = "Krab.Console.Scale.";
        private const float ScaleStep = 0.1f;
        private const float MinScale = 0.5f;
        private const float MaxScale = 2f;

        [SerializeField, Tooltip("The parts' size at first, over the panel settings' own.")]
        private float _defaultScale = 1f;

        private PanelSettings _ownSettings;
        private Label _scaleLabel;

        /// <summary>The parts' size over the panel settings' own (1 as they are).</summary>
        public float Scale
        {
            get => ConsoleStore.GetFloat(ScalePrefsPrefix + _layoutKey, _defaultScale);
            set
            {
                var scale = Mathf.Clamp(Mathf.Round(value / ScaleStep) * ScaleStep, MinScale, MaxScale);
                ConsoleStore.SetFloat(ScalePrefsPrefix + _layoutKey, scale);
                ApplyScale();
            }
        }

        public void ZoomIn() => Scale += ScaleStep;

        public void ZoomOut() => Scale -= ScaleStep;

        public void ResetZoom() => Scale = _defaultScale;

        // A copy of the panel settings, its scale set from the saved one.
        private void ApplyScale()
        {
            if (!_document || !_document.panelSettings) return;

            if (!_ownSettings)
            {
                _ownSettings = Instantiate(_document.panelSettings);
                _ownSettings.name = _document.panelSettings.name + " (Console)";
                _document.panelSettings = _ownSettings;
            }

            var scale = Scale;
            _ownSettings.scale = scale;
            if (_scaleLabel != null)
                _scaleLabel.text = Mathf.RoundToInt(scale * 100f).ToString(CultureInfo.InvariantCulture) + "%";
        }

        private VisualElement CreateScaleControl()
        {
            _scaleLabel = ConsoleUi.Label(string.Empty, "kc-dim", "kc-small");
            _scaleLabel.style.minWidth = 34f;
            _scaleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _scaleLabel.tooltip = "部品の大きさ（クリックで元に戻す）";
            _scaleLabel.RegisterCallback<ClickEvent>(_ => ResetZoom());
            var smaller = ConsoleUi.Button("−", ZoomOut, "kc-button--small");
            smaller.tooltip = "部品を小さく";
            var larger = ConsoleUi.Button("+", ZoomIn, "kc-button--small");
            larger.tooltip = "部品を大きく";
            smaller.style.marginRight = 0f;
            larger.style.marginRight = 0f;
            _scaleLabel.style.marginRight = 0f;
            var control = ConsoleUi.Row(smaller, _scaleLabel, larger);
            control.style.alignItems = Align.Center;
            control.style.marginLeft = 12f;
            ApplyScale();
            return control;
        }

        private void DestroyOwnSettings()
        {
            if (_ownSettings) Destroy(_ownSettings);
            _ownSettings = null;
        }
    }
}
