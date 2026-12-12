using System;
using System.IO;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.Performance.Credits
{
    /// <summary>
    /// The show's logo as a texture: white lines on clear, kept out of Git in StreamingAssets/Private (made from the
    /// logo given for the show). Read once; null without the file. Type Layout draws it, in the credits and in place
    /// of words (TypeLayoutPerformance.Logo).
    /// </summary>
    public sealed class CreditsLogo : IDisposable
    {
        private const string FilePath = "Private/Shows/2612/logo-white.png";

        private Texture2D _texture;
        private bool _loaded;

        public Texture2D Texture => Load();

        public void Dispose()
        {
            if (_texture) UnityEngine.Object.Destroy(_texture);
            _texture = null;
        }

        private Texture2D Load()
        {
            if (_loaded) return _texture;

            _loaded = true;
            var path = Path.Combine(Application.streamingAssetsPath, FilePath);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"{nameof(CreditsLogo)}: no logo at {path}; the text shows without it.");
                return null;
            }

            // With mipmaps: it is drawn far smaller than the file.
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
            {
                name = "Show Logo",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            if (!texture.LoadImage(File.ReadAllBytes(path), true))
            {
                Debug.LogWarning($"{nameof(CreditsLogo)}: could not read {path}.");
                UnityEngine.Object.Destroy(texture);
                return null;
            }

            _texture = texture;
            return _texture;
        }
    }
}
