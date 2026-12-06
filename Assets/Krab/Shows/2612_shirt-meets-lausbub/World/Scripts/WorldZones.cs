using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using Unity.Cinemachine;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// Moves the show between its worlds, which all stand in one place (the bathhouse in the middle of the city, the sea
    /// under its bath, the forest in a ring around the city). A move fades the look (sky, fog, light) over a few
    /// beats and swaps the camera's loop at the middle, under a whiteout of fog. Each world keeps its own look: what
    /// was set while in a world is stored for it when leaving (and every second).
    /// </summary>
    [DisallowMultipleComponent]
    [UiTarget("World", "World Zones")]
    public sealed class WorldZones : MonoBehaviour, IUiTarget
    {
        private const string MidiPrefix = "World.Zones.";
        private const int MaxZones = 8;
        private const float FallbackBeatsPerSecond = 2f;
        private const float StoreIntervalSeconds = 1f;
        private const float MinWhiteoutDensity = 0.08f;
        private const string FogDensityKey = "Arbor Fog Density";

        // The look a world keeps: settings of ArborAtmosphere, the post effects and the camera.
        private static readonly string[] LookKeys =
        {
            "Arbor Sky Zenith", "Arbor Sky Horizon", "Arbor Sky Ground", "Arbor Sky Mottling", "Arbor Ground Plane",
            FogDensityKey, "Arbor Fog Height Falloff", "Arbor Ambient", "Arbor Ambient Color", "Arbor Key Light",
            "Arbor Light Pitch", "Arbor Light Yaw", "Arbor Grade", "Arbor Dust", "Arbor Focus", "Arbor Rays",
            "Arbor Camera Loop Beats", "Arbor Camera Orbit Distance", "Arbor Camera Orbit Elevation"
        };

        [SerializeField] private ArborCameraRig _rig;
        [Tooltip("The point the orbit shot circles; moved to each world's focus.")]
        [SerializeField] private Transform _focus;
        [SerializeField] private Light _light;
        [SerializeField] private ArborPrefsScope _scope;
        [SerializeField] private WorldZone[] _zones = Array.Empty<WorldZone>();

        private readonly PrefsInt _zone = new("World Zone", 0);
        private readonly PrefsFloat _fadeBeats = new("World Zone Fade Beats", 8f);
        private readonly PrefsFloat _whiteout = new("World Zone Whiteout", 30f);

        // One stored look per world ("key=value" lines); empty until the world is first left.
        private readonly PrefsString[] _stored = Enumerable.Range(0, MaxZones)
            .Select(i => new PrefsString($"World Zone {i} Look", "")).ToArray();

        private readonly Dictionary<string, PrefsParam> _params = new();
        private readonly List<string> _midiActionIds = new();

        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;
        private Dictionary<string, string> _fromLook;
        private Dictionary<string, string> _toLook;
        private Color _fromLight;
        private int _target = -1;
        private double _fadeStartBeat;
        private float _fadeLength;
        private bool _swapped;
        private float _nextStoreTime;

        private void Start()
        {
            if (!_rig || _zones.Length == 0 || _zones.Length > MaxZones)
            {
                Debug.LogError($"{nameof(WorldZones)} requires a camera rig and 1 to {MaxZones} zones.", this);
                enabled = false;
                return;
            }

            FindParams();
            var current = Current;
            if (string.IsNullOrEmpty(_stored[current].Get())) ApplyLook(StartingLook(current));

            ApplyCamera(current);
            if (_light) _light.color = _zones[current].LightColor;
            RegisterMidi();
        }

        private void Update()
        {
            if (_target >= 0)
            {
                UpdateFade();
                return;
            }

            if (Time.unscaledTime < _nextStoreTime) return;

            _nextStoreTime = Time.unscaledTime + StoreIntervalSeconds;
            StoreLook(Current);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
        }

        public ArborCameraRig Rig
        {
            get => _rig;
            set => _rig = value;
        }

        public Transform Focus
        {
            get => _focus;
            set => _focus = value;
        }

        public Light Light
        {
            get => _light;
            set => _light = value;
        }

        public ArborPrefsScope Scope
        {
            get => _scope;
            set => _scope = value;
        }

        public WorldZone[] Zones
        {
            get => _zones;
            set => _zones = value;
        }

        /// <summary>The world in view (the one being left until the middle of a fade).</summary>
        public int Current => Mathf.Clamp(_zone.Get(), 0, Mathf.Max(0, _zones.Length - 1));

        /// <summary>Fades to a world; during a fade, finishes the running one first.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= _zones.Length) return;

            if (_target >= 0) FinishFade();
            if (index == Current) return;

            StoreLook(Current);
            _fromLook = ReadLook();
            _toLook = StoredLook(index);
            _fromLight = _light ? _light.color : Color.white;
            _target = index;
            _swapped = false;
            _fadeStartBeat = CurrentBeat();
            _fadeLength = Mathf.Max(0f, _fadeBeats.Get());
            if (_fadeLength <= 0f) FinishFade();
        }

        public void Next() => Select(((_target >= 0 ? _target : Current) + 1) % _zones.Length);

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(StatusText),
                UI.Row(Enumerable.Range(0, _zones.Length).Select(ZoneButton).ToArray()),
                UI.Row(UI.Button("Next World", Next), MidiButton("Next", "Next World")),
                _fadeBeats.CreateSlider("Fade Beats (0: cut)", 0f, 32f),
                _whiteout.CreateSlider("Whiteout (fog x at the middle of a fade)", 1f, 100f),
                UI.Button("Reset This World's Look", ResetLook));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] IMidiBindingUi midiUi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        private void UpdateFade()
        {
            var progress = _fadeLength <= 0f ? 1f : (float)((CurrentBeat() - _fadeStartBeat) / _fadeLength);
            if (progress >= 1f)
            {
                FinishFade();
                return;
            }

            if (progress >= 0.5f && !_swapped)
            {
                _swapped = true;
                _zone.Set(_target);
                ApplyCamera(_target);
            }

            var eased = Mathf.SmoothStep(0f, 1f, progress);
            BlendLook(_fromLook, _toLook, eased, progress >= 0.5f);
            if (_light) _light.color = Color.Lerp(_fromLight, _zones[_target].LightColor, eased);

            // Thickest at the middle, where the camera jumps.
            if (_params.TryGetValue(FogDensityKey, out var fog) && fog is PrefsFloat density)
            {
                var settled = density.Get();
                var peak = Mathf.Max(settled * Mathf.Max(1f, _whiteout.Get()), MinWhiteoutDensity);
                density.Set(Mathf.Lerp(settled, peak, Mathf.Sin(progress * Mathf.PI)));
            }
        }

        private void FinishFade()
        {
            var target = _target;
            _target = -1;
            if (target < 0) return;

            _zone.Set(target);
            ApplyCamera(target);
            ApplyLook(_toLook);
            if (_light) _light.color = _zones[target].LightColor;
            _nextStoreTime = Time.unscaledTime + StoreIntervalSeconds;
        }

        private void ApplyCamera(int index)
        {
            var zone = _zones[index];
            _rig.Stage = zone;
            _rig.HeightScale = zone.HeightScale;
            if (_focus) _focus.position = zone.Focus;

            foreach (var shot in _rig.Shots)
            {
                if (!shot) continue;

                if (shot.TryGetComponent<CinemachineSplineDolly>(out var dolly)) dolly.Spline = zone.Path;
                shot.PreviousStateIsValid = false;
            }
        }

        private void ResetLook()
        {
            var index = _target >= 0 ? _target : Current;
            _stored[index].Set("");
            if (_target < 0) ApplyLook(StartingLook(index));
        }

        // The keys after ArborPrefsScope put its prefix on them.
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

        private string StatusText()
        {
            var current = _zones.Length == 0 ? "-" : _zones[Current].DisplayName;
            return _target < 0 ? $"In: {current}" : $"In: {current} → {_zones[_target].DisplayName}";
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private Element ZoneButton(int index)
        {
            var name = _zones[index] ? _zones[index].DisplayName : $"Zone {index}";
            return UI.Column(
                UI.Button(name, () => Select(index)).SetWidth(90f),
                MidiButton($"Zone.{index}", $"World {name}"));
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            for (var i = 0; i < _zones.Length; i++)
            {
                var index = i;
                RegisterPress($"Zone.{index}", () => Select(index));
            }

            RegisterPress("Next", Next);
        }

        private void RegisterPress(string name, Action onPress)
        {
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) onPress();
            };
            _midiBindings.RegisterOneShot(MidiPrefix + name, pressed);
            _midiActionIds.Add(MidiPrefix + name);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }
    }
}
