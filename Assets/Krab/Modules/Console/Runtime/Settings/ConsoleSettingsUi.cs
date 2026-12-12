using System;
using System.Collections.Generic;
using System.Globalization;
using Krab.Common.Views;
using Krab.Console.Core.Parameters;
using Krab.Console.Midi;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Settings
{
    /// <summary>
    /// Builds console controls for PrefsGUI settings, through Common's ISettingsUi (Column, Row, Fold,
    /// Slider…). Each control follows its setting while shown, so changes from MIDI, world fades or code appear.
    /// Faders can be learned onto MPD218 knobs; buttons and toggles given a MIDI id (the OneShot the component
    /// registered itself) can be learned onto pads. Every slider, toggle and MIDI button can be shown again elsewhere
    /// (the Live panel) with <see cref="TryCreateLive"/>; both views share one parameter and move together.
    /// </summary>
    public sealed partial class ConsoleSettingsUi : ISettingsUi
    {
        /// <summary>Each setting row; its userData is the lower-case text that search matches.</summary>
        public const string RowClass = "show-setting";

        /// <summary>The body of a Fold; its userData is the header button.</summary>
        public const string FoldBodyClass = "show-setting-fold";

        private const long RefreshMilliseconds = 100;
        private const float SwatchSize = 18f;
        private const string WideFieldClass = "kc-field--wide";

        private readonly ConsoleMidi _midi;
        private readonly HashSet<string> _knobIds = new();
        // Triggers made for controls without a MIDI id of their own.
        private readonly HashSet<string> _ownTriggers = new();
        private readonly Dictionary<string, Func<VisualElement>> _views = new();
        private readonly HashSet<string> _claimed = new();
        private string _owner = string.Empty;

        public ConsoleSettingsUi(ConsoleMidi midi)
        {
            _midi = midi;
        }

        /// <summary>The component whose settings are built next; searched together with each row's name.</summary>
        public void BeginOwner(string owner) => _owner = owner ?? string.Empty;

        /// <summary>
        /// Another view of a setting already built: by its PrefsGUI key, with or without the scene prefix
        /// ("Arbor Fog Density"), or by a button's MIDI id.
        /// </summary>
        public bool TryCreateLive(string key, out VisualElement element)
        {
            foreach (var (id, create) in _views)
            {
                if (id != key && !id.EndsWith("." + key, StringComparison.Ordinal)) continue;

                element = create();
                return true;
            }

            element = null;
            return false;
        }

        public static void SetFoldOpen(VisualElement body, bool open)
        {
            body.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (body.userData is Button header) header.text = $"{(open ? "▾" : "▸")} {header.name}";
        }

        // Columns, rows and folds can be put in another order by dragging, while 並べ替え is on (ConsoleReorder).
        public VisualElement Column(params VisualElement[] children) => ConsoleReorder.Enable(ConsoleUi.Stack(children));

        public VisualElement Row(params VisualElement[] children) => ConsoleReorder.Enable(ConsoleUi.Wrap(children));

        public VisualElement Space() => new();

        /// <summary>A closed section that opens from its header.</summary>
        public VisualElement Fold(string title, params VisualElement[] children) => Fold(() => title, false, children);

        public VisualElement Fold(Func<string> title, bool open, params VisualElement[] children)
        {
            var body = ConsoleReorder.Enable(ConsoleUi.Stack(children));
            body.AddToClassList(FoldBodyClass);
            var header = ConsoleUi.Button(string.Empty, null, "kc-button--small");
            header.name = title();
            body.userData = header;
            header.clicked += () => SetFoldOpen(body, body.style.display == DisplayStyle.None);
            SetFoldOpen(body, open);
            Every(header, () =>
            {
                var current = title();
                if (header.name == current) return;

                header.name = current;
                SetFoldOpen(body, body.style.display != DisplayStyle.None);
            });
            return ConsoleUi.Stack(header, body);
        }

        public Label Label(string text) => ConsoleUi.Label(text, "kc-dim");

        public Label Label(Func<string> text)
        {
            var label = ConsoleUi.Label(text(), "kc-dim");
            Every(label, () => label.text = text());
            return label;
        }

        /// <summary>midiLabel names the pad (defaults to text).</summary>
        public Button Button(string text, Action onClick, string midiId = null, string midiLabel = null)
        {
            Button Create()
            {
                var button = ConsoleUi.Button(text, onClick);
                if (string.IsNullOrEmpty(midiId)) MarkOwnTrigger(button, $"{_owner}.{text}", text, onClick);
                else MarkTrigger(button, midiId, midiLabel ?? text);
                return button;
            }

            if (!string.IsNullOrEmpty(midiId)) _views[midiId] = Create;
            return Mark(Create(), text);
        }

        /// <summary>midiId is the OneShot that flips the setting, if the component registered one.</summary>
        public VisualElement Toggle(PrefsBool prefs, string label, string midiId = null, string midiLabel = null)
        {
            var (name, _) = Split(label);

            VisualElement Create()
            {
                var chip = Chip(name, prefs.Get());
                chip.ValueChanged += (_, value) => prefs.Set(value);
                Every(chip, () =>
                {
                    if (chip.Value != prefs.Get()) chip.SetValueWithoutNotify(prefs.Get());
                });
                if (string.IsNullOrEmpty(midiId))
                    MarkOwnTrigger(chip, prefs.key, name, () => prefs.Set(!prefs.Get()), prefs.Get);
                else MarkTrigger(chip, midiId, midiLabel ?? name, prefs.Get, ConsolePalette.Accent);
                return chip;
            }

            _views[prefs.key] = Create;
            _claimed.Add(prefs.key);
            return Mark(Create(), label);
        }

        // As wide as its name, so a row of them wraps instead of cutting the names.
        private static ToggleChip Chip(string name, bool value)
        {
            var chip = new ToggleChip(name, ConsolePalette.Accent, value: value);
            chip.style.flexGrow = 0f;
            chip.style.flexBasis = StyleKeyword.Auto;
            chip.style.alignSelf = Align.FlexStart;
            return chip;
        }

        public VisualElement Slider(PrefsFloat prefs, string label, float min, float max) =>
            Slider(Claim(prefs), label, min, max, false, () => prefs.Get(), value => prefs.Set((float)value));

        public VisualElement Slider(PrefsInt prefs, string label, int min, int max) =>
            Slider(Claim(prefs), label, min, max, true, () => prefs.Get(), value => prefs.Set((int)Math.Round(value)));

        /// <summary>A swatch with hue, saturation and value faders; alpha is kept.</summary>
        public VisualElement Color(PrefsColor prefs, string label)
        {
            _claimed.Add(prefs.key);
            return Color(label, () => prefs.Get(), prefs.key, value => prefs.Set(value));
        }

        public VisualElement Color(string label, Func<UnityEngine.Color> get, Action<UnityEngine.Color> set) =>
            Color(label, get, $"{_owner}.{label}", set);

        private VisualElement Color(string label, Func<UnityEngine.Color> get, string key,
            Action<UnityEngine.Color> set)
        {
            // Each view has its own H / S / V faders, all following the setting.
            VisualElement Create()
            {
                var swatch = new VisualElement();
                swatch.style.width = SwatchSize;
                swatch.style.height = SwatchSize;
                UnityEngine.Color.RGBToHSV(get(), out var h, out var s, out var v);
                var hue = new ConsoleParameter(key + " Hue", "H", 0, 1, h);
                var saturation = new ConsoleParameter(key + " Saturation", "S", 0, 1, s);
                var value = new ConsoleParameter(key + " Value", "V", 0, 1, v);

                UnityEngine.Color Current() =>
                    UnityEngine.Color.HSVToRGB((float)hue.Value, (float)saturation.Value, (float)value.Value);

                void OnChanged(ConsoleParameter _, ParameterSource source)
                {
                    if (source == ParameterSource.Code) return;

                    var color = Current();
                    color.a = get().a;
                    set(color);
                }

                hue.Changed += OnChanged;
                saturation.Changed += OnChanged;
                value.Changed += OnChanged;
                Every(swatch, () =>
                {
                    var color = get();
                    swatch.style.backgroundColor = color;
                    var shown = Current();
                    if (Mathf.Abs(color.r - shown.r) + Mathf.Abs(color.g - shown.g) + Mathf.Abs(color.b - shown.b) < 0.01f)
                        return;

                    UnityEngine.Color.RGBToHSV(color, out var nextH, out var nextS, out var nextV);
                    if (nextS > 0f && nextV > 0f) hue.SetValue(nextH, ParameterSource.Code);
                    if (nextV > 0f) saturation.SetValue(nextS, ParameterSource.Code);
                    value.SetValue(nextV, ParameterSource.Code);
                });
                swatch.style.backgroundColor = get();
                var (name, _) = Split(label);
                return ConsoleUi.Stack(Wide(ConsoleUi.Field(name, swatch)), Wide(ConsoleUi.Field("    H", new Fader(hue))),
                    Wide(ConsoleUi.Field("    S", new Fader(saturation))), Wide(ConsoleUi.Field("    V", new Fader(value))));
            }

            _views[key] = Create;
            return Mark(Create(), label);
        }

        private VisualElement Slider(string key, string label, double min, double max, bool whole, Func<double> get,
            Action<double> set)
        {
            if (!(max > min)) max = min + 1;
            var (name, _) = Split(label);
            var parameter = new ConsoleParameter(key, name, min, max, Math.Clamp(get(), min, max),
                format: whole ? FormatWhole : FormatFloat);
            parameter.Changed += (_, source) =>
            {
                if (source != ParameterSource.Code) set(parameter.Value);
            };

            var tolerance = (max - min) * 1e-4;

            void Sync()
            {
                var shown = whole ? Math.Round(parameter.Value) : parameter.Value;
                var current = get();
                if (Math.Abs(current - shown) > tolerance) parameter.SetValue(current, ParameterSource.Code);
            }

            VisualElement Create()
            {
                var readout = ConsoleUi.Label(parameter.FormattedValue, "kc-value");
                var fader = new Fader(parameter);
                void Refresh(ConsoleParameter _, ParameterSource __) => readout.text = parameter.FormattedValue;
                readout.RegisterCallback<AttachToPanelEvent>(_ =>
                {
                    parameter.Changed += Refresh;
                    Refresh(parameter, ParameterSource.Code);
                });
                readout.RegisterCallback<DetachFromPanelEvent>(_ => parameter.Changed -= Refresh);
                // A double click on the number types a value in (clamped to the fader's range; Esc gives up).
                readout.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (evt.clickCount != 2) return;

                    evt.StopPropagation();
                    InlineEdit.Begin(readout, parameter.FormattedValue, text => TypeValue(parameter, whole, text));
                });
                Every(fader, Sync);
                return Wide(ConsoleUi.Field(name, fader, readout));
            }

            // Registered up front so a knob learned onto it is restored on the next run.
            if (_midi && _knobIds.Add(key)) _midi.RegisterParameter(parameter);
            _views[key] = Create;
            return Mark(Create(), label);
        }

        /// <summary>True when a control of this ui shows the setting (by its full key).</summary>
        public bool IsClaimed(string key) => _claimed.Contains(key);

        private string Claim(PrefsParam prefs)
        {
            _claimed.Add(prefs.key);
            return prefs.key;
        }

        private T Mark<T>(T element, string label) where T : VisualElement
        {
            element.AddToClassList(RowClass);
            element.userData = $"{_owner} {label}".ToLowerInvariant();
            return element;
        }

        // isOn lights the pad while the setting is on (a toggle); without it the pad lights only while held.
        private void MarkTrigger(VisualElement element, string midiId, string label, Func<bool> isOn = null,
            Color? color = null)
        {
            if (string.IsNullOrEmpty(midiId)) return;

            ConsoleBind.Trigger(element, midiId);
            if (_midi) _midi.RegisterExternalTrigger(midiId, label, color, isOn);
        }

        // Lets Learn bind a control that has no MIDI id of its own: a pad trigger under the key, made the first time
        // (so what was learned onto it comes back next run), pressing it as a click would.
        private void MarkOwnTrigger(VisualElement element, string key, string label, Action press,
            Func<bool> isOn = null)
        {
            if (!_midi) return;

            if (_ownTriggers.Add(key)) _midi.RegisterTrigger(key, label, ConsolePalette.Accent, press, null, isOn);
            // Marked with the id as registered: the console's own prefix is added when Learn looks it up.
            ConsoleBind.Trigger(element, key);
        }

        private static VisualElement Wide(VisualElement field)
        {
            field.AddToClassList(WideFieldClass);
            return field;
        }

        // "Spread (x turn / pitch)" shows as "Spread"; the note stays searchable.
        private static (string Name, string Note) Split(string label)
        {
            var open = label.IndexOf(" (", StringComparison.Ordinal);
            return open > 0 && label.EndsWith(")", StringComparison.Ordinal)
                ? (label[..open], label[(open + 2)..^1])
                : (label, null);
        }

        public T Every<T>(T element, Action update) where T : VisualElement
        {
            element.schedule.Execute(update).Every(RefreshMilliseconds);
            return element;
        }

        // A typed value, as the fader's own move; text that is not a number leaves it as it was.
        private static void TypeValue(ConsoleParameter parameter, bool whole, string text)
        {
            if (!double.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out var value) || double.IsNaN(value) || double.IsInfinity(value)) return;

            parameter.SetValue(whole ? Math.Round(value) : value, ParameterSource.Ui);
        }

        private static string FormatWhole(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);

        private static string FormatFloat(double value)
        {
            var magnitude = Math.Abs(value);
            var format = magnitude >= 100 ? "0" : magnitude >= 10 ? "0.0" : magnitude >= 1 ? "0.00" : "0.000";
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
