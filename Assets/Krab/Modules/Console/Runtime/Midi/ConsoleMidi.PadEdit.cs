using System.Collections.Generic;
using System.Linq;
using System.Text;
using Krab.Common.Midi.Core;
using Krab.Console.Unity;
using UnityEngine;

namespace Krab.Console.Midi
{
    /// <summary>One thing a pad plays, as the pad editor (PadEditor) lists it.</summary>
    public readonly struct PadStep
    {
        public PadStep(string id, string label, string place, int ledChoice, Color color, bool current)
        {
            Id = id;
            Label = label;
            Place = place;
            LedChoice = ledChoice;
            Color = color;
            IsCurrent = current;
        }

        public string Id { get; }
        public string Label { get; }

        /// <summary>Where its button is on the screen (panel › tab › fold), or empty.</summary>
        public string Place { get; }

        /// <summary>The color the pad shows while it is the one on.</summary>
        public Color Color { get; }

        /// <summary>The APC mini mk2 color picked for it (ApcMiniMk2LedPalette.Entries), -1 for the action's own.</summary>
        public int LedChoice { get; }

        /// <summary>It is on now (a row's step), or the pad plays only it.</summary>
        public bool IsCurrent { get; }
    }

    // What the pad editor changes: a pad's name, the colors of what it plays, the order of a row. A pad that plays one
    // action edits that action (its name and color are the action's, on every pad); a row edits itself.
    public sealed partial class ConsoleMidi
    {
        private const string ChainPrefsPrefix = "Krab.Console.Midi.Chains.";
        private const char NameMark = '\u0001';
        private const char ColorMark = '\u0002';

        /// <summary>What the pad plays: a row's steps in order, the one action, or nothing.</summary>
        public IReadOnlyList<PadStep> GetPadSteps(MidiControl control)
        {
            var chain = FindChain(control);
            if (chain != null)
            {
                var current = CurrentStep(chain);
                return chain.Steps.Select((id, i) => new PadStep(id, StepLabel(chain, i), GetPlace(id), chain.Colors[i],
                    StepColor(chain, i), i == current)).ToList();
            }

            var action = Find(control);
            return action == null
                ? new PadStep[0]
                : new[]
                {
                    new PadStep(action.Id, action.Label, GetPlace(action.Id), GetLedChoice(action), PadColor(action),
                        true)
                };
        }

        /// <summary>The name the pad shows: a row's own (empty for the automatic one), or the action's.</summary>
        public string GetPadName(MidiControl control)
        {
            var chain = FindChain(control);
            return chain != null ? chain.Name : Find(control)?.Label ?? string.Empty;
        }

        /// <summary>The name the pad would have without one of its own (a row's steps, the action's default).</summary>
        public string GetPadDefaultName(MidiControl control)
        {
            var chain = FindChain(control);
            if (chain != null)
            {
                var row = chain.Copy();
                row.Name = string.Empty;
                return ChainLabel(new Chain(control, row), -1);
            }

            return Find(control)?.DefaultLabel ?? string.Empty;
        }

        /// <summary>Names the pad; empty gives it back its automatic or default name.</summary>
        public void SetPadName(MidiControl control, string name)
        {
            name = name?.Trim() ?? string.Empty;
            var chain = FindChain(control);
            if (chain == null)
            {
                SetLabel(Find(control), name);
                return;
            }

            if (chain.Name == name) return;

            chain.Name = name;
            EditedChain();
        }

        /// <summary>The LED color of what the pad plays at index (-1 for the action's own).</summary>
        public void SetPadStepLed(MidiControl control, int index, int choice)
        {
            var chain = FindChain(control);
            if (chain == null)
            {
                SetLedChoice(Find(control), choice);
                return;
            }

            if (index < 0 || index >= chain.Steps.Count || chain.Colors[index] == choice) return;

            chain.Colors[index] = choice;
            EditedChain();
        }

        /// <summary>Moves a row's step by offset (−1 earlier, +1 later); its color goes with it.</summary>
        public void MovePadStep(MidiControl control, int index, int offset)
        {
            var chain = FindChain(control);
            var other = index + offset;
            if (chain == null || index < 0 || index >= chain.Steps.Count || other < 0 || other >= chain.Steps.Count)
                return;

            (chain.Steps[index], chain.Steps[other]) = (chain.Steps[other], chain.Steps[index]);
            (chain.Colors[index], chain.Colors[other]) = (chain.Colors[other], chain.Colors[index]);
            if (chain.Last == index) chain.Last = other;
            else if (chain.Last == other) chain.Last = index;
            EditedChain();
        }

        /// <summary>Takes a step off the pad (the only one clears the pad); one left is bound as usual.</summary>
        public void RemovePadStep(MidiControl control, int index)
        {
            var chain = FindChain(control);
            if (chain == null)
            {
                if (index == 0) Unbind(control);
                return;
            }

            if (index < 0 || index >= chain.Steps.Count) return;

            var row = chain.Copy();
            row.Steps.RemoveAt(index);
            row.Colors.RemoveAt(index);
            SetChain(control, row);
        }

        private void EditedChain()
        {
            _chainsDirty = true;
            SaveChains();
            Changed?.Invoke();
        }

        // A line per row, tab separated: device, type, channel, number, then the name (after NameMark, if any) and
        // the steps (an id, then ColorMark and the color when one is picked).
        private void LoadChains()
        {
            var text = ConsoleStore.GetString(ChainPrefsPrefix + _idPrefix, string.Empty);
            foreach (var line in text.Split('\n'))
            {
                var parts = line.Split('\t');
                if (parts.Length < 4 || !int.TryParse(parts[0], out var device) ||
                    !int.TryParse(parts[1], out var type) || !int.TryParse(parts[2], out var channel) ||
                    !int.TryParse(parts[3], out var number))
                    continue;

                var row = new ChainRow();
                foreach (var part in parts.Skip(4))
                {
                    if (part.Length > 0 && part[0] == NameMark)
                    {
                        row.Name = part.Substring(1);
                        continue;
                    }

                    var mark = part.IndexOf(ColorMark);
                    var color = -1;
                    if (mark >= 0 && !int.TryParse(part.Substring(mark + 1), out color)) color = -1;
                    var id = mark >= 0 ? part.Substring(0, mark) : part;
                    if (id.Length > 0 && !row.Steps.Contains(id)) row.Add(id, color);
                }

                var control = new MidiControl((MidiMessageType)type, channel, number, (MidiDeviceKind)device);
                if (row.Steps.Count < 2 || FindChain(control) != null) continue;

                AddChain(control, row);
                _bindings.Bind(ChainId(control), control);
            }
        }

        private void SaveChains()
        {
            var builder = new StringBuilder();
            foreach (var chain in _chains)
            {
                var control = chain.Control;
                builder.Append((int)control.Device).Append('\t').Append((int)control.Type).Append('\t')
                    .Append(control.Channel).Append('\t').Append(control.Number);
                if (!string.IsNullOrEmpty(chain.Name)) builder.Append('\t').Append(NameMark).Append(Clean(chain.Name));
                for (var i = 0; i < chain.Steps.Count; i++)
                {
                    builder.Append('\t').Append(chain.Steps[i]);
                    if (chain.Colors[i] >= 0) builder.Append(ColorMark).Append(chain.Colors[i]);
                }

                builder.Append('\n');
            }

            ConsoleStore.SetString(ChainPrefsPrefix + _idPrefix, builder.ToString());
        }

        // A name keeps to its field.
        private static string Clean(string name) => name.Replace('\t', ' ').Replace('\n', ' ');
    }
}
