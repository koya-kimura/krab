using Krab.Common.Views;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    /// <summary>
    /// One moving attribute of the lights, as a lighting desk's effect: a wave (its form and how many beats a round
    /// takes) of a size around a base, each light later in the wave by its place in an order across the bar (the
    /// phase spread over them), the two halves mirrored if wings is on.
    /// </summary>
    internal sealed class WorldLightEffect
    {
        // ランダム: a new height every period; 点滅: on or off (top or bottom) every period, by chance, each light its own;
        // 順番: one light (or a mirrored pair) on at a time, moving on every period in the order set.
        public static readonly string[] FormNames =
            { "なし", "サイン", "矩形", "ノコギリ", "往復", "ランダム", "点滅", "順番" };
        public static readonly string[] PeriodNames = { "1/4拍", "1/2拍", "1拍", "2拍", "4拍", "8拍" };
        public static readonly string[] OrderNames = { "左→右", "右→左", "中央→外", "外→中央", "ランダム" };
        // How the lights take the paint's palette: in turn, or moved on by the beat.
        // 白: every light white. 単色: every light one of the palette's colors, the one the color seed deals first.
        public static readonly string[] ColorOrderNames = { "順に", "拍で回す", "白", "単色" };

        private const int WhiteOrder = 2;
        private const int OneColorOrder = 3;

        private static readonly double[] Periods = { 0.25, 0.5, 1, 2, 4, 8 };

        private readonly string _label;
        private readonly float _maxSize;

        public WorldLightEffect(string key, string label, int form, int period, float size, float maxSize,
            float phase, int order = 0, bool wings = false)
        {
            _label = label;
            _maxSize = maxSize;
            Form = new PrefsInt(key + "Form", form);
            Period = new PrefsInt(key + "Period", period);
            Size = new PrefsFloat(key + "Size", size);
            Phase = new PrefsFloat(key + "Phase", phase);
            Order = new PrefsInt(key + "Order", order);
            Wings = new PrefsBool(key + "Wings", wings);
        }

        /// <summary>The keys of an effect's settings made under key.</summary>
        public static string[] Keys(string key) => new[]
            { key + "Form", key + "Period", key + "Size", key + "Phase", key + "Order", key + "Wings" };

        /// <summary>The effect's keys with their names, as the show console's panels take them.</summary>
        public static string[] LiveKeys(string key) => new[]
        {
            key + "Form|波形", key + "Period|1周", key + "Size|振れ幅", key + "Phase|ずらし", key + "Order|順番",
            key + "Wings|ウィング"
        };

        /// <summary>
        /// The paint's palette in use, a color for each light in turn from first (moved on by the beat if
        /// colorOrder is 1); all white (2), or all one palette color as the color seed picks it (3); white without it.
        /// </summary>
        public static Color PaletteColor(WorldLayerEffects effects, int colorOrder, int i, long beatStep)
        {
            if (colorOrder == WhiteOrder || !effects) return Color.white;
            if (colorOrder == OneColorOrder) return effects.SeededPaletteColor(0);

            var colors = effects.PaletteColors(effects.SelectedPalette);
            if (colors.Length == 0) return Color.white;

            var shift = colorOrder == 1 ? (int)(beatStep % colors.Length) : 0;
            return colors[(i + shift) % colors.Length];
        }

        public PrefsInt Form { get; }

        public PrefsInt Period { get; }

        public PrefsFloat Size { get; }

        /// <summary>Degrees of the wave spread from the first light in the order to the last (360 a whole round).</summary>
        public PrefsFloat Phase { get; }

        public PrefsInt Order { get; }

        public PrefsBool Wings { get; }

        public string FormName => FormNames[Mathf.Clamp(Form.Get(), 0, FormNames.Length - 1)];

        public void NextForm() => Form.Set((Form.Get() + 1) % FormNames.Length);

        public bool IsOn => Form.Get() > 0;

        /// <summary>The wave for light i of count at beat, -1 to 1 (0 with no form), times the size.</summary>
        public float Value(double beat, int i, int count, int seed) => Wave(beat, i, count, seed) * Size.Get();

        /// <summary>
        /// A level from the wave, 1 with no form: down from 1 by the size (0 to 1) at the wave's bottom.
        /// </summary>
        public float Level(double beat, int i, int count, int seed) =>
            IsOn ? 1f - Mathf.Clamp01(Size.Get()) * (1f - Wave(beat, i, count, seed)) * 0.5f : 1f;

        /// <summary>The wave alone for light i of count at beat, -1 to 1; 0 with no form.</summary>
        public float Wave(double beat, int i, int count, int seed)
        {
            var form = Mathf.Clamp(Form.Get(), 0, FormNames.Length - 1);
            if (form == 0) return 0f;

            var period = Periods[Mathf.Clamp(Period.Get(), 0, Periods.Length - 1)];
            if (form == 7) return Turn(beat / period, i, count, seed);

            var place = Place(i, count, seed);
            var position = beat / period - place * Phase.Get() / 360.0;
            var round = System.Math.Floor(position);
            var into = (float)(position - round);
            float wave;
            switch (form)
            {
                case 1:
                    wave = Mathf.Sin(into * Mathf.PI * 2f);
                    break;
                case 2:
                    wave = into < 0.5f ? 1f : -1f;
                    break;
                case 3:
                    wave = into * 2f - 1f;
                    break;
                case 4:
                    wave = 1f - Mathf.Abs(into * 4f - 2f);
                    break;
                case 6:
                    wave = Hash((long)round * 31 + i * 7 + seed) < 0.5f ? -1f : 1f;
                    break;
                default:
                    wave = Hash((long)round * 31 + i * 7 + seed) * 2f - 1f;
                    break;
            }

            return wave;
        }

        // On (1) when it is light i's turn at this many periods in, else off (-1): the lights take turns in the
        // order's places, those in the same place (both wings, the two halves from the middle) together.
        private float Turn(double periods, int i, int count, int seed)
        {
            if (count <= 1) return 1f;

            var place = Place(i, count, seed);
            var rank = 0;
            var turns = 0;
            System.Span<float> seen = stackalloc float[count];
            for (var j = 0; j < count; j++)
            {
                var other = Place(j, count, seed);
                var shared = false;
                for (var k = 0; k < turns; k++)
                {
                    if (Mathf.Abs(seen[k] - other) >= 1e-4f) continue;

                    shared = true;
                    break;
                }

                if (shared) continue;

                seen[turns++] = other;
                if (other < place - 1e-4f) rank++;
            }

            var step = (long)System.Math.Floor(periods - Phase.Get() / 360.0);
            return ((step % turns) + turns) % turns == rank ? 1f : -1f;
        }

        /// <summary>Where light i of count stands in the order, 0 (first) to 1 (last).</summary>
        public float Place(int i, int count, int seed)
        {
            if (count <= 1) return 0f;

            var across = i / (count - 1f);
            // Wings: the right half mirrors the left, the order running in from both ends at once.
            if (Wings.Get()) across = 1f - Mathf.Abs(across * 2f - 1f);
            var outward = Mathf.Abs(across * 2f - 1f);
            switch (Mathf.Clamp(Order.Get(), 0, OrderNames.Length - 1))
            {
                case 1:
                    return 1f - across;
                case 2:
                    return outward;
                case 3:
                    return 1f - outward;
                case 4:
                    return Hash(i * 13 + seed * 5 + 3);
                default:
                    return across;
            }
        }

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(_label),
                ui.Choice(Form, "波形", FormNames),
                ui.Choice(Period, "1周", PeriodNames),
                ui.Slider(Size, "振れ幅", 0f, _maxSize),
                ui.Slider(Phase, "ずらし（度）", 0f, 720f),
                ui.Choice(Order, "順番", OrderNames),
                ui.Toggle(Wings, "ウィング（左右対称）"));
        }

        // A steady pseudo-random 0..1 for a whole number.
        private static float Hash(long n)
        {
            unchecked
            {
                var x = (ulong)n * 0x9E3779B97F4A7C15UL;
                x ^= x >> 31;
                x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 29;
                return (x >> 40) / (float)(1UL << 24);
            }
        }
    }
}
