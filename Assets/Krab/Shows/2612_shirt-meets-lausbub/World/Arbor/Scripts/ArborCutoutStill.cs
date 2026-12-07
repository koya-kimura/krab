using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;
using Random = UnityEngine.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// 静: holds the world still (<see cref="WorldClock"/>) and says how <see cref="ArborCutoutFill"/> shows it: a
    /// screen preset (whole, halves or quarters, each part as it is, with holes, or on the plain color) and how the
    /// subjects are shifted from where they were: all the same way sideways (揃える), or each its own way up, down,
    /// left or right (ばらばら). A pad toggles 静; Random 静 also stops the world now and then on a beat for a few
    /// beats.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArborCutoutStill : MonoBehaviour, IConsoleSettings
    {
        private const string MidiPrefix = "World.Arbor.";
        private const float FallbackBeatsPerSecond = 2f;

        // Region treatments: 0 the still world as it is, 1 holes in the color under the shifted subjects, 2 the shifted
        // subjects on the plain color. Layouts: 0 whole, 1 left | right, 2 top / bottom, 3 quarters (TL, TR, BL, BR).
        private static readonly (string Name, int Layout, Vector4 Regions)[] Screens =
        {
            ("全面・穴", 0, new Vector4(1f, 0f, 0f, 0f)),
            ("全面・単色", 0, new Vector4(2f, 0f, 0f, 0f)),
            ("左右：世界｜単色", 1, new Vector4(0f, 2f, 0f, 0f)),
            ("左右：穴｜単色", 1, new Vector4(1f, 2f, 0f, 0f)),
            ("上下：世界／穴", 2, new Vector4(0f, 1f, 0f, 0f)),
            ("4分割", 3, new Vector4(0f, 1f, 2f, 1f))
        };

        private static readonly string[] ScreenNames = System.Array.ConvertAll(Screens, screen => screen.Name);

        private readonly PrefsInt _screen = new("Arbor Still Screen", 0);
        private readonly PrefsFloat _shiftMin = new("Arbor Still Shift Min", 0.05f);
        private readonly PrefsFloat _shiftMax = new("Arbor Still Shift Max", 0.2f);
        private readonly PrefsBool _scatter = new("Arbor Still Scatter", true);
        private readonly PrefsBool _random = new("Arbor Still Random", false);
        private readonly PrefsFloat _randomChance = new("Arbor Still Random Chance", 0.15f);
        private readonly PrefsInt _randomBeats = new("Arbor Still Random Beats", 2);

        private readonly WorldMidiActions _midi = new();

        private IBPMManager _bpmManager;
        private long _lastBeat = long.MinValue;
        private double _randomUntil = double.NaN;
        private int _seed;
        private float _shift;

        private void Start()
        {
            RegisterMidi();
        }

        private void Update()
        {
            UpdateRandom();
            WorldClock.PublishToShaders();
        }

        private void OnDisable()
        {
            SetFrozen(false);
        }

        private void OnDestroy()
        {
            _midi.Clear();
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IBPMManager bpmManager)
        {
            _midi.Bind(midi);
            _bpmManager = bpmManager;
        }

        public bool Frozen => WorldClock.Frozen;

        /// <summary>
        /// How far all the subjects are shifted together (揃える), as a share of the screen width (negative: to the
        /// left). 0 while scattered.
        /// </summary>
        public float Shift => Shifted && !Scattered ? _shift : 0f;

        /// <summary>Whether ずらす moves each subject its own way (ばらばら).</summary>
        public bool Scattered => _scatter.Get();

        /// <summary>Whether the subjects are out of place (ずらす pressed since 静 or 戻す).</summary>
        public bool Shifted { get; private set; }

        /// <summary>Changes on every 静 and ずらす, so the subjects in the picture are looked for again.</summary>
        public int Version { get; private set; }

        public int Layout => Current.Layout;

        public Vector4 Regions => Current.Regions;

        /// <summary>静 in a few words, for the show console.</summary>
        public string Summary => Frozen
            ? $"静 ・ {Current.Name} ・ {(!Shifted ? "ずれなし" : Scattered ? "ばらばら" : $"ずれ {_shift * 100f:+0;-0}%")}"
            : _random.Get() ? "動（ランダム静）" : "動";

        public string SettingsTitle => "Arbor Cutout Still";

        private (string Name, int Layout, Vector4 Regions) Current =>
            Screens[Mathf.Clamp(_screen.Get(), 0, Screens.Length - 1)];

        private double RealBeat => _bpmManager?.Beat ?? Time.timeAsDouble * FallbackBeatsPerSecond;

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Toggle("静", () => Frozen, SetFrozenByHand, MidiPrefix + "Still", "Still On / Off"),
                ui.Choice(_screen, "画面", ScreenNames),
                ui.Button("次の画面", NextScreen, MidiPrefix + "Still Screen", "Still Next Screen"),
                ui.Button("ずらす", ShiftAgain, MidiPrefix + "Still Shift", "Still Shift"),
                ui.Button("戻す", ResetShift, MidiPrefix + "Still Unshift", "Still Unshift"),
                ui.Toggle(_scatter, "ばらばら", MidiPrefix + "Still Scatter", "Still Scatter On / Off"),
                ui.Slider(_shiftMin, "ずれ 最小（画面の幅・高さ）", 0f, 0.5f),
                ui.Slider(_shiftMax, "ずれ 最大（画面の幅・高さ）", 0f, 0.5f),
                ui.Toggle(_random, "ランダム静", MidiPrefix + "Still Random", "Random Still On / Off"),
                ui.Slider(_randomChance, "ランダム静 確率（拍ごと）", 0f, 1f),
                ui.Slider(_randomBeats, "ランダム静 長さ（拍）", 1, 8));
        }

        // By hand, 静 also ends a random one (and starting one by hand is not ended by the random timer).
        private void SetFrozenByHand(bool frozen)
        {
            _randomUntil = double.NaN;
            SetFrozen(frozen);
        }

        private void SetFrozen(bool frozen)
        {
            if (frozen == WorldClock.Frozen) return;

            WorldClock.SetFrozen(frozen, RealBeat);
            Shifted = false;
            Version++;
        }

        /// <summary>
        /// Where a subject is moved to while scattered, from where it was, as shares of the screen width (x) and
        /// height (y): one of up, down, left and right, each subject its own way and distance, new on each press.
        /// </summary>
        public Vector2 OffsetOf(int id)
        {
            if (!Shifted || !Scattered) return Vector2.zero;

            var hash = Hash((uint)id * 9781u + (uint)_seed * 6271u);
            var amount = Mathf.Lerp(Low, High, (hash >> 8 & 0xFFFF) / 65535f);
            return (hash & 3) switch
            {
                0 => new Vector2(amount, 0f),
                1 => new Vector2(-amount, 0f),
                2 => new Vector2(0f, amount),
                _ => new Vector2(0f, -amount)
            };
        }

        private float Low => Mathf.Min(_shiftMin.Get(), _shiftMax.Get());

        private float High => Mathf.Max(_shiftMin.Get(), _shiftMax.Get());

        // A new random distance and side (each subject's own when scattered) each press; in 静 only.
        private void ShiftAgain()
        {
            if (!Frozen) return;

            _shift = Random.Range(Low, High) * (Random.value < 0.5f ? -1f : 1f);
            _seed = Random.Range(0, int.MaxValue);
            Shifted = true;
            Version++;
        }

        private void ResetShift() => Shifted = false;

        private static uint Hash(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return x;
            }
        }

        private void NextScreen() => _screen.Set((Mathf.Max(0, _screen.Get()) + 1) % Screens.Length);

        // On each beat while moving, a chance of 静 for a few beats.
        private void UpdateRandom()
        {
            var realBeat = RealBeat;
            var beat = (long)System.Math.Floor(realBeat);
            var newBeat = beat != _lastBeat;
            _lastBeat = beat;

            if (!double.IsNaN(_randomUntil) && (realBeat >= _randomUntil || !_random.Get()))
            {
                _randomUntil = double.NaN;
                SetFrozen(false);
            }

            if (!newBeat || !_random.Get() || Frozen || Random.value >= _randomChance.Get()) return;

            _randomUntil = beat + Mathf.Max(1, _randomBeats.Get());
            SetFrozen(true);
            ShiftAgain();
        }

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "Still", () => Frozen, SetFrozenByHand);
            _midi.Add(MidiPrefix + "Still Screen", NextScreen);
            _midi.Add(MidiPrefix + "Still Shift", ShiftAgain);
            _midi.Add(MidiPrefix + "Still Unshift", ResetShift);
            _midi.AddToggle(MidiPrefix + "Still Scatter", () => _scatter.Get(), value => _scatter.Set(value));
            _midi.AddToggle(MidiPrefix + "Still Random", () => _random.Get(), value => _random.Set(value));
        }
    }
}
