using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;

namespace Krab.Shows.ShirtMeetsLausbub.World
{
    /// <summary>
    /// The MIDI pads of one world component: each id runs its action on the press (not the release), and all of them
    /// are unregistered together. Without MIDI (no binding manager injected) it does nothing.
    /// </summary>
    public sealed class WorldMidiActions
    {
        private readonly List<string> _ids = new();
        private MidiBindingManager _bindings;

        /// <summary>From the injected provider; call before <see cref="Add"/> (usually from Construct).</summary>
        public void Bind(IMidiBindingProvider midi)
        {
            _bindings = midi?.Bindings;
        }

        public void Add(string id, Action pressed)
        {
            if (_bindings == null) return;

            var state = new Param<bool>(false);
            state.Changed += value =>
            {
                if (value) pressed();
            };
            _bindings.RegisterOneShot(id, state);
            _ids.Add(id);
        }

        /// <summary>A pad that flips a setting, so the pad never disagrees with the toggle on the screen.</summary>
        public void AddToggle(string id, Func<bool> get, Action<bool> set) => Add(id, () => set(!get()));

        public void Clear()
        {
            if (_bindings != null)
            {
                foreach (var id in _ids)
                    _bindings.UnregisterAction(id);
            }

            _ids.Clear();
        }
    }
}
