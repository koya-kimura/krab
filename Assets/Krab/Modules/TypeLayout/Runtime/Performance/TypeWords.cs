using System;
using System.Collections.Generic;
using System.Globalization;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Text;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.TypeLayout.Performance
{
    /// <summary>
    /// The strings every pattern shows, edited in one place. Patterns hold templates such as "{main}" or
    /// "{time}" and resolve them here once per frame; results are cached until a value changes, so unchanged
    /// text keeps the same string instance (and the drawer's measurement cache).
    /// </summary>
    public sealed class TypeWords
    {
        public const string DefaultTimeFormat = "HH:mm:ss";
        public const string DefaultDateFormat = "yyyy.MM.dd";

        /// <summary>How {main} and {sub} are chosen: the chosen ones, the list in turn, or at random from the list.</summary>
        public static readonly string[] ModeNames = { "メインだけ", "順番に", "ランダム" };

        /// <summary>How often the words change in turn or at random (beats).</summary>
        public static readonly string[] ModeBeatNames = { "1拍", "2拍", "4拍", "8拍", "16拍" };

        private static readonly int[] ModeBeats = { 1, 2, 4, 8, 16 };

        private const string TokenHelp =
            "{main} {sub}  chosen words\n" +
            "{word1} {word2} ...  words by number\n" +
            "{words}  all words separated by spaces\n" +
            "{list}  all words separated by | (Scatter)\n" +
            "{event}  event name\n" +
            "{time} {date}  now, in the formats above\n" +
            "{bpm}  tempo, {bar} {beat}  position (4/4), {position}  bar.beat\n" +
            "Add :upper or :lower to change case, e.g. {main:upper}.";

        private readonly PrefsList<string> _words = new("TypeLayout Words",
            new List<string> { "KIMURA", "Middle Model", "KRAB" });
        private readonly PrefsInt _mainIndex = new("TypeLayout Words Main", 0);
        private readonly PrefsInt _subIndex = new("TypeLayout Words Sub", 1);
        private readonly PrefsInt _mode = new("TypeLayout Words Mode", 0);
        private readonly PrefsInt _modeBeats = new("TypeLayout Words Mode Beats", 2);
        private readonly PrefsString _eventName = new("TypeLayout Words Event", "MIDDLE MODEL NIGHT");
        private readonly PrefsString _timeFormat = new("TypeLayout Words Time Format", DefaultTimeFormat);
        private readonly PrefsString _dateFormat = new("TypeLayout Words Date Format", DefaultDateFormat);

        private readonly Dictionary<string, string> _resolved = new();
        private readonly Dictionary<(string Template, LogoMode Mode, LogoUnit Unit), string> _withLogos = new();
        private readonly List<string> _wordsSnapshot = new();
        private readonly Func<string, string> _resolveToken;

        private string _main = string.Empty;
        private string _sub = string.Empty;
        private string _event = string.Empty;
        private string _time = string.Empty;
        private string _date = string.Empty;
        private string _bpm = string.Empty;
        private long _beatIndex = long.MinValue;
        private string _joined = string.Empty;
        private string _list = string.Empty;

        public TypeWords()
        {
            _resolveToken = ResolveToken;
        }

        /// <summary>Increments whenever the word list itself changes (used to rebuild the Main/Sub choices).</summary>
        public int WordsVersion { get; private set; }

        public string FormatError { get; private set; }

        /// <summary>Takes this frame's values; drops cached results when any of them changed.</summary>
        public void BeginFrame(double beats, float bpm, DateTime now)
        {
            var changed = UpdateWords();
            PickWords(beats, out var main, out var sub);
            changed |= Assign(ref _main, Word(main));
            changed |= Assign(ref _sub, Word(sub));
            changed |= Assign(ref _event, _eventName.Get() ?? string.Empty);
            changed |= Assign(ref _bpm, bpm.ToString("0", CultureInfo.InvariantCulture));

            FormatError = null;
            changed |= Assign(ref _time, Format(now, _timeFormat.Get(), DefaultTimeFormat));
            changed |= Assign(ref _date, Format(now, _dateFormat.Get(), DefaultDateFormat));

            var beatIndex = (long)Math.Floor(beats);
            if (beatIndex != _beatIndex)
            {
                _beatIndex = beatIndex;
                changed = true;
            }

            if (changed)
            {
                _resolved.Clear();
                _withLogos.Clear();
            }
        }

        /// <summary>The template with every token replaced by this frame's value.</summary>
        public string Resolve(string template)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) return template ?? string.Empty;
            if (_resolved.TryGetValue(template, out var resolved)) return resolved;

            resolved = TextTemplate.Expand(template, _resolveToken);
            _resolved.Add(template, resolved);
            return resolved;
        }

        /// <summary>The template resolved, with its words turned into the logo as mode says (LogoWords).</summary>
        public string Resolve(string template, LogoMode mode, LogoUnit unit = LogoUnit.Word)
        {
            if (mode == LogoMode.Text) return Resolve(template);

            var key = (template ?? string.Empty, mode, unit);
            if (_withLogos.TryGetValue(key, out var text)) return text;

            text = LogoWords.Apply(Resolve(template), mode, unit);
            _withLogos.Add(key, text);
            return text;
        }

        /// <summary>The list of words and how {main} and {sub} are taken from it, for a show's own panel.</summary>
        public VisualElement CreateListSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Dynamic(() => _words.Count, () => CreateWordList(ui)),
                ui.Choice(_mode, "表示", ModeNames),
                ui.Choice(_modeBeats, "変わる間隔", ModeBeatNames),
                ui.Dynamic(() => WordsVersion, () => ui.Column(
                    WordChoice(ui, "メイン", _mainIndex),
                    WordChoice(ui, "サブ", _subIndex))));
        }

        // {main} and {sub}: the chosen words, or, every few beats, the next ones in the list or two at random.
        private void PickWords(double beats, out int main, out int sub)
        {
            main = _mainIndex.Get();
            sub = _subIndex.Get();
            var count = _wordsSnapshot.Count;
            var mode = Math.Clamp(_mode.Get(), 0, ModeNames.Length - 1);
            if (mode == 0 || count == 0) return;

            var step = (long)Math.Floor(beats / ModeBeats[Math.Clamp(_modeBeats.Get(), 0, ModeBeats.Length - 1)]);
            if (mode == 1)
            {
                main = (int)(((step % count) + count) % count);
                sub = (main + 1) % count;
                return;
            }

            main = (int)(Hash(step, 1) % (uint)count);
            sub = count > 1 ? (main + 1 + (int)(Hash(step, 2) % (uint)(count - 1))) % count : main;
        }

        private static uint Hash(long step, uint salt)
        {
            var x = (uint)step * 0x9E3779B1u ^ salt * 0x85EBCA77u;
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return x;
        }

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            var formatError = ui.Label(() => FormatError ?? string.Empty);
            formatError.style.color = new Color(1f, 0.75f, 0.3f);
            return ui.Column(
                ui.Label("Patterns show these through tokens such as {main}.\n" +
                         "Edit a pattern's text to change which token it uses."),
                CreateListSettings(ui),
                ui.Space(),
                ui.Text(_eventName, "Event"),
                ui.Text(_timeFormat, "Time Format"),
                ui.Label(() => $"    {_time}"),
                ui.Text(_dateFormat, "Date Format"),
                ui.Label(() => $"    {_date}"),
                formatError,
                ui.Fold("Tokens", ui.Label(TokenHelp)));
        }

        // One field per word with its Remove button, then Add.
        private VisualElement CreateWordList(ISettingsUi ui)
        {
            var rows = new List<VisualElement> { ui.Section("Words") };
            for (var i = 0; i < _words.Count; i++)
            {
                var index = i;
                rows.Add(ui.Row(
                    ui.Text($"{index + 1}", () => index < _words.Count ? _words[index] : string.Empty,
                        value => _words[index] = value),
                    ui.Button("Remove", () => _words.RemoveAt(index))));
            }

            rows.Add(ui.Button("Add", () => _words.Add(string.Empty)));
            return ui.Column(rows.ToArray());
        }

        private VisualElement WordChoice(ISettingsUi ui, string label, PrefsInt index)
        {
            var options = _wordsSnapshot.Count == 0 ? new[] { "(no words)" } : _wordsSnapshot.ToArray();
            return ui.Choice(label, options, () => Math.Clamp(index.Get(), 0, options.Length - 1),
                value => index.Set(value));
        }

        private string ResolveToken(string name)
        {
            switch (name)
            {
                case "main":
                    return _main;
                case "sub":
                    return _sub;
                case "event":
                    return _event;
                case "time":
                    return _time;
                case "date":
                    return _date;
                case "bpm":
                    return _bpm;
                case "words":
                    return _joined;
                case "list":
                    return _list;
                case "bar":
                    return (Math.Floor(_beatIndex / 4.0) + 1).ToString("0", CultureInfo.InvariantCulture);
                case "beat":
                    return (((_beatIndex % 4) + 4) % 4 + 1).ToString(CultureInfo.InvariantCulture);
                case "position":
                    return $"{ResolveToken("bar")}.{ResolveToken("beat")}";
            }

            if (name.StartsWith("word", StringComparison.Ordinal)
                && int.TryParse(name.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                return number >= 1 && number <= _wordsSnapshot.Count ? _wordsSnapshot[number - 1] : string.Empty;

            return null;
        }

        private bool UpdateWords()
        {
            var words = _words.Get();
            var count = words?.Count ?? 0;
            var same = count == _wordsSnapshot.Count;
            for (var i = 0; same && i < count; i++)
                same = string.Equals(words[i], _wordsSnapshot[i], StringComparison.Ordinal);

            if (same) return false;

            _wordsSnapshot.Clear();
            for (var i = 0; i < count; i++)
                _wordsSnapshot.Add(words[i] ?? string.Empty);

            _joined = string.Join(" ", _wordsSnapshot);
            _list = string.Join("|", _wordsSnapshot);
            WordsVersion++;
            return true;
        }

        private string Word(int index)
        {
            return index >= 0 && index < _wordsSnapshot.Count ? _wordsSnapshot[index] : string.Empty;
        }

        private string Format(DateTime now, string format, string fallback)
        {
            try
            {
                return now.ToString(string.IsNullOrEmpty(format) ? fallback : format, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                FormatError = $"Invalid date/time format \"{format}\"; showing {fallback}.";
                return now.ToString(fallback, CultureInfo.InvariantCulture);
            }
        }

        private static bool Assign(ref string field, string value)
        {
            if (string.Equals(field, value, StringComparison.Ordinal)) return false;

            field = value;
            return true;
        }
    }
}
