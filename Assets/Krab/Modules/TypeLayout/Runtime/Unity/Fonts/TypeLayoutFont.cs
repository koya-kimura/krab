using System;
using System.Collections.Generic;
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
        private static readonly string[] FontPatterns = { "*.ttf", "*.otf" };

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

        /// <summary>The file name of <see cref="Face"/>, or null when nothing is loaded.</summary>
        public string LoadedFileName { get; private set; }

        /// <summary>Font file names found in the Private and Krab font folders, without duplicates.</summary>
        public static IReadOnlyList<string> ListFonts()
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in FontFolders)
            {
                var directory = Path.Combine(Application.streamingAssetsPath, folder);
                if (!Directory.Exists(directory)) continue;

                foreach (var pattern in FontPatterns)
                foreach (var path in Directory.EnumerateFiles(directory, pattern))
                    names.Add(Path.GetFileName(path));
            }

            return new List<string>(names);
        }

        /// <summary>
        /// Replaces <see cref="Face"/> with another font file and disposes the previous one, so callers must drop
        /// anything built from the old face. Keeps the current font when the file is missing or unreadable.
        /// </summary>
        public bool Select(string fileName)
        {
            if (_face != null && fileName == LoadedFileName) return true;

            var path = FindFont(fileName);
            if (path == null)
            {
                Debug.LogWarning($"{nameof(TypeLayoutFont)} could not find '{fileName}'.", this);
                return false;
            }

            var face = LoadFace(path, fileName);
            if (face == null) return false;

            _face?.Dispose();
            _face = face;
            _failed = false;
            LoadedFileName = fileName;
            return true;
        }

        private void Load()
        {
            var fileName = _fileName;
            var path = FindFont(fileName);
            if (path == null && fileName != DefaultFileName)
            {
                Debug.LogWarning($"{nameof(TypeLayoutFont)} could not find '{fileName}'; using {DefaultFileName}.", this);
                fileName = DefaultFileName;
                path = FindFont(fileName);
            }

            if (path == null)
            {
                _failed = true;
                Debug.LogError($"{nameof(TypeLayoutFont)} could not find '{_fileName}' or {DefaultFileName}.", this);
                return;
            }

            _face = LoadFace(path, fileName);
            _failed = _face == null;
            LoadedFileName = _face == null ? null : fileName;
        }

        private FontFace LoadFace(string path, string fileName)
        {
            try
            {
                return FontFace.LoadFont(path);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException
                                                  or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogError($"{nameof(TypeLayoutFont)} could not load '{fileName}': {exception.Message}", this);
                return null;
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
