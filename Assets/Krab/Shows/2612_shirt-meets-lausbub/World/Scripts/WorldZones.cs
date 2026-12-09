using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Forest;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Krab.Shows.ShirtMeetsLausbub.World.Lake;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using PrefsGUI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// Moves the show between its worlds, which all stand in one place (the lake in the middle of the city, the water
    /// under its surface, the forest in a ring around the city). A move fades the look (sky, fog, light) over a few
    /// beats and swaps the camera's loop at the middle, under a whiteout of fog. Each world keeps its own look: what
    /// was set while in a world is stored for it when leaving (and every second).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class WorldZones : MonoBehaviour, ISettingsTarget
    {
        private const string MidiPrefix = "World.Zones.";
        private const int MaxZones = 8;
        private const float FallbackBeatsPerSecond = 2f;
        private const float StoreIntervalSeconds = 1f;
        private const float MinWhiteoutDensity = 0.08f;
        private const string FogDensityKey = "Arbor Fog Density";

        // The look a world keeps: settings of WorldAtmosphere, the post effects and the camera.
        private static readonly string[] LookKeys =
        {
            "Arbor Sky Zenith", "Arbor Sky Horizon", "Arbor Sky Ground", "Arbor Sky Mottling", "Arbor Ground Plane",
            FogDensityKey, "Arbor Fog Height Falloff", "Arbor Ambient", "Arbor Ambient Color", "Arbor Key Light",
            "Arbor Light Pitch", "Arbor Light Yaw", "Arbor Grade", "Arbor Dust", "Arbor Focus", "Arbor Rays",
            "Arbor Camera Loop Beats", "Arbor Camera Orbit Distance", "Arbor Camera Orbit Elevation"
        };

        private WorldCameraRig _rig;
        [Tooltip("The point the orbit shot circles; moved to each world's focus.")]
        [SerializeField] private Transform _focus;
        [SerializeField] private Light _light;
        private WorldPrefsScope _scope;
        private ArborForest _forest;
        private ArborGrass _grass;
        private ArborFauna _fauna;
        private SkylineCity _city;
        private LakeWater _lake;
        [SerializeField] private WorldZone[] _zones = Array.Empty<WorldZone>();

        private readonly PrefsInt _zone = new("World Zone", 0);
        private readonly PrefsFloat _fadeBeats = new("World Zone Fade Beats", 8f);
        private readonly PrefsFloat _whiteout = new("World Zone Whiteout", 30f);

        // One stored look per world ("key=value" lines); empty until the world is first left.
        private readonly PrefsString[] _stored = Enumerable.Range(0, MaxZones)
            .Select(i => new PrefsString($"World Zone {i} Look", "")).ToArray();

        private readonly Dictionary<string, PrefsParam> _params = new();
        private readonly WorldMidiActions _midi = new();

        private IBPMManager _bpmManager;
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

        public WorldCameraRig Rig => _rig;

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

        public WorldPrefsScope Scope => _scope;

        public WorldZone[] Zones
        {
            get => _zones;
            set => _zones = value;
        }

        /// <summary>The world in view (the one being left until the middle of a fade).</summary>
        public int Current => Mathf.Clamp(_zone.Get(), 0, Mathf.Max(0, _zones.Length - 1));

        /// <summary>Fades to a world; during a fade, finishes the running one first.</summary>
        public void Select(int index) => Select(index, false);

        /// <summary>
        /// To a world at once (in one frame), whatever Fade Beats says: the camera jumps to the same point of the new
        /// world's loop, so what is held in front of it (the arrangement) stays and only the world behind changes.
        /// </summary>
        public void Cut(int index) => Select(index, true);

        /// <summary>To the next world at once.</summary>
        public void CutNext() => Cut(((_target >= 0 ? _target : Current) + 1) % _zones.Length);

        private void Select(int index, bool cut)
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
            _fadeLength = cut ? 0f : Mathf.Max(0f, _fadeBeats.Get());
            if (_fadeLength <= 0f) FinishFade();
        }

        public void Next() => Select(((_target >= 0 ? _target : Current) + 1) % _zones.Length);

        public string SettingsTitle => "World Zones";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(StatusText),
                ui.Row(Enumerable.Range(0, _zones.Length).Select(index => ZoneButton(ui, index)).ToArray()),
                ui.Button("Next World", Next, MidiPrefix + "Next", "Next World"),
                ui.Button("Cut to Next World", CutNext, MidiPrefix + "Cut Next", "Cut to Next World"),
                ui.Slider(_fadeBeats, "Fade Beats (0: cut)", 0f, 32f),
                ui.Slider(_whiteout, "Whiteout (fog x at the middle of a fade)", 1f, 100f),
                ui.Button("Reset This World's Look", ResetLook));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi, [Nullable] WorldCameraRig rig, [Nullable] WorldPrefsScope scope)
        {
            _rig = rig;
            _scope = scope;
            _bpmManager = bpmManager;
            _midi.Bind(midi);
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
            // Each world only its own: no city at the back of the forest, no forest beyond the lake.
            _forest ??= FindFirstObjectByType<ArborForest>();
            _grass ??= FindFirstObjectByType<ArborGrass>();
            _fauna ??= FindFirstObjectByType<ArborFauna>();
            _city ??= FindFirstObjectByType<SkylineCity>();
            _lake ??= FindFirstObjectByType<LakeWater>();
            if (_forest) _forest.Hidden = !zone.ShowsForest;
            if (_grass) _grass.Hidden = !zone.ShowsForest;
            if (_fauna) _fauna.Hidden = !zone.ShowsForest;
            if (_city) _city.Hidden = !zone.ShowsCity;
            if (_lake) _lake.Hidden = !zone.ShowsLake;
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

        private string StatusText()
        {
            var current = _zones.Length == 0 ? "-" : _zones[Current].DisplayName;
            return _target < 0 ? $"In: {current}" : $"In: {current} → {_zones[_target].DisplayName}";
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private VisualElement ZoneButton(ISettingsUi ui, int index)
        {
            var name = _zones[index] ? _zones[index].DisplayName : $"Zone {index}";
            return ui.Button(name, () => Select(index), MidiPrefix + $"Zone.{index}", $"World {name}");
        }

        private void RegisterMidi()
        {
            for (var i = 0; i < _zones.Length; i++)
            {
                var index = i;
                _midi.Add(MidiPrefix + $"Zone.{index}", () => Select(index));
            }

            _midi.Add(MidiPrefix + "Next", Next);
            _midi.Add(MidiPrefix + "Cut Next", CutNext);
        }

        private void UnregisterMidi()
        {
            _midi.Clear();
        }
    }
}
