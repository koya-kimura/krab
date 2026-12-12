using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace Krab.Shows.ShirtMeetsLausbub.Editor
{
    /// <summary>
    /// Keeps the show's build light: it builds the show's Scene alone (a warning names any other one in the build),
    /// and the build's StreamingAssets keeps only what the show reads (its settings and light presets, Type Layout's
    /// fonts, its logo). Unity copies the whole folder, so what else is there (the Labs' videos, ShapeSynth's presets)
    /// is taken out of the built app after; a Mac app is signed again (ad hoc) since its contents changed. What was
    /// edited in the app it replaces is carried into the project first (ShowBuild.Carry.cs).
    /// </summary>
    public sealed partial class ShowBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public const string ScenePath = "Assets/Krab/Shows/2612_shirt-meets-lausbub/2612_shirt-meets-lausbub.unity";

        // Under StreamingAssets, with / between parts. A folder above one of these is kept only for its sake.
        private static readonly string[] Kept =
        {
            "Krab/ShirtMeetsLausbub",
            "Krab/TypeLayout",
            "Private/Shows/2612",
            "Private/TypeLayout"
        };

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!IsShowBuild(report)) return;

            CarryAppEdits(report.summary.outputPath);
            var others = EditorBuildSettings.scenes.Where(scene => scene.enabled && scene.path != ScenePath)
                .Select(scene => scene.path).ToArray();
            if (others.Length > 0)
                Debug.LogWarning($"[ShowBuild] The build has Scenes besides the show's: {string.Join(", ", others)}");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (!IsShowBuild(report)) return;

            var output = report.summary.outputPath;
            var streamingAssets = FindStreamingAssets(output);
            if (streamingAssets == null)
            {
                Debug.LogWarning($"[ShowBuild] No StreamingAssets found in {output}; nothing taken out.");
                return;
            }

            var removed = Prune(streamingAssets, string.Empty);
            Debug.Log($"[ShowBuild] Took {removed} unused item(s) out of {streamingAssets}.");
            RecordBuilt(streamingAssets);
            if (report.summary.platform == BuildTarget.StandaloneOSX) SignAgain(output);
        }

        // The show's Scene is the first in the build.
        private static bool IsShowBuild(BuildReport report)
        {
            var first = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled);
            return first != null && first.path == ScenePath &&
                   (report.summary.platform == BuildTarget.StandaloneOSX ||
                    report.summary.platform == BuildTarget.StandaloneWindows ||
                    report.summary.platform == BuildTarget.StandaloneWindows64);
        }

        // A Mac app: <app>/Contents/Resources/Data/StreamingAssets; Windows: <dir>/<name>_Data/StreamingAssets.
        private static string FindStreamingAssets(string output)
        {
            var candidates = new[]
            {
                Path.Combine(output, "Contents", "Resources", "Data", "StreamingAssets"),
                Path.Combine(Path.GetDirectoryName(output) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(output) + "_Data", "StreamingAssets")
            };
            return candidates.FirstOrDefault(Directory.Exists);
        }

        // Deletes what is neither kept nor above something kept; files right under StreamingAssets stay (Unity's own).
        private static int Prune(string root, string relative)
        {
            var removed = 0;
            var folder = relative.Length == 0 ? root : Path.Combine(root, relative);
            foreach (var directory in Directory.GetDirectories(folder))
            {
                var path = Join(relative, Path.GetFileName(directory));
                if (Kept.Any(kept => path == kept || path.StartsWith(kept + "/"))) continue;

                if (Kept.Any(kept => kept.StartsWith(path + "/")))
                {
                    removed += Prune(root, path);
                    continue;
                }

                Directory.Delete(directory, true);
                removed++;
            }

            if (relative.Length == 0) return removed;

            foreach (var file in Directory.GetFiles(folder))
            {
                File.Delete(file);
                removed++;
            }

            return removed;
        }

        private static string Join(string relative, string name) => relative.Length == 0 ? name : relative + "/" + name;

        private static void SignAgain(string app)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo("codesign", $"--force --deep --sign - \"{app}\"")
                {
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                });
                if (process == null) return;

                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0) Debug.LogWarning($"[ShowBuild] codesign failed: {error}");
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[ShowBuild] codesign could not run: {exception.Message}");
            }
        }
    }
}
