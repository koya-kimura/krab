using System.Collections.Generic;
using System.Linq;
using Krab.Console.Unity;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.Performance.Credits;
using Krab.TypeLayout.Core.Text;
using Krab.TypeLayout.Performance;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // The text over the picture: Type Layout's patterns as chips, several on at once, or with ソロ only the one pressed.
    // Each pattern, the next one alone and all off have a pad.
    public sealed partial class ShowConsole
    {
        private const string TextMidiPrefix = "Text.";

        private readonly PrefsBool _textSolo = new("Show Text Solo", false);
        private readonly List<(TypePattern Pattern, ToggleChip Chip)> _textChips = new();
        private readonly Dictionary<TypePattern, string> _textMidiIds = new();
        private TypeLayoutPerformance _type;
        private CreditsPattern _credits;
        private CreditsLogo _logo;

        // The patterns the show uses; the others stay off and out of the panel.
        private static readonly string[] ShownPatterns =
        {
            "Ticker", "Columns", "Wave", "Orbit", "Letter Grid", "Diagonal", "Big Letter", "Dial",
            CreditsPattern.PatternName
        };

        private List<TypePattern> _shownPatterns;

        private IReadOnlyList<TypePattern> Patterns => _type
            ? _shownPatterns ??= _type.Patterns.Where(pattern => ShownPatterns.Contains(pattern.Name)).ToList()
            : System.Array.Empty<TypePattern>();

        // The show's own pattern, the credits, added to Type Layout's before the panel lists them; and the show's
        // logo, which Type Layout lays out in the credits and in place of words.
        private void AddCredits(TypeLayoutPerformance type)
        {
            if (!type || _credits != null) return;

            _logo = new CreditsLogo();
            type.Logo = _logo.Texture;
            _credits = new CreditsPattern(type);
            type.AddPattern(_credits);
        }

        private void DisposeCredits()
        {
            if (_type) _type.Logo = null;
            _logo?.Dispose();
            _logo = null;
            _credits = null;
        }

        // Patterns the show does not use, turned off in case they were saved on.
        private void HideOtherPatterns()
        {
            if (!_type) return;

            foreach (var pattern in _type.Patterns)
            {
                if (!ShownPatterns.Contains(pattern.Name)) pattern.Enabled = false;
            }
        }

        private void RegisterTextMidi()
        {
            HideOtherPatterns();
            if (!_type || !_midi) return;

            foreach (var pattern in Patterns)
            {
                _midi.RegisterTrigger(TextMidiPrefix + pattern.Name, pattern.Name, ConsolePalette.Accent,
                    () => Press(pattern), isOn: () => pattern.Enabled);
                // As registered: Learn adds the console's prefix itself.
                _textMidiIds[pattern] = TextMidiPrefix + pattern.Name;
            }

            _midi.RegisterTrigger(TextMidiPrefix + "Next", "文字 次", ConsolePalette.Accent, NextTextAlone);
            _midi.RegisterTrigger(TextMidiPrefix + "Off", "文字 オフ", ConsolePalette.Accent, TextOff);
            // Each of 文字 / ロゴ / 混ぜる on a pad of its own (a row of them on one pad goes round); the old pad that
            // went round is kept for what was learned onto it.
            for (var i = 0; i < TypeLayoutPerformance.LogoModeNames.Length; i++)
            {
                var mode = (LogoMode)i;
                _midi.RegisterTrigger(LogoModeMidiId(i), "並べるもの " + TypeLayoutPerformance.LogoModeNames[i],
                    ConsolePalette.Accent, () => _type.LogoMode = mode, isOn: () => _type && _type.LogoMode == mode);
            }

            _midi.RegisterTrigger(TextMidiPrefix + "Logo Mode", "文字 並べるもの（順に）", ConsolePalette.Accent,
                NextLogoMode);
        }

        private static string LogoModeMidiId(int mode) => TextMidiPrefix + "Logo Mode." + mode;

        private VisualElement CreateText()
        {
            if (!_type) return ConsoleUi.Label("Type Layoutが見つかりません。", "kc-dim");

            var solo = new ToggleChip("ソロ", ConsolePalette.Accent, value: _textSolo.Get());
            solo.ValueChanged += (_, value) => _textSolo.Set(value);
            Learnable(solo, TextMidiPrefix + "Solo", "文字 ソロ", () => _textSolo.Set(!_textSolo.Get()), _textSolo.Get);
            var count = ConsoleUi.Label(string.Empty, "kc-dim");
            var head = ConsoleUi.Wrap(solo,
                ConsoleBind.Trigger(ConsoleUi.Button("全部オフ", TextOff, "kc-button--small"), TextMidiPrefix + "Off"),
                ConsoleBind.Trigger(ConsoleUi.Button("次だけ", NextTextAlone, "kc-button--small"), TextMidiPrefix + "Next"),
                count);

            _textChips.RemoveAll(entry => entry.Chip.panel == null);
            var chips = new List<VisualElement>();
            foreach (var pattern in Patterns)
            {
                var chip = new ToggleChip(pattern.Name, ConsolePalette.Accent, value: pattern.Enabled)
                {
                    tooltip = pattern.Description
                };
                chip.style.flexGrow = 0f;
                chip.ValueChanged += (self, _) =>
                {
                    Press(pattern);
                    self.SetValueWithoutNotify(pattern.Enabled);
                };
                if (_textMidiIds.TryGetValue(pattern, out var midiId)) ConsoleBind.Trigger(chip, midiId);
                _textChips.Add((pattern, chip));
                chips.Add(chip);
            }

            var root = ConsoleUi.Stack(
                ConsoleUi.Fold("パターン", "Show Text Patterns", head, ConsoleUi.Wrap(chips.ToArray()), CreateLogo()),
                ConsoleUi.Fold("文言", "Show Text Words", _type.Words.CreateListSettings(_ui)));
            root.schedule.Execute(() =>
            {
                if (solo.Value != _textSolo.Get()) solo.SetValueWithoutNotify(_textSolo.Get());
                count.text = $"{Patterns.Count(pattern => pattern.Enabled)} / {Patterns.Count}";
                foreach (var (pattern, chip) in _textChips)
                {
                    if (chip.Value != pattern.Enabled) chip.SetValueWithoutNotify(pattern.Enabled);
                }
            }).Every(150);
            return root;
        }

        // ソロ: only this one. Otherwise on / off.
        private void Press(TypePattern pattern)
        {
            if (!_textSolo.Get())
            {
                pattern.Enabled = !pattern.Enabled;
                return;
            }

            foreach (var other in Patterns) other.Enabled = other == pattern;
        }

        // The pattern after the last one on, alone.
        private void NextTextAlone()
        {
            var patterns = Patterns;
            if (patterns.Count == 0) return;

            var last = -1;
            for (var i = 0; i < patterns.Count; i++)
            {
                if (patterns[i].Enabled) last = i;
            }

            var next = (last + 1) % patterns.Count;
            for (var i = 0; i < patterns.Count; i++) patterns[i].Enabled = i == next;
        }

        // 並べるもの (words, a logo for each word, or every other word a logo) and the logo's size; Credits keeps its
        // words. Each of 並べるもの is a button (and a pad) of its own.
        private VisualElement CreateLogo()
        {
            var buttons = TypeLayoutPerformance.LogoModeNames.Select((name, index) =>
            {
                var mode = (LogoMode)index;
                return ConsoleBind.Trigger(ConsoleUi.Button(name, () => _type.LogoMode = mode, "kc-button--small"),
                    LogoModeMidiId(index));
            }).ToArray();
            var modes = ConsoleUi.Wrap(buttons);
            modes.schedule.Execute(() =>
            {
                for (var i = 0; i < buttons.Length; i++) ConsoleUi.SetOn(buttons[i], (int)_type.LogoMode == i);
            }).Every(200);

            var size = new ConsoleParameter("Show Text Logo Size", "ロゴの大きさ", TypeLayoutPerformance.MinLogoSize,
                TypeLayoutPerformance.MaxLogoSize, _type.LogoSize, format: value => $"{value:0.00}");
            size.Changed += (parameter, source) =>
            {
                if (source != ParameterSource.Code) _type.LogoSize = (float)parameter.Value;
            };
            var fader = new Fader(size);
            fader.schedule.Execute(() =>
            {
                if (System.Math.Abs(size.Value - _type.LogoSize) > 0.001) size.SetValue(_type.LogoSize, ParameterSource.Code);
            }).Every(200);

            return ConsoleUi.Stack(ConsoleUi.Field("並べるもの", modes), ConsoleUi.Field("ロゴの大きさ", fader));
        }

        // 文字 → ロゴ → 混ぜる → 文字.
        private void NextLogoMode()
        {
            if (!_type) return;

            _type.LogoMode = (LogoMode)(((int)_type.LogoMode + 1) % TypeLayoutPerformance.LogoModeNames.Length);
        }

        private void TextOff()
        {
            foreach (var pattern in Patterns) pattern.Enabled = false;
        }
    }
}
