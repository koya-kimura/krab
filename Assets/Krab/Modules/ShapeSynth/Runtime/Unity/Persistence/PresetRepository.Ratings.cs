using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Krab.ShapeSynth.Unity.Persistence
{
    // Gallery ratings: one file next to the Value library, kept apart from the presets.
    public sealed partial class PresetRepository
    {
        public const string RatingsFileName = "Ratings.json";
        public const int MaxRating = 5;

        /// <summary>Gallery ratings by preset ID, next to the Value library. Kept apart from the presets.</summary>
        public string RatingsPath =>
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(ValuesPath) ?? string.Empty, RatingsFileName);

        /// <summary>Ratings (1–5) by preset ID; a missing or unreadable file is no ratings.</summary>
        public Dictionary<string, int> LoadRatings()
        {
            try
            {
                if (!File.Exists(RatingsPath)) return new Dictionary<string, int>();

                var file = JsonConvert.DeserializeObject<RatingsFile>(File.ReadAllText(RatingsPath));
                return ValidRatings(file?.Ratings ?? new Dictionary<string, int>());
            }
            catch (Exception exception) when (exception is JsonException || exception is IOException)
            {
                return new Dictionary<string, int>();
            }
        }

        /// <summary>Writes the ratings; 0 or out-of-range entries are left out.</summary>
        public void SaveRatings(IReadOnlyDictionary<string, int> ratings)
        {
            if (ratings == null) throw new ArgumentNullException(nameof(ratings));

            var file = new RatingsFile
            {
                Ratings = ValidRatings(ratings)
            };
            WriteAtomically(RatingsPath, JsonConvert.SerializeObject(file, Formatting.Indented));
        }

        [Serializable]
        private sealed class RatingsFile
        {
            public int SchemaVersion = 1;
            public Dictionary<string, int> Ratings = new();
        }

        private static Dictionary<string, int> ValidRatings(IEnumerable<KeyValuePair<string, int>> ratings) =>
            ratings.Where(pair => pair.Value >= 1 && pair.Value <= MaxRating)
                .ToDictionary(pair => pair.Key, pair => pair.Value);
    }
}
