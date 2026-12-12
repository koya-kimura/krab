using System.Collections.Generic;
using System.Linq;
using System.Text;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Console.Unity;
using UnityEngine;

namespace Krab.Console.Midi
{
    // A pad that plays a row of triggers in turn ("続けて覚える"): two make a switch (2拍 ⇄ オフ), more a state that
    // moves on with each press. The row is an action of its own on the pad; the triggers in it keep their own
    // bindings elsewhere. Each press plays the trigger after the one that is on now (as its light says), the first
    // when none is; a row of plain buttons (no light) goes on from the one played last. Each step may have its own
    // LED color, and the row a name of its own. Edited through ConsoleMidi.PadEdit.cs (PadEditor), saved with the settings
    // (ConsoleStore).
    public sealed partial class ConsoleMidi
    {
        private const string ChainIdPart = "Chain.";
        private const string LabelSeparator = " / ";
        private const string CurrentMark = "▸";

        private readonly List<Chain> _chains = new();
        private readonly Dictionary<string, System.Func<bool>> _isOn = new();
        private bool _chainsDirty;

        /// <summary>The row of trigger ids the pad plays in turn, or null when it plays one (or none).</summary>
        public IReadOnlyList<string> GetChain(MidiControl control) => FindChain(control)?.Steps;

        /// <summary>
        /// Adds the trigger after what the pad plays, so it plays them in turn. With nothing on the pad it is bound as
        /// usual. False (with why) when the trigger is in the row already.
        /// </summary>
        public bool AppendToChain(MidiControl control, ConsoleMidiAction trigger, out string problem)
        {
            problem = null;
            if (_bindings == null || trigger is not { IsTrigger: true }) return false;

            var chain = FindChain(control);
            var current = Find(control);
            if (chain == null && (current == null || current == trigger))
            {
                _bindings.Bind(trigger.Id, control);
                return true;
            }

            // A plain binding's picked color goes with it into the row.
            var row = chain != null ? chain.Copy() : new ChainRow(current.Id, GetLedChoice(current));
            if (row.Steps.Contains(trigger.Id))
            {
                problem = $"「{trigger.Label}」はもう並んでいる";
                return false;
            }

            row.Add(trigger.Id, -1);
            SetChain(control, row);
            return true;
        }

        /// <summary>Takes the last trigger off the pad's row; one left goes back to being bound as usual.</summary>
        public void RemoveLastFromChain(MidiControl control)
        {
            var chain = FindChain(control);
            if (chain != null) RemovePadStep(control, chain.Steps.Count - 1);
        }

        // Rows of fewer than two go back to a plain binding (its color kept as the action's own) or nothing.
        private void SetChain(MidiControl control, ChainRow row)
        {
            RemoveChain(control);
            if (row.Steps.Count == 1)
            {
                var only = _actions.FirstOrDefault(action => action.Id == row.Steps[0]);
                _bindings.Bind(row.Steps[0], control);
                if (only != null && row.Colors[0] >= 0) SetLedChoice(only, row.Colors[0]);
            }
            else if (row.Steps.Count > 1)
            {
                AddChain(control, row);
                _bindings.Bind(ChainId(control), control);
            }

            SaveChains();
            Changed?.Invoke();
        }

        private void AddChain(MidiControl control, ChainRow row)
        {
            var chain = new Chain(control, row);
            _chains.Add(chain);
            var action = new ConsoleMidiAction(ChainId(control), string.Empty, ConsolePalette.Foreground,
                () => Step(chain), null, control) { IsChain = true };
            chain.Action = action;
            _actions.Add(action);
            if (_attached) Attach(action);
            // The steps carry the colors; a color picked for the row itself (before steps had them) would hide them.
            if (_bindings != null && _bindings.GetLedChoice(action.Id) >= 0) _bindings.SetLedChoice(action.Id, -1);
            _chainsDirty = true;
        }

        private void RemoveChain(MidiControl control)
        {
            var chain = FindChain(control);
            if (chain == null) return;

            _chains.Remove(chain);
            _actions.Remove(chain.Action);
            if (_bindings == null) return;

            _bindings.ClearLedSource(chain.Action.Id);
            _bindings.UnregisterAction(chain.Action.Id);
        }

        private Chain FindChain(MidiControl control) => _chains.FirstOrDefault(chain => chain.Control == control);

        private string ChainId(MidiControl control) =>
            $"{_idPrefix}{ChainIdPart}{(int)control.Device}.{(int)control.Type}.{control.Channel}.{control.Number}";

        // One press: the trigger after the one that is on now (CurrentStep); the first when none is.
        private void Step(Chain chain)
        {
            var current = CurrentStep(chain);
            var next = current < 0 ? 0 : (current + 1) % chain.Steps.Count;
            chain.Last = next;
            Play(chain.Steps[next], chain.Control);
            _chainsDirty = true;
        }

        // The step whose light is on, -1 when none is; when no step has a light, the one played last (-1 before the
        // first press).
        private int CurrentStep(Chain chain) => HasLight(chain) ? StepOn(chain) : chain.Last;

        // A step that knows whether it is on (a choice's option, a switch).
        private bool HasLight(Chain chain) => chain.Steps.Any(step => _isOn.ContainsKey(step));

        private int StepOn(Chain chain)
        {
            for (var i = 0; i < chain.Steps.Count; i++)
            {
                if (_isOn.TryGetValue(chain.Steps[i], out var isOn) && isOn()) return i;
            }

            return -1;
        }

