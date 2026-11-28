using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Krab.ImageLayer.Unity.Loading
{
    /// <summary>
    /// Locates image libraries: one folder per library under StreamingAssets/Krab/ImageLayer/Libraries (public, in
    /// Git) or StreamingAssets/Private/ImageLayer/Libraries (local only, ignored by Git). A private library wins
    /// over a public one of the same name.
    /// </summary>
    public static class ImageLibraryPaths
    {
        public const string RelativeRoot = "Krab/ImageLayer/Libraries";
        public const string PrivateRelativeRoot = "Private/ImageLayer/Libraries";

        public static string Root => Path.Combine(Application.streamingAssetsPath, RelativeRoot);

        public static string PrivateRoot => Path.Combine(Application.streamingAssetsPath, PrivateRelativeRoot);

        public static bool IsPrivate(string libraryName) => Directory.Exists(Path.Combine(PrivateRoot, libraryName));

        public static string LibraryFolder(string libraryName) =>
            Path.Combine(IsPrivate(libraryName) ? PrivateRoot : Root, libraryName);

        /// <summary>Library folder names from both roots in natural order. Empty when neither root exists.</summary>
        public static IReadOnlyList<string> ListLibraries()
        {
            var names = new List<string>();
            AddLibraries(PrivateRoot, names);
            AddLibraries(Root, names);
            names.Sort(Core.Library.NaturalOrder.Instance);
            return names;
        }

        /// <summary>Every file below the library folder, relative to it with '/' separators.</summary>
        public static List<string> ListFiles(string libraryFolder)
        {
            var files = new List<string>();
            int prefixLength = libraryFolder.TrimEnd('/', '\\').Length + 1;
            foreach (var path in Directory.EnumerateFiles(libraryFolder, "*", SearchOption.AllDirectories))
                files.Add(path.Substring(prefixLength).Replace('\\', '/'));

            return files;
        }

        private static void AddLibraries(string root, List<string> names)
        {
            if (!Directory.Exists(root)) return;

            foreach (var directory in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(directory);
                if (!name.StartsWith(".", StringComparison.Ordinal) && !names.Contains(name)) names.Add(name);
            }
        }
    }
}
