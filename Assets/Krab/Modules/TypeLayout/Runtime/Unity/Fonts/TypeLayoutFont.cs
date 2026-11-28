using System;
using System.IO;
using Unite.Text.Fonts;
using UnityEngine;

namespace Krab.TypeLayout.Unity.Fonts
{
    /// <summary>
    /// Loads a font file from StreamingAssets once. Looks in Private/TypeLayout/Fonts first (paid fonts, kept out of
    /// Git), then Krab/TypeLayout/Fonts. A font missing from both falls back to the bundled default, so a clone without
    /// the private files still runs. Loading is synchronous, which suits desktop players; platforms with packed
    /// StreamingAssets (Android, WebGL) need the asynchronous loader instead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TypeLayoutFont : MonoBehaviour
    {
        public const string DefaultFileName = "Jost-Regular.ttf";

        private static readonly string[] FontFolders = { "Private/TypeLayout/Fonts", "Krab/TypeLayout/Fonts" };

        [Tooltip("Font file name, looked up in StreamingAssets/Private/TypeLayout/Fonts, then Krab/TypeLayout/Fonts.")]
        [SerializeField] private string _fileName = DefaultFileName;

        private FontFace _face;
        private bool _failed;

        private void Awake()
        {
            Load();
        }

        private void OnDestroy()
        {
            _face?.Dispose();
            _face = null;
        }

        /// <summary>The loaded font, or null when loading failed. Reloads after a script reload during Play.</summary>
        public FontFace Face
        {
            get
            {
                if (_face == null && !_failed) Load();

                return _face;
            }
        }

        private void Load()
        {
            var path = FindFont(_fileName);
            if (path == null && _fileName != DefaultFileName)
            {
                Debug.LogWarning($"{nameof(TypeLayoutFont)} could not find '{_fileName}'; using {DefaultFileName}.", this);
                path = FindFont(DefaultFileName);
            }

            if (path == null)
            {
                _failed = true;
                Debug.LogError($"{nameof(TypeLayoutFont)} could not find '{_fileName}' or {DefaultFileName}.", this);
                return;
            }

            try
            {
                _face = FontFace.LoadFont(path);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException
                                                  or UnauthorizedAccessException or ArgumentException)
            {
                _failed = true;
                Debug.LogError($"{nameof(TypeLayoutFont)} could not load '{_fileName}': {exception.Message}", this);
            }
        }

        private static string FindFont(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;

            foreach (var folder in FontFolders)
            {
                var path = Path.Combine(Application.streamingAssetsPath, folder, fileName);
                if (File.Exists(path)) return path;
            }

            return null;
        }
    }
}
