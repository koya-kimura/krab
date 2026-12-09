using System;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Output
{
    [RequireComponent(typeof(Camera))]
    [SettingsCategory("Common/Output", 30)]
    public sealed class OutputTextureProvider : MonoBehaviour, IOutputTextureContainer, ISettingsTarget
    {
        private readonly PrefsVector2Int _resolution = new("OutputResolution", new Vector2Int(1920, 1080));
        private Camera _camera;
        private RenderTexture _outputTexture;

        private void Awake()
        {
            TryEnsureCamera();
        }

        private void Start()
        {
            ApplyResolution();
        }

        private void OnDestroy()
        {
            ReleaseTexture();
        }

        public RenderTexture Texture
        {
            get
            {
                if (!TryEnsureCamera()) return null;

                return _camera.targetTexture;
            }
        }

        public event Action TextureChanged;

        public string SettingsTitle => "Output Texture";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(ui.Text("Resolution", () => $"{_resolution.Get().x}x{_resolution.Get().y}", SetResolution),
                ui.Button("Apply", ApplyResolution));
        }

        // "1920x1080"; anything else is ignored.
        private void SetResolution(string text)
        {
            var parts = text.ToLowerInvariant().Split('x');
            if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out var width) &&
                int.TryParse(parts[1].Trim(), out var height) && width > 0 && height > 0)
                _resolution.Set(new Vector2Int(width, height));
        }

        private bool TryEnsureCamera()
        {
            if (_camera != null) return true;

            _camera = GetComponent<Camera>();
            if (_camera == null)
            {
                Debug.LogError($"{nameof(OutputTextureProvider)} requires {nameof(Camera)} on the same GameObject.",
                    this);
                return false;
            }

            return true;
        }

        private void ApplyResolution()
        {
            if (!TryEnsureCamera()) return;

            var resolution = _resolution.Get();
            if (resolution.x <= 0 || resolution.y <= 0)
            {
                Debug.LogWarning($"{nameof(OutputTextureProvider)} requires a value greater than zero.");
                return;
            }

            if (_outputTexture != null && resolution.x == _outputTexture.width && resolution.y == _outputTexture.height)
                return;

            ReleaseTexture();
            _outputTexture = new RenderTexture(resolution.x, resolution.y, 24, RenderTextureFormat.ARGB32);
            _camera.targetTexture = _outputTexture;

            TextureChanged?.Invoke();
        }

        private void ReleaseTexture()
        {
            if (_outputTexture == null) return;

            if (_camera != null) _camera.targetTexture = null;
            _outputTexture.Release();
            Destroy(_outputTexture);
            _outputTexture = null;
        }
    }
}