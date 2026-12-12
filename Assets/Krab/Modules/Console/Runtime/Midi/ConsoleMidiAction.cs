using System;
using Krab.Common.Midi.Core;
using Krab.Console.Core.Parameters;
using UnityEngine;

namespace Krab.Console.Midi
{
    /// <summary>One thing the MPD218 can drive: a pad trigger (Press) or a knob (Parameter).</summary>
    public sealed class ConsoleMidiAction
    {
        internal ConsoleMidiAction(string id, string defaultLabel, Color color, Action press, ConsoleParameter parameter,
            MidiControl? defaultControl, bool external = false)
        {
            IsExternal = external;
            Id = id;
            DefaultLabel = defaultLabel ?? string.Empty;
            Label = DefaultLabel;
            Color = color;
            Press = press;
            Parameter = parameter;
            DefaultControl = defaultControl;
        }

        /// <summary>The binding id in MidiBindingManager, prefixed by ConsoleMidi.</summary>
        public string Id { get; }

        public string DefaultLabel { get; }

        /// <summary>The text on the pad or knob; renamed with ConsoleMidi.SetLabel.</summary>
        public string Label { get; internal set; }

        public Color Color { get; }
        public ConsoleParameter Parameter { get; }
        public MidiControl? DefaultControl { get; }
        public bool IsTrigger => Parameter == null;

        /// <summary>True when the binding was registered on Common's MIDI by its owner; the console only shows it.</summary>
        public bool IsExternal { get; }

        /// <summary>True for a pad that plays a row of triggers in turn (ConsoleMidi.AppendToChain); named by them.</summary>
        public bool IsChain { get; internal set; }

        internal Action Press { get; }
    }
}
