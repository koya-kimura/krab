using PrefsGUI.Kvs;
using UnityEngine;

namespace Krab.Common.Views
{
    /// <summary>
    /// Saves PrefsGUI's settings (Prefs.json) in a folder under StreamingAssets on every platform, so the settings
    /// made in the Editor are kept in Git and go into a build. A build saves into its own copy, which the next build
    /// replaces. PrefsGUI takes the first <see cref="IPrefsKvsPath"/> it finds, so a Scene should have only this one.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrefsPathStreamingAssets : MonoBehaviour, IPrefsKvsPath
    {
        [Tooltip("The folder under StreamingAssets, with / between its parts.")]
        [SerializeField] private string _folder = "Krab/Prefs";

        public string Path => System.IO.Path.Combine(Application.streamingAssetsPath, _folder);

        public string Folder
        {
            get => _folder;
            set => _folder = value;
        }
    }
}
