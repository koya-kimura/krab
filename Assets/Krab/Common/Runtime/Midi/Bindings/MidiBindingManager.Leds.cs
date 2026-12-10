using System;
using System.Collections.Generic;
using Krab.Common.Midi.Actions;
using UnityEngine;

namespace Krab.Common.Midi.Bindings
{
    // The owner of an action may light its pads itself: in its own color, bright while what it plays is on.
    public sealed partial class MidiBindingManager
    {
        private readonly Dictionary<string, LedSource> _ledSources = new();

        /// <summary>
        /// Lights the action's pads in <paramref name="color"/>: bright while <paramref name="isOn"/> says so or the
        /// pad is held, dim otherwise. Replaces the LED color saved for the binding. Set before or after the action is
        /// registered; it stays until <see cref="ClearLedSource"/>.
        /// </summary>
        public void SetLedSource(string actionId, Color color, Func<bool> isOn = null)
        {
            if (string.IsNullOrEmpty(actionId)) throw new ArgumentException("An action id is required.", nameof(actionId));

            _ledSources[actionId] = new LedSource(color, isOn);
        }

        public void ClearLedSource(string actionId) => _ledSources.Remove(actionId);

        /// <summary>The color the binding's pad shows now.</summary>
        public Color ResolveLedColor(MidiBinding binding)
        {
            if (!_ledSources.TryGetValue(binding.ParamId, out var source)) return binding.ResolveLedColor();

            var held = binding.Action is OneShotMidiAction { IsActive: true };
            return held || (source.IsOn?.Invoke() ?? false) ? source.Color : MidiLedColor.Dim(source.Color);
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