        // A trigger of the console calls its press; one its owner registered gets a press and a release.
        private void Play(string id, MidiControl control)
        {
            var action = _actions.FirstOrDefault(candidate => candidate.Id == id && candidate.IsTrigger);
            if (action is { IsExternal: false })
            {
                Fire(action);
                return;
            }

            var binding = _bindings?.GetBinding(id);
            if (binding == null) return;

            binding.Action.Execute(new MidiMessage(control, 1f, true, false));
            binding.Action.Execute(new MidiMessage(control, 0f, false, true));
            if (_console) _console.Log.Add("midi", $"→ {action?.Label ?? id}");
            if (action != null) Received?.Invoke(action);
        }

        // Each frame: a row whose pad was given to something else goes; the others show their step.
        private void UpdateChains()
        {
            for (var i = _chains.Count - 1; i >= 0; i--)
            {
                var chain = _chains[i];
                if (_bindings.GetControl(chain.Action.Id, chain.Control.Device) == chain.Control) continue;

                RemoveChain(chain.Control);
                SaveChains();
                Changed?.Invoke();
            }

            var changed = false;
            foreach (var chain in _chains)
            {
                var current = CurrentStep(chain);
                if (current == chain.Shown && !_chainsDirty) continue;

                chain.Shown = current;
                chain.Action.Label = ChainLabel(chain, current);
                // Bright while a step is on; a row of plain buttons stays dim but while held.
                _bindings.SetLedSource(chain.Action.Id, StepColor(chain, Mathf.Max(0, current)),
                    () => HasLight(chain) && StepOn(chain) >= 0);
                changed = true;
            }

            _chainsDirty = false;
            if (changed) Changed?.Invoke();
        }

        // A step's LED color: the one picked for it in the row, else the color its own pad would show.
        private Color StepColor(Chain chain, int index)
        {
            var choice = chain.Colors[index];
            var entries = ApcMiniMk2LedPalette.Entries;
            if (choice >= 0 && choice < entries.Count) return entries[choice].Color;

            var action = StepAction(chain, index);
            return action != null ? PadColor(action) : ConsolePalette.Foreground;
        }

        // The color a row's pad shows: its step now, else the first; null for an action that is not a row.
        private Color? ChainColor(ConsoleMidiAction action)
        {
            var chain = _chains.FirstOrDefault(candidate => candidate.Action == action);
            return chain == null ? null : StepColor(chain, Mathf.Clamp(chain.Shown, 0, chain.Steps.Count - 1));
        }

        private ConsoleMidiAction StepAction(Chain chain, int index) =>
            _actions.FirstOrDefault(action => action.Id == chain.Steps[index] && action.IsTrigger);

        // Its own name, else the steps' names after what they share (「拍ごとに：間隔 ▸2拍 / オフ」), the one on now
        // marked.
        private string ChainLabel(Chain chain, int current)
        {
            if (!string.IsNullOrEmpty(chain.Name)) return chain.Name;

            var labels = new string[chain.Steps.Count];
            for (var i = 0; i < labels.Length; i++) labels[i] = StepLabel(chain, i);

            var shared = SharedPrefix(labels);
            var builder = new StringBuilder(shared);
            for (var i = 0; i < labels.Length; i++)
            {
                if (i > 0) builder.Append(LabelSeparator);
                if (i == current) builder.Append(CurrentMark);
                builder.Append(labels[i], shared.Length, labels[i].Length - shared.Length);
            }

            return builder.ToString();
        }

        private string StepLabel(Chain chain, int index) => StepAction(chain, index)?.Label ?? chain.Steps[index];

        // The words all labels begin with, up to and with a space.
        private static string SharedPrefix(string[] labels)
        {
            var first = labels[0];
            var length = first.Length;
            foreach (var label in labels)
            {
                var same = 0;
                while (same < length && same < label.Length && label[same] == first[same]) same++;
                length = same;
            }

            var space = length == 0 ? -1 : first.LastIndexOf(' ', length - 1);
            return space < 0 ? string.Empty : first.Substring(0, space + 1);
        }

        private void RememberLight(string bindingId, System.Func<bool> isOn)
        {
            if (isOn != null) _isOn[bindingId] = isOn;
        }

        // A row's steps, their colors (-1: the step's own) and its name, as edited and saved.
        private class ChainRow
        {
            public ChainRow()
            {
            }

            public ChainRow(string step, int color)
            {
                Add(step, color);
            }

            public List<string> Steps { get; } = new();
            public List<int> Colors { get; } = new();
            public string Name { get; set; } = string.Empty;

            public void Add(string step, int color)
            {
                Steps.Add(step);
                Colors.Add(color);
            }

            public ChainRow Copy()
            {
                var copy = new ChainRow { Name = Name };
                for (var i = 0; i < Steps.Count; i++) copy.Add(Steps[i], Colors[i]);
                return copy;
            }
        }

        private sealed class Chain : ChainRow
        {
            public Chain(MidiControl control, ChainRow row)
            {
                Control = control;
                Name = row.Name;
                for (var i = 0; i < row.Steps.Count; i++) Add(row.Steps[i], row.Colors[i]);
            }

            public MidiControl Control { get; }
            public ConsoleMidiAction Action { get; set; }

            // The step played last (-1 before the first press) and the one the pad shows.
            public int Last { get; set; } = -1;
            public int Shown { get; set; } = int.MinValue;
        }
    }
}
