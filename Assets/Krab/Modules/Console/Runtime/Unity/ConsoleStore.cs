using PrefsGUI.Kvs;
using UnityEngine;

namespace Krab.Console.Unity
{
    /// <summary>
    /// Where the console keeps what it remembers (the layout, its size, tabs and folds, the MIDI pads' names and rows):
    /// PrefsGUI's store with the rest of the settings (a Prefs.json), so what was made in the Editor goes into a build.
    /// Written to disk with the settings (Save). A key only in PlayerPrefs, where it was kept before, is read once and
    /// moved over.
    /// </summary>
    public static class ConsoleStore
    {
        public static string GetString(string key, string fallback = "")
        {
            if (PrefsKvs.HasKey(key)) return PrefsKvs.Get(key, fallback);
            if (!PlayerPrefs.HasKey(key)) return fallback;

            var value = PlayerPrefs.GetString(key, fallback);
            PrefsKvs.Set(key, value);
            return value;
        }

        public static void SetString(string key, string value) => PrefsKvs.Set(key, value);

        public static int GetInt(string key, int fallback = 0)
        {
            if (PrefsKvs.HasKey(key)) return PrefsKvs.Get(key, fallback);
            if (!PlayerPrefs.HasKey(key)) return fallback;

            var value = PlayerPrefs.GetInt(key, fallback);
            PrefsKvs.Set(key, value);
            return value;
        }

        public static void SetInt(string key, int value) => PrefsKvs.Set(key, value);

        public static float GetFloat(string key, float fallback = 0f)
        {
            if (PrefsKvs.HasKey(key)) return PrefsKvs.Get(key, fallback);
            if (!PlayerPrefs.HasKey(key)) return fallback;

            var value = PlayerPrefs.GetFloat(key, fallback);
            PrefsKvs.Set(key, value);
            return value;
        }

        public static void SetFloat(string key, float value) => PrefsKvs.Set(key, value);

        public static void Delete(string key)
        {
            PrefsKvs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key);
        }

        /// <summary>Writes the store to disk now, the settings with it (they are one file).</summary>
        public static void Save() => PrefsKvs.Save();
    }
}
