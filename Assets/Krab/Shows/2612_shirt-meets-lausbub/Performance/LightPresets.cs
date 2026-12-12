using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    /// <summary>
    /// Lights presets (cues, as a lighting desk has them): named sets of the lights' settings that move and shape
    /// them (the keys given), saved in a JSON file under StreamingAssets. Applying one fades its numbers over the
    /// beats set (0 at once); its choices and switches change as the fade starts.
    /// </summary>
    public sealed class LightPresets
    {
        private const string FileName = "LightPresets.json";

        private readonly string _path;
        private readonly string[] _keys;
        private readonly List<Fade> _fading = new();
        private readonly Dictionary<string, PrefsParam> _found = new();
        private File _file = new();
        private float _progress = 1f;
        private float _beats;
        private bool _filled;

        public LightPresets(IEnumerable<string> keys)
        {
            _keys = keys.ToArray();
            _path = Path.Combine(Application.streamingAssetsPath, "Krab", "ShirtMeetsLausbub", FileName);
            Load();
        }

        /// <summary>The presets' names in order.</summary>
        public IReadOnlyList<string> Names => _file.presets.Select(preset => preset.name).ToList();

        public int Count => _file.presets.Count;

        /// <summary>The preset applied last (the one the lights are in or fading to), -1 for none.</summary>
        public int Current { get; private set; } = -1;

        /// <summary>Raised when the presets themselves change (saved, renamed, deleted), for the chips.</summary>
        public event Action Changed;

        /// <summary>Moves the lights to preset index over beats (0 at once).</summary>
        public void Apply(int index, float beats)
        {
            if (index < 0 || index >= Count) return;

            FillMissing();
            Current = index;
            _fading.Clear();
            foreach (var value in _file.presets[index].values)
            {
                // Keys a preset saved before they became global are left as they are.
                if (!_keys.Contains(value.key)) continue;

                var param = Find(value.key);
                if (param == null) continue;

                switch (param)
                {
                    case PrefsFloat number when beats > 0f:
                        _fading.Add(new Fade(number, number.Get(), value.value));
                        break;
                    case PrefsFloat number:
                        number.Set(value.value);
                        break;
                    case PrefsInt whole:
                        whole.Set(Mathf.RoundToInt(value.value));
                        break;
                    case PrefsBool flag:
                        flag.Set(value.value > 0.5f);
                        break;
                }
            }

            _beats = beats;
            _progress = _fading.Count > 0 ? 0f : 1f;
        }

        // Presets saved before a key was theirs get it as it is now, once, so every preset holds all of them and
        // moving to one sets them all (none carried over from the last).
        private void FillMissing()
        {
            if (_filled) return;

            _filled = true;
            var now = Capture();
            var added = false;
            foreach (var preset in _file.presets)
            {
                var keys = new HashSet<string>(preset.values.Select(value => value.key));
                foreach (var value in now.Where(value => !keys.Contains(value.key)))
                {
                    preset.values.Add(new Value { key = value.key, value = value.value });
                    added = true;
                }
            }

            if (added) Save();
        }

        /// <summary>The preset after the current one (the first after none), over beats.</summary>
        public void Next(float beats)
        {
            if (Count > 0) Apply((Current + 1) % Count, beats);
        }

        /// <summary>Goes on with a fade: seconds this frame at bpm.</summary>
        public void Tick(float seconds, float bpm)
        {
            if (_progress >= 1f) return;

            _progress = Mathf.Min(1f, _progress + seconds * Mathf.Max(bpm, 1f) / 60f / Mathf.Max(_beats, 1e-3f));
            var eased = Mathf.SmoothStep(0f, 1f, _progress);
            foreach (var fade in _fading) fade.Param.Set(Mathf.Lerp(fade.From, fade.To, eased));
            if (_progress >= 1f) _fading.Clear();
        }

        /// <summary>Saves the lights as they are now as a new preset at the end.</summary>
        public void SaveNew(string name)
        {
            _file.presets.Add(new Preset { name = UniqueName(name), values = Capture() });
            Current = Count - 1;
            Save();
        }

        /// <summary>Saves the lights as they are now over preset index.</summary>
        public void Overwrite(int index)
        {
            if (index < 0 || index >= Count) return;

            _file.presets[index].values = Capture();
            Save();
        }

        public void Rename(int index, string name)
        {
            if (index < 0 || index >= Count || string.IsNullOrWhiteSpace(name)) return;

            _file.presets[index].name = UniqueName(name.Trim(), index);
            Save();
        }

        public void Delete(int index)
        {
            if (index < 0 || index >= Count) return;

            _file.presets.RemoveAt(index);
            if (Current == index) Current = -1;
            else if (Current > index) Current--;
            Save();
        }

        /// <summary>Moves preset index one place earlier (-1) or later (+1).</summary>
        public void Move(int index, int by)
        {
            var to = index + by;
            if (index < 0 || index >= Count || to < 0 || to >= Count) return;

            (_file.presets[index], _file.presets[to]) = (_file.presets[to], _file.presets[index]);
            if (Current == index) Current = to;
            else if (Current == to) Current = index;
            Save();
        }

        private List<Value> Capture()
        {
            var values = new List<Value>();
            foreach (var key in _keys)
            {
                var param = Find(key);
                if (param == null) continue;

                float? value = param switch
                {
                    PrefsFloat number => number.Get(),
                    PrefsInt whole => whole.Get(),
                    PrefsBool flag => flag.Get() ? 1f : 0f,
                    _ => null
                };
                if (value.HasValue) values.Add(new Value { key = key, value = value.Value });
            }

            return values;
        }

        // The setting under key, also where its owner put a prefix before it ("World." + key).
        private PrefsParam Find(string key)
        {
            if (_found.TryGetValue(key, out var param) && param != null) return param;

            if (!PrefsParam.allDic.TryGetValue(key, out param))
            {
                var suffix = "." + key;
                param = PrefsParam.allDic.FirstOrDefault(pair => pair.Key.EndsWith(suffix, StringComparison.Ordinal)).Value;
            }

            if (param != null) _found[key] = param;
            return param;
        }

        private string UniqueName(string name, int except = -1)
        {
            var root = string.IsNullOrWhiteSpace(name) ? "照明" : name;
            var unique = root;
            for (var n = 2; _file.presets.Where((_, i) => i != except).Any(preset => preset.name == unique); n++)
                unique = $"{root} {n}";
            return unique;
        }

        private void Load()
        {
            try
            {
                if (System.IO.File.Exists(_path))
                    _file = JsonUtility.FromJson<File>(System.IO.File.ReadAllText(_path)) ?? new File();
            }
            catch (Exception exception)
            {
                Debug.LogError($"{nameof(LightPresets)} could not read {_path}: {exception.Message}");
                _file = new File();
            }

            _file.presets ??= new List<Preset>();
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                System.IO.File.WriteAllText(_path, JsonUtility.ToJson(_file, true));
            }
            catch (Exception exception)
            {
                Debug.LogError($"{nameof(LightPresets)} could not write {_path}: {exception.Message}");
            }

            Changed?.Invoke();
        }

        private readonly struct Fade
        {
            public Fade(PrefsFloat param, float from, float to)
            {
                Param = param;
                From = from;
                To = to;
            }

            public PrefsFloat Param { get; }

            public float From { get; }

            public float To { get; }
        }

        // The JSON's shape (JsonUtility: public fields, lower case as written in the file).
        [Serializable]
        private sealed class File
        {
            public List<Preset> presets = new();
        }

        [Serializable]
        private sealed class Preset
        {
            public string name;
            public List<Value> values = new();
        }

        [Serializable]
        private sealed class Value
        {
            public string key;
            public float value;
        }
    }
}
