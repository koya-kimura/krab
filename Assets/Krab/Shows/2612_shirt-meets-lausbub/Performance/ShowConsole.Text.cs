using System.Collections.Generic;
using System.Linq;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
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

        // The patterns the show uses; the others stay off and out of the panel.
        private static readonly string[] ShownPatterns =
            { "Ticker", "Columns", "Wave", "Orbit", "Letter Grid", "Diagonal", "Big Letter", "Dial" };

        private List<TypePattern> _shownPatterns;

        private IReadOnlyList<TypePattern> Patterns => _type
            ? _shownPatterns ??= _type.Patterns.Where(pattern => ShownPatterns.Contains(pattern.Name)).ToList()
            : System.Array.Empty<TypePattern>();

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
        }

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

            var root = ConsoleUi.Stack(ConsoleUi.Fold("パターン", "Show Text Patterns", head, ConsoleUi.Wrap(chips.ToArray())),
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

        private void TextOff()
        {
            foreach (var pattern in Patterns) pattern.Enabled = false;
        }
    }
}
