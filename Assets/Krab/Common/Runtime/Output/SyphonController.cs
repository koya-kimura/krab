using System.Collections.Generic;
using Klak.Syphon;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Output
{
    [RequireComponent(typeof(SyphonServer))]
    [SettingsCategory("Common/Output", 40)]
    public sealed class SyphonController : MonoBehaviour, ISettingsTarget
    {
        private readonly PrefsString _syphonName = new("SpoutName", "krab");
        private bool _subscribed;
        private SyphonServer _syphonServer;

        private IOutputTextureContainer _textureContainer;

        // Syphon is macOS only. The prefab keeps SyphonServer disabled so other platforms never load the plugin.
        private static bool IsSupported => Application.platform is RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer;

        private void Awake()
        {
            _syphonServer = GetComponent<SyphonServer>();
            _syphonServer.enabled = IsSupported;
        }

        private void Start()
        {
            ApplyName();
        }

        private void OnEnable()
        {
            if (_textureContainer == null) return;

            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public string SettingsTitle => "Syphon";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            if (!IsSupported) return ui.Label("Syphon is available on macOS only.");

            return ui.Column(ui.Text(_syphonName, "Syphon Name"), ui.Button("Apply", ApplyName));
        }

        [Inject]
        public void Construct(IEnumerable<IOutputTextureContainer> containers)
        {
            _textureContainer = OutputTextureContainerResolver.ResolveFirst<SyphonController>(containers);
        }

        private void Subscribe()
        {
            if (_subscribed || _textureContainer == null) return;

            _textureContainer.TextureChanged += OnProviderTextureChanged;
            ApplyTexture();
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _textureContainer == null) return;

            _textureContainer.TextureChanged -= OnProviderTextureChanged;
            _subscribed = false;
        }

        private void ApplyName()
        {
            if (_syphonServer.ServerName == _syphonName) return;
            _syphonServer.ServerName = _syphonName;
        }

        private void OnProviderTextureChanged()
        {
            ApplyTexture();
        }

        private void ApplyTexture()
        {
            if (_textureContainer == null) return;
            _syphonServer.SourceTexture = _textureContainer.Texture;
        }
    }
}