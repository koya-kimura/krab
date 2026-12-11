using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// Lets another world reuse the Arbor components with settings of its own: before anything reads them, puts a
    /// prefix on the keys of every PrefsGUI setting of the show's world components in this scene
    /// ("Skyline.Arbor Fog"), and gives some of them other starting values. Saved values still win over the starting values.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class WorldPrefsScope : MonoBehaviour
    {
        private const string Namespace = "Krab.Shows.ShirtMeetsLausbub.World";

        [SerializeField] private string _prefix = "Skyline";

        [Tooltip("Starting values by the setting's original key: numbers, true / false, or colors as #RRGGBB.")]
        [SerializeField] private List<Default> _defaults = new();

        private void Awake()
        {
            if (string.IsNullOrEmpty(_prefix)) return;

            var defaults = new Dictionary<string, string>();
            foreach (var entry in _defaults)
                defaults[entry.Key] = entry.Value;

            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var behaviour in behaviours)
            {
                if (behaviour.gameObject.scene != gameObject.scene) continue;

                var type = behaviour.GetType();
                if (type.Namespace == null || !type.Namespace.StartsWith(Namespace, StringComparison.Ordinal)) continue;

                foreach (var prefs in FindPrefs(behaviour))
                    Scope(prefs, defaults);
            }
        }

        public string Prefix
        {
            get => _prefix;
            set => _prefix = value;
        }

        /// <summary>Sets a starting value by the setting's original key (number, true / false, or #RRGGBB).</summary>
        public void SetDefault(string key, string value)
        {
            _defaults.RemoveAll(entry => entry.Key == key);
            _defaults.Add(new Default(key, value));
        }

        private static IEnumerable<PrefsParam> FindPrefs(MonoBehaviour behaviour)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (var type = behaviour.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                foreach (var field in type.GetFields(flags | BindingFlags.DeclaredOnly))
                {
                    var value = field.GetValue(behaviour);
                    if (value is PrefsParam prefs)
                    {
                        yield return prefs;
                    }
                    else if (value is IEnumerable<PrefsParam> many)
                    {
                        foreach (var item in many)
                            yield return item;
                    }
                }
            }
        }

        private void Scope(PrefsParam prefs, Dictionary<string, string> defaults)
        {
            var original = prefs.key;
            var prefix = _prefix + PrefsKeyUtility.separator;
            if (original.StartsWith(prefix, StringComparison.Ordinal)) return;

            prefs.key = prefix + original;
            if (defaults.TryGetValue(original, out var text)) SetDefaultValue(prefs, text);
        }

        // PrefsGUI keeps the default in a protected field of PrefsParamOuter<T>; it is read when nothing is saved.
        private static void SetDefaultValue(PrefsParam prefs, string text)
        {
            for (var type = prefs.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField("defaultValue", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null) continue;

                if (TryParse(text, field.FieldType, out var value)) field.SetValue(prefs, value);
                else Debug.LogWarning($"{nameof(WorldPrefsScope)} could not read '{text}' for {prefs.key}.");

                return;
            }
        }

        private static bool TryParse(string text, Type type, out object value)
        {
            value = null;
            var culture = CultureInfo.InvariantCulture;
            if (type == typeof(float) && float.TryParse(text, NumberStyles.Float, culture, out var number))
                value = number;
            else if (type == typeof(int) && int.TryParse(text, NumberStyles.Integer, culture, out var integer))
                value = integer;
            else if (type == typeof(bool) && bool.TryParse(text, out var flag))
                value = flag;
            else if (type == typeof(Color) && ColorUtility.TryParseHtmlString(text, out var color))
                value = color;

            return value != null;
        }

        [Serializable]
        private struct Default
        {
            [SerializeField] private string _key;
            [SerializeField] private string _value;

            public Default(string key, string value)
            {
                _key = key;
                _value = value;
            }

            public string Key => _key;

            public string Value => _value;
        }
    }
}
