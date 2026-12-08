using System;
using System.Collections.Generic;
using System.IO;
using Krab.ShapeSynth.Core.Presets;
using Newtonsoft.Json;

namespace Krab.ShapeSynth.Unity.Persistence
{
    // The shared Value library: one file next to the preset folder.
    public sealed partial class PresetRepository
    {
        /// <summary>Reads the shared Value library; a missing file is an empty library.</summary>
        public List<PresetValue> LoadValues()
        {
            if (!File.Exists(ValuesPath)) return new List<PresetValue>();

            ValueLibraryFile library;
            try
            {
                var token = ParseStrict(File.ReadAllText(ValuesPath), "Value library");
                var schemaVersion = token.Value<int>("SchemaVersion");
                if (schemaVersion != ValuesSchemaVersion)
                {
                    throw new ArgumentException(
                        $"Unsupported Value library SchemaVersion {schemaVersion} (current {ValuesSchemaVersion}).");
                }

                library = token.ToObject<ValueLibraryFile>(JsonSerializer.Create(JsonSettings()));
            }
            catch (JsonException exception)
            {
                throw new ArgumentException("Invalid Value library JSON: " + exception.Message, exception);
            }

            var values = library?.Values ?? throw new ArgumentException("Value library JSON has no Values.");
            PresetCompiler.ValidateValues(values);
            return values;
        }

        public void SaveValues(IReadOnlyList<PresetValue> values)
        {
            // Validate before touching the previous file.
            PresetCompiler.ValidateValues(values);
            var library = new ValueLibraryFile { SchemaVersion = ValuesSchemaVersion, Values = new List<PresetValue>(values) };
            WriteAtomically(ValuesPath, JsonConvert.SerializeObject(library, Formatting.Indented, JsonSettings()));
        }

        /// <summary>The Value library file's write time and size, or empty when there is no file.</summary>
        public string ValuesSignature()
        {
            if (!File.Exists(ValuesPath)) return string.Empty;

            var file = new FileInfo(ValuesPath);
            return file.LastWriteTimeUtc.Ticks + "|" + file.Length;
        }

        /// <summary>Values as JSON, in the library's own settings; equal text means equal Values.</summary>
        public static string SerializeValues(IReadOnlyList<PresetValue> values) =>
            JsonConvert.SerializeObject(values, JsonSettings());

        [Serializable]
        private sealed class ValueLibraryFile
        {
            public int SchemaVersion;
            public List<PresetValue> Values;
        }
    }
}
