using System;
using Krab.Common.Midi.Output;
using UnityEngine;

namespace Krab.Common.Midi.Devices.ApcMiniMk2
{
    /// <summary>APC mini mk2 LED protocol. Logical pages never become hardware MIDI channels.</summary>
    public sealed class ApcMiniMk2OutputAdapter
    {
        private readonly IMidiOutput _output;

        public ApcMiniMk2OutputAdapter(IMidiOutput output)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
        }

        public void SetPad(int note, Color color)
        {
            if (note < ApcMiniMk2.PadFirst || note > ApcMiniMk2.PadLast) return;

            SetPadRange(note, note, color);
        }

        // Note On per pad: the channel sets the brightness (channel 6 is 100%), the velocity the palette color.
        public void SetPadRange(int firstNote, int lastNote, Color color)
        {
            if (firstNote < ApcMiniMk2.PadFirst || lastNote > ApcMiniMk2.PadLast || firstNote > lastNote) return;

            var (channel, velocity) = ApcMiniMk2LedPalette.ToNote(color);
            for (var note = firstNote; note <= lastNote; note++) _output.SendNoteOn(note, velocity, channel);
        }

        public void SetButton(int note, bool lit)
        {
            var isTrack = note >= ApcMiniMk2.TrackButtonFirst && note <= ApcMiniMk2.TrackButtonLast;
            var isPage = note >= ApcMiniMk2.PageButtonFirst && note <= ApcMiniMk2.PageButtonLast;
            if (!isTrack && !isPage) return;

            _output.SendNoteOn(note, lit ? 1 : 0);
        }
    }
}
