using System;
using System.Collections.Generic;
using Krab.Common.Midi.Actions;
using Krab.Common.Midi.Core;
using UnityEngine;

namespace Krab.Common.Midi.Bindings
{
    // Typed helpers that create an action, register it under its id and return it; radio and sequence actions
    // register one binding per option or step, and can change how many later.
    public sealed partial class MidiBindingManager
    {
        public ToggleMidiAction RegisterToggle(string actionId, Param<bool> value)
        {
            var action = new ToggleMidiAction(actionId, value, _stateRepository);
            Register(actionId, action);
            return action;
        }

        public FloatMidiAction RegisterFloat(string actionId, Param<float> value)
        {
            var action = new FloatMidiAction(value);
            Register(actionId, action);
            return action;
        }

        public OneShotMidiAction RegisterOneShot(string actionId, Param<bool> value)
        {
            var action = new OneShotMidiAction(value);
            Register(actionId, action);
            return action;
        }

        public MomentaryMidiAction RegisterMomentary(string actionId, Param<bool> value)
        {
            var action = new MomentaryMidiAction(value);
            Register(actionId, action);
            return action;
        }

        public StateMidiAction RegisterState(string actionId, Param<int> value, int stateCount,
            IReadOnlyList<Color> stateColors = null)
        {
            var action = new StateMidiAction(actionId, value, stateCount, stateColors, _stateRepository);
            Register(actionId, action);
            return action;
        }

        public RadioMidiAction RegisterRadio(string actionId, Param<int> selectedIndex, int optionCount)
        {
            var optionKeys = new string[optionCount];
            for (var i = 0; i < optionKeys.Length; i++) optionKeys[i] = i.ToString();
            return RegisterRadio(actionId, selectedIndex, optionKeys);
        }

        public RadioMidiAction RegisterRadio(string actionId, Param<int> selectedIndex,
            IReadOnlyList<string> optionKeys)
        {
            ValidateActionId(actionId);
            EnsureActionIdAvailable(actionId);

            var action = new RadioMidiAction(actionId, selectedIndex, optionKeys, _stateRepository);
            RegisterAction(actionId, action, optionKeys.Count, i => action.GetBindingIdForKey(optionKeys[i]),
                i => action.CreateOption(optionKeys[i]));
            return action;
        }

        public void SetRadioOptions(string actionId, IReadOnlyList<string> optionKeys)
        {
            if (!_actions.TryGetValue(actionId, out var registration) ||
                registration.Owner is not RadioMidiAction radio)
                throw new InvalidOperationException($"Radio action is not registered: {actionId}");

            if (optionKeys == null || optionKeys.Count < 1)
                throw new ArgumentException("A radio group requires at least one option.", nameof(optionKeys));

            var newBindingIds = new string[optionKeys.Count];
            var unique = new HashSet<string>();
            for (var i = 0; i < optionKeys.Count; i++)
            {
                newBindingIds[i] = radio.GetBindingIdForKey(optionKeys[i]);
                if (!unique.Add(newBindingIds[i]))
                    throw new ArgumentException("Radio option keys must be unique.", nameof(optionKeys));
            }

            ReplaceBindings(registration, newBindingIds, () => radio.SetOptionKeys(optionKeys),
                i => radio.CreateOption(optionKeys[i]));
        }

        public SequenceMidiAction RegisterSequence(string actionId, int stepCount,
            SequenceLedPalette? palette = null)
        {
            ValidateActionId(actionId);
            EnsureActionIdAvailable(actionId);

            var action = new SequenceMidiAction(actionId, stepCount, palette ?? SequenceLedPalette.Default,
                _stateRepository);
            RegisterAction(actionId, action, stepCount, action.GetBindingId, action.CreateStep);
            return action;
        }

        public void SetSequenceStepCount(string actionId, int stepCount)
        {
            if (stepCount < 1) throw new ArgumentOutOfRangeException(nameof(stepCount));
            if (!_actions.TryGetValue(actionId, out var registration) ||
                registration.Owner is not SequenceMidiAction sequence)
                throw new InvalidOperationException($"Sequence action is not registered: {actionId}");

            if (sequence.StepCount == stepCount) return;

            var newBindingIds = new string[stepCount];
            for (var i = 0; i < stepCount; i++) newBindingIds[i] = sequence.GetBindingIdForIndex(i);

            ReplaceBindings(registration, newBindingIds, () => sequence.SetStepCount(stepCount), sequence.CreateStep);
        }
    }
}
