using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PrefsGUI;
using UnityEngine;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    // Look: each zone's settings, stored when leaving it and blended back in when it returns.
    public sealed partial class WorldZones
    {
        private void ResetLook()
        {
            var index = _target >= 0 ? _target : Current;
            _stored[index].Set("");
            if (_target < 0) ApplyLook(StartingLook(index));
        }

        // The keys after WorldPrefsScope put its prefix on them.
        private void FindParams()
        {
            _params.Clear();
            var prefix = _scope && !string.IsNullOrEmpty(_scope.Prefix) ? _scope.Prefix + PrefsKeyUtility.separator : "";
            var byKey = new Dictionary<string, PrefsParam>();
            foreach (var param in PrefsParam.all)
                byKey[param.key] = param;

            foreach (var key in LookKeys)
            {
                if (byKey.TryGetValue(prefix + key, out var param) || byKey.TryGetValue(key, out param))
                    _params[key] = param;
                else
                    Debug.LogWarning($"{nameof(WorldZones)} could not find the setting {key}.", this);
            }
        }

        private Dictionary<string, string> StartingLook(int index)
        {
            var look = ReadLook();
            foreach (var entry in _zones[index].Look)
                look[entry.Key] = entry.Value;

            return look;
        }

        // The world's stored look, or its starting look before it was first left.
        private Dictionary<string, string> StoredLook(int index)
        {
            var text = _stored[index].Get();
            if (string.IsNullOrEmpty(text)) return StartingLook(index);

            var look = ReadLook();
            foreach (var line in text.Split('\n'))
            {
                var split = line.IndexOf('=');
                if (split > 0) look[line[..split]] = line[(split + 1)..];
            }

            return look;
        }

        private void StoreLook(int index)
        {
            var builder = new StringBuilder();
            foreach (var (key, value) in ReadLook())
                builder.Append(key).Append('=').Append(value).Append('\n');

            var text = builder.ToString();
            if (_stored[index].Get() != text) _stored[index].Set(text);
        }

        private Dictionary<string, string> ReadLook()
        {
            var look = new Dictionary<string, string>();
            foreach (var (key, param) in _params)
            {
                var value = Format(param);
                if (value != null) look[key] = value;
            }

            return look;
        }

        private void ApplyLook(Dictionary<string, string> look) => BlendLook(look, look, 1f, true);

        // Numbers and colors blend; switches flip at the middle.
        private void BlendLook(Dictionary<string, string> from, Dictionary<string, string> to, float t, bool past)
        {
            foreach (var (key, param) in _params)
            {
                if (!to.TryGetValue(key, out var toText)) continue;
                if (!from.TryGetValue(key, out var fromText)) fromText = toText;

                switch (param)
                {
                    case PrefsFloat number when TryFloat(fromText, out var a) && TryFloat(toText, out var b):
                        number.Set(Mathf.Lerp(a, b, t));
                        break;
                    case PrefsInt integer when TryFloat(fromText, out var a) && TryFloat(toText, out var b):
                        integer.Set(Mathf.RoundToInt(Mathf.Lerp(a, b, t)));
                        break;
                    case PrefsColor color when ColorUtility.TryParseHtmlString(fromText, out var a) &&
                                               ColorUtility.TryParseHtmlString(toText, out var b):
                        color.Set(Color.Lerp(a, b, t));
                        break;
                    case PrefsBool flag when bool.TryParse(past ? toText : fromText, out var value):
                        flag.Set(value);
                        break;
                }
            }
        }

        private static string Format(PrefsParam param)
        {
            return param switch
            {
                PrefsFloat number => number.Get().ToString("R", CultureInfo.InvariantCulture),
                PrefsInt integer => integer.Get().ToString(CultureInfo.InvariantCulture),
                PrefsColor color => "#" + ColorUtility.ToHtmlStringRGBA(color.Get()),
                PrefsBool flag => flag.Get() ? "true" : "false",
                _ => null
            };
        }

        private static bool TryFloat(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
