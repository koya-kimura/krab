using System;
using System.Collections.Generic;
using Krab.Common.Midi.Actions;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using UnityEngine;

namespace Krab.Common.Midi.Bindings
{
    // The owner of an action may light its pads itself: in its own color, bright while what it plays is on.
    public sealed partial class MidiBindingManager
    {
        private readonly Dictionary<string, LedSource> _ledSources = new();

        /// <summary>
        /// Lights the action's pads in <paramref name="color"/>'s hue: at full brightness while <paramref name="isOn"/> says so or the
        /// pad is held, dim otherwise. Replaces the LED color saved for the binding. Set before or after the action is
        /// registered; it stays until <see cref="ClearLedSource"/>.
        /// </summary>
        public void SetLedSource(string actionId, Color color, Func<bool> isOn = null)
        {
            if (string.IsNullOrEmpty(actionId)) throw new ArgumentException("An action id is required.", nameof(actionId));

            // At full brightness, so a pad that is on lights at 100% whatever the color's own darkness.
            var level = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (level > 0f) color = new Color(color.r / level, color.g / level, color.b / level, color.a);
            _ledSources[actionId] = new LedSource(color, isOn);
        }

        public void ClearLedSource(string actionId) => _ledSources.Remove(actionId);

        /// <summary>
        /// The LED color picked for the action from the APC mini mk2's fixed colors
        /// (<see cref="ApcMiniMk2LedPalette.Entries"/>); -1 for its own color.
        /// </summary>
        public int GetLedChoice(string actionId) => _repository?.GetLedChoice(actionId).Get() ?? -1;

        public void SetLedChoice(string actionId, int choice)
        {
            if (_repository == null) return;

            _repository.GetLedChoice(actionId).Set(choice);
            BindingChanged?.Invoke(actionId);
        }

        /// <summary>The color the binding's pad shows now.</summary>
        public Color ResolveLedColor(MidiBinding binding)
        {
            var choice = GetLedChoice(binding.ParamId);
            var entries = ApcMiniMk2LedPalette.Entries;
            Color? chosen = choice >= 0 && choice < entries.Count ? entries[choice].Color : null;
            if (!_ledSources.TryGetValue(binding.ParamId, out var source))
                return chosen.HasValue ? binding.Action.ResolveLedColor(chosen.Value) : binding.ResolveLedColor();

            var color = chosen ?? source.Color;
            var held = binding.Action is OneShotMidiAction { IsActive: true };
            return held || (source.IsOn?.Invoke() ?? false) ? color : MidiLedColor.Dim(color);
        }

        private readonly struct LedSource
        {
            public LedSource(Color color, Func<bool> isOn)
            {
                Color = color;
                IsOn = isOn;
            }

            public Color Color { get; }
            public Func<bool> IsOn { get; }
        }
    }
}
