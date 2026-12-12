using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PrefsGUI;
using PrefsGUI.Kvs;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    // What is edited in a built app is saved inside it, and building again replaces the app. So each build leaves a
    // copy of the settings as built beside them (*.built.json), and the next build into the same place first takes
    // what the app changed since (a value set, added or taken out there) into the project's files: the Editor's own
    // edits stay, and where both changed a value the app's wins. The app's files are backed up to Reports first.
    public sealed partial class ShowBuild
    {
        private const string ShowFolder = "Krab/ShirtMeetsLausbub";
        private const string PrefsFile = "Prefs/Prefs.json";
        private const string LightPresetsFile = "LightPresets.json";
        private const string BuiltSuffix = ".built.json";

        private static string ProjectShowFolder => Path.Combine(Application.streamingAssetsPath, ShowFolder);

        private static void CarryAppEdits(string output)
        {
            var streamingAssets = FindStreamingAssets(output);
            if (streamingAssets == null) return;

            var appFolder = Path.Combine(streamingAssets, ShowFolder);
            var appPrefs = Path.Combine(appFolder, PrefsFile);
            if (!File.Exists(appPrefs)) return;

            var backup = Path.Combine(Application.dataPath, "..", "Reports", "AppBackup",
                DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(backup);
            File.Copy(appPrefs, Path.Combine(backup, "Prefs.json"));
            var appPresets = Path.Combine(appFolder, LightPresetsFile);
            if (File.Exists(appPresets)) File.Copy(appPresets, Path.Combine(backup, LightPresetsFile));

            if (!File.Exists(Built(appPrefs)))
            {
                Debug.LogWarning("[ShowBuild] The app being replaced has no record of what it was built with, so its " +
                                 $"edits are not carried over. Its settings are kept in {backup}.");
                return;
            }

            // The Editor's unsaved settings first, so they are in the file the app's edits go into.
            var editorStore = UsesProjectStore();
            if (editorStore) PrefsKvs.Save();

            var projectPrefs = Path.Combine(ProjectShowFolder, PrefsFile);
            var carried = CarryPrefs(appPrefs, Built(appPrefs), projectPrefs);
            var presets = File.Exists(appPresets) && File.Exists(Built(appPresets)) &&
                          CarryFile(appPresets, Built(appPresets), Path.Combine(ProjectShowFolder, LightPresetsFile));
            if (editorStore) Prefs.Load();

            Debug.Log($"[ShowBuild] Carried {carried} setting(s) edited in the app into the project" +
                      (presets ? " and its light presets" : string.Empty) + $" (the app's files: {backup}).");
        }

        // After a build: the settings as built, beside the app's own.
        private static void RecordBuilt(string streamingAssets)
        {
            var appFolder = Path.Combine(streamingAssets, ShowFolder);
            foreach (var file in new[] { PrefsFile, LightPresetsFile })
            {
                var path = Path.Combine(appFolder, file);
                if (File.Exists(path)) File.Copy(path, Built(path), true);
            }
        }

        private static string Built(string path) => Path.ChangeExtension(path, null) + BuiltSuffix;

        // PrefsGUI reads and writes the project's file (the show's Scene is open), so it is saved and read again.
        private static bool UsesProjectStore()
        {
            try
            {
                return Path.GetFullPath(PrefsKvsPathSelector.Path).TrimEnd('/') ==
                       Path.GetFullPath(Path.Combine(ProjectShowFolder, "Prefs")).TrimEnd('/');
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Key by key: what the app has that differs from what it was built with goes into the project's file.
        private static int CarryPrefs(string appPath, string builtPath, string projectPath)
        {
            var app = ReadPrefs(appPath);
            var built = ReadPrefs(builtPath).ToDictionary(entry => entry.key, entry => entry.value);
            var project = File.Exists(projectPath) ? ReadPrefs(projectPath) : new List<PrefsEntry>();
            var index = new Dictionary<string, int>();
            for (var i = 0; i < project.Count; i++) index[project[i].key] = i;

            var carried = 0;
            foreach (var entry in app)
            {
                if (built.TryGetValue(entry.key, out var was) && was == entry.value) continue;

                if (index.TryGetValue(entry.key, out var at))
                {
                    if (project[at].value == entry.value) continue;

                    project[at] = entry;
                }
                else
                {
                    index[entry.key] = project.Count;
                    project.Add(entry);
                }

                carried++;
            }

            // Taken out in the app (and left as built in the project).
            var inApp = new HashSet<string>(app.Select(entry => entry.key));
            var removed = built.Where(pair => !inApp.Contains(pair.Key)).Select(pair => pair.Key).ToHashSet();
            carried += project.RemoveAll(entry => removed.Contains(entry.key) && built[entry.key] == entry.value);

            File.WriteAllText(projectPath, JsonUtility.ToJson(new PrefsList { list = project }, true));
            return carried;
        }

        // A whole file: the app's, when it changed it.
        private static bool CarryFile(string appPath, string builtPath, string projectPath)
        {
            var app = File.ReadAllText(appPath);
            var built = File.ReadAllText(builtPath);
            if (app == built) return false;

            if (File.Exists(projectPath) && File.ReadAllText(projectPath) != built)
                Debug.LogWarning($"[ShowBuild] {Path.GetFileName(projectPath)} was changed in the Editor and in the " +
                                 "app; the app's is kept.");
            File.WriteAllText(projectPath, app);
            return true;
        }

        private static List<PrefsEntry> ReadPrefs(string path) =>
            JsonUtility.FromJson<PrefsList>(File.ReadAllText(path))?.list ?? new List<PrefsEntry>();

        [Serializable]
        private struct PrefsEntry
        {
            public string key;
            public string value;
        }

        [Serializable]
        private sealed class PrefsList
        {
            public List<PrefsEntry> list = new();
        }
    }
}
