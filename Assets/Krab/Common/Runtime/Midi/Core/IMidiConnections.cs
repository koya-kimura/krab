using System;

namespace Krab.Common.Midi.Core
{
    /// <summary>Which controllers are plugged in now. Raised again as they are unplugged and plugged back.</summary>
    public interface IMidiConnections
    {
        /// <summary>The device's MIDI input is subscribed (it is plugged in and recognized).</summary>
        bool IsInputConnected(MidiDeviceKind device);

        /// <summary>The output port the APC mini mk2 LEDs are sent to is open.</summary>
        bool IsOutputConnected { get; }

        /// <summary>The open output port's name, or null.</summary>
        string OutputPortName { get; }

        /// <summary>Raised on the main thread when an input or the output connects or disconnects.</summary>
        event Action Changed;
    }
}
