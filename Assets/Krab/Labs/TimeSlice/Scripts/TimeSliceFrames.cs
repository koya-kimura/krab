using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace Krab.Labs.TimeSlice
{
    /// <summary>
    /// One set of same-sized frames in time order, packed into a compressed texture array. Decoding is spread over
    /// several Unity frames so the output keeps running while a set loads.
    /// </summary>
    public sealed class TimeSliceFrames : IDisposable
    {
        private const string FolderName = "Labs/TimeSlice";

        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg" };

        private TimeSliceFrames(Texture2DArray texture, int width, int height)
        {
            Texture = texture;
            Width = width;
            Height = height;
        }

        public Texture2DArray Texture { get; }

        public int Width { get; }

        public int Height { get; }

        public int Count => Texture.depth;

        /// <summary>Set folders under StreamingAssets/Private and StreamingAssets/Krab, Private first.</summary>
        public static IReadOnlyList<string> ListSets()
        {
            var sets = new List<string>();
            foreach (var root in Roots())
            {
                if (!Directory.Exists(root)) continue;

                foreach (var folder in Directory.GetDirectories(root).OrderBy(Path.GetFileName, StringComparer.Ordinal))
                {
                    var name = Path.GetFileName(folder);
                    if (!sets.Contains(name) && ListFrames(folder).Count > 0) sets.Add(name);
                }
            }

            return sets;
        }

        /// <param name="onProgress">Receives 0..1 as frames finish.</param>
        public static async Awaitable<TimeSliceFrames> LoadAsync(
            string setName, Action<float> onProgress, CancellationToken cancellationToken)
        {
            var folder = Roots().Select(root => Path.Combine(root, setName)).FirstOrDefault(Directory.Exists);
            if (folder == null) throw new DirectoryNotFoundException($"Time slice set not found: {setName}");

            var files = ListFrames(folder);
            if (files.Count == 0) throw new FileNotFoundException($"No frames in {folder}");

            Texture2DArray array = null;
            Texture2D decoded = null;
            try
            {
                for (int index = 0; index < files.Count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var bytes = await File.ReadAllBytesAsync(files[index], cancellationToken);
                    if (decoded) UnityEngine.Object.Destroy(decoded);
                    decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!decoded.LoadImage(bytes)) throw new InvalidDataException($"Not a readable image: {files[index]}");

                    // Compressed slices keep a long set small (1080p DXT1 is about 1 MB instead of 8 MB).
                    decoded.Compress(false);
                    decoded.Apply(false);
                    array ??= new Texture2DArray(decoded.width, decoded.height, files.Count, decoded.format, false)
                    {
                        name = setName,
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    if (decoded.width != array.width || decoded.height != array.height || decoded.format != array.format)
                        throw new InvalidDataException($"{Path.GetFileName(files[index])} differs in size or format.");

                    Graphics.CopyTexture(decoded, 0, 0, array, index, 0);
                    onProgress?.Invoke((index + 1f) / files.Count);
                    await Awaitable.NextFrameAsync(cancellationToken);
                }

                var frames = new TimeSliceFrames(array, array.width, array.height);
                array = null;
                return frames;
            }
            finally
            {
                if (decoded) UnityEngine.Object.Destroy(decoded);
                if (array) UnityEngine.Object.Destroy(array);
            }
        }

        public void Dispose()
        {
            if (Texture) UnityEngine.Object.Destroy(Texture);
        }

        private static IEnumerable<string> Roots()
        {
            yield return Path.Combine(Application.streamingAssetsPath, "Private", FolderName);
            yield return Path.Combine(Application.streamingAssetsPath, "Krab", FolderName);
        }

        // File names sort as time order (000.png, 001.png, …).
        private static List<string> ListFrames(string folder)
        {
            return Directory.GetFiles(folder)
                .Where(file => Extensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .ToList();
        }
    }
}
