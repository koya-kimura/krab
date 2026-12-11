using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Krab.ShapeSynth.Core.Presets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Krab.ShapeSynth.Unity.Persistence
{
    /// <summary>
    /// Stores validated preset documents as separate JSON files, and the Values they share as one library file
    /// next to the preset folder. A loaded preset gets the library attached as its Values. By default they live under
    /// StreamingAssets/Krab/ShapeSynth, kept in Git with the performance.
    /// </summary>
    public sealed partial class PresetRepository
    {
        public const string RelativeRoot = "Krab/ShapeSynth/Presets";
        public const string ValuesFileName = "Values.json";
        private const int ValuesSchemaVersion = 1;

        public PresetRepository(string directoryPath = null, string valuesPath = null)
        {
            DirectoryPath = directoryPath ?? System.IO.Path.Combine(Application.streamingAssetsPath, RelativeRoot);
            ValuesPath = valuesPath ?? System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(DirectoryPath)
                    .TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)),
                ValuesFileName);
        }

        public string DirectoryPath { get; }

        public string ValuesPath { get; }

        public bool Exists(string id)
        {
            return File.Exists(GetFilePath(id));
        }

        /// <summary>Loads the preset with the shared Values read from disk.</summary>
        public PresetDocument Load(string id)
        {
            return Load(id, LoadValues());
        }

        /// <summary>Loads the preset and attaches the given Values (kept by reference) before validating it.</summary>
        public PresetDocument Load(string id, List<PresetValue> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));

            var path = GetFilePath(id);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Preset '{id}' was not found.", path);
            }

            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Preset JSON is empty.", nameof(id));
            }

            PresetDocument document;
            try
            {
                var token = ParseStrict(json, "Preset");

                // Older schemas are not migrated. Reject them before deserializing, so the error names the
                // version instead of the first field that no longer exists.
                // SchemaVersion 6 is 7 without local Values, so it is read as is.
                var schemaVersion = token.Value<int>("SchemaVersion");
                if (schemaVersion == 6) token["SchemaVersion"] = PresetDocument.CurrentSchemaVersion;
                else if (schemaVersion != PresetDocument.CurrentSchemaVersion)
                {
                    throw new ArgumentException(
                        $"Unsupported SchemaVersion {schemaVersion} (current {PresetDocument.CurrentSchemaVersion}). " +
                        "Old presets are not migrated; delete the file or re-create the preset.");
                }

                document = token.ToObject<PresetDocument>(JsonSerializer.Create(JsonSettings()));
            }
            catch (JsonException exception)
            {
                throw new ArgumentException("Invalid preset JSON: " + exception.Message, exception);
            }

            if (document == null)
            {
                throw new ArgumentException("Preset JSON has no document.", nameof(id));
            }

            document.Values = values;
            document.Validate();
            if (!string.Equals(document.Id, id, StringComparison.Ordinal))
            {
                throw new ArgumentException("Preset document ID does not match its file name.", nameof(id));
            }

            return document;
        }

        /// <summary>
        /// Write times of the preset folder and the Value library, to notice saves from elsewhere. Presets are saved
        /// by replacing the file (<see cref="WriteAtomically"/>), which changes the folder's write time, so the folder
        /// is checked instead of every file: checking hundreds of files each second took milliseconds on the main
        /// thread. A preset edited in place by another program is noticed at the next save or restart.
        /// </summary>
        public string FilesSignature()
        {
            var folder = Directory.Exists(DirectoryPath) ? Directory.GetLastWriteTimeUtc(DirectoryPath).Ticks : 0L;
            var values = File.Exists(ValuesPath) ? File.GetLastWriteTimeUtc(ValuesPath).Ticks : 0L;
            return folder + "|" + values;
        }

        public IReadOnlyList<PresetDocument> List()
        {
            return List(out _);
        }

        /// <summary>Lists valid documents and returns malformed entries as readable errors.</summary>
        public IReadOnlyList<PresetDocument> List(out IReadOnlyList<string> errors)
        {
            var documents = new List<PresetDocument>();
            var failures = new List<string>();
            List<PresetValue> values;
            try
            {
                values = LoadValues();
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException)
            {
                errors = new[] { $"{ValuesFileName}: {exception.Message}" };
                return documents;
            }

            foreach (var file in PresetFiles())
            {
                var id = System.IO.Path.GetFileNameWithoutExtension(file);
                try
                {
                    documents.Add(Load(id, values));
                }
                catch (Exception exception) when (exception is ArgumentException || exception is IOException)
                {
                    failures.Add($"{System.IO.Path.GetFileName(file)}: {exception.Message}");
                }
            }

            errors = failures;
            return documents;
        }

        /// <summary>
        /// A deep copy of the preset under a new ID and name, sharing the same Value library. Node IDs are kept: they
        /// only need to be unique inside one preset. Nothing is written; save the copy to keep it.
        /// </summary>
        public PresetDocument Duplicate(PresetDocument document, string name)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));

            var json = JsonConvert.SerializeObject(document, JsonSettings());
            var copy = JsonConvert.DeserializeObject<PresetDocument>(json, JsonSettings());
            copy.Id = PresetDocument.NewId();
            copy.Name = name;
            copy.Values = document.Values;
            return copy;
        }

        public void Save(PresetDocument document)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));

            // Validate before touching the previous file.
            document.Validate();
            var json = JsonConvert.SerializeObject(document, Formatting.Indented, JsonSettings());
            WriteAtomically(GetFilePath(document.Id), json);
        }

        private static JObject ParseStrict(string json, string label)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException(label + " JSON is empty.");

            using (var reader = new JsonTextReader(new StringReader(json)) { MaxDepth = 256 })
            {
                var loadSettings = new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                };
                var token = JObject.Load(reader, loadSettings);
                if (reader.Read()) throw new ArgumentException($"Unexpected content after {label} JSON.");
                if (token["SchemaVersion"]?.Type != JTokenType.Integer)
                    throw new ArgumentException(label + " JSON requires an integer SchemaVersion.");

                return token;
            }
        }

        private static void WriteAtomically(string path, string json)
        {
            var directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json);
                if (File.Exists(path))
                {
                    File.Replace(temporary, path, null);
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        private static JsonSerializerSettings JsonSettings()
        {
            return new JsonSerializerSettings
            {
                MaxDepth = 256,
                TypeNameHandling = TypeNameHandling.None,
                MissingMemberHandling = MissingMemberHandling.Error
            };
        }

        private string GetFilePath(string id)
        {
            PresetDocument.RequireId(id);
            return System.IO.Path.Combine(DirectoryPath, id + ".json");
        }

        /// <summary>The preset files, in ordinal name order; none when the folder does not exist.</summary>
        private string[] PresetFiles()
        {
            if (!Directory.Exists(DirectoryPath)) return Array.Empty<string>();

            var files = Directory.GetFiles(DirectoryPath, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }
    }
}
