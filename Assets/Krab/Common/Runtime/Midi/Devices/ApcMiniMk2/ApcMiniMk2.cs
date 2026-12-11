using System;
using Krab.Common.Midi.Core;

namespace Krab.Common.Midi.Devices.ApcMiniMk2
{
    /// <summary>APC mini mk2 input numbers used by the application.</summary>
    public static class ApcMiniMk2
    {
        public const string ProductName = "APC mini mk2";
        public const int GridSize = 8;
        public const int PageCount = 8;
        public const int GlobalPage = -1;
        public const int PadFirst = 0x00;
        public const int PadLast = 0x3f;
        public const int TrackButtonFirst = 0x64;
        public const int TrackButtonLast = 0x6b;
        public const int PageButtonFirst = 0x70;
        public const int PageButtonLast = 0x77;
        public const int ShiftButton = 0x7a;
        public const int FaderCcFirst = 0x30;
        public const int FaderCcLast = 0x38;
        public const int ChannelFaderCount = 8;
        public const int FaderCount = 9;
        public const int MasterFaderIndex = 8;

        public static bool IsProduct(string productName)
        {
            return !string.IsNullOrEmpty(productName) &&
                   productName.IndexOf(ProductName, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static int GetPadNote(int x, int y)
        {
            return PadFirst + y * GridSize + x;
        }

        /// <summary>
        /// Creates the logical key used by bindings. Page, x and y are all zero based;
        /// x grows left-to-right and y grows row by row from the first row of notes (0–7), shown at the top.
        /// </summary>
        public static MidiControl CreatePadControl(int page, int x, int y)
        {
            if (page < 0 || page >= PageCount) throw new ArgumentOutOfRangeException(nameof(page));
            if (x < 0 || x >= GridSize) throw new ArgumentOutOfRangeException(nameof(x));
            if (y < 0 || y >= GridSize) throw new ArgumentOutOfRangeException(nameof(y));

            return new MidiControl(MidiMessageType.Note, page, GetPadNote(x, y));
        }

        /// <summary>
        /// The logical key of a fader. Faders are bound once, not per page (unlike the pads), so the page
        /// argument is ignored and the key is global; it stays in the signature for the callers that have a
        /// page at hand.
        /// </summary>
        public static MidiControl CreateFaderControl(int page, int index)
        {
            ValidateFaderIndex(index);

            return new MidiControl(MidiMessageType.ControlChange, GlobalPage, FaderCcFirst + index);
        }

        /// <summary>
        /// The control as bindings know it now: a fader saved on a page (before the faders were shared by every page)
        /// is the fader of every page.
        /// </summary>
        public static MidiControl Normalize(MidiControl control) =>
            control.Type == MidiMessageType.ControlChange && control.Number >= FaderCcFirst &&
            control.Number <= FaderCcLast && control.Page != GlobalPage
                ? new MidiControl(MidiMessageType.ControlChange, GlobalPage, control.Number, control.Device)
                : control;

        /// <summary>A control's place on the device, for people: pads are counted from 1, from the top left.</summary>
        public static string Describe(MidiControl control)
        {
            var page = control.Page + 1;
            if (control.Type == MidiMessageType.Note)
            {
                if (TryGetPadPosition(control.Number, out var x, out var y))
                    return $"P{page} Pad {y * GridSize + x + 1}";
                if (control.Number >= TrackButtonFirst && control.Number <= TrackButtonLast)
                    return $"P{page} Track {control.Number - TrackButtonFirst + 1}";
                if (control.Number == ShiftButton)
                    return control.Page == GlobalPage ? "Shift" : $"P{page} Shift";
            }
            else if (control.Type == MidiMessageType.ControlChange &&
                     control.Number >= FaderCcFirst && control.Number <= FaderCcLast)
            {
                var index = control.Number - FaderCcFirst;
                // Faders are not per page, so no page in their name.
                return index == MasterFaderIndex ? "Master" : $"Fader {index + 1}";
            }

            return $"P{page} {control.Type} {control.Number}";
        }

        public static bool TryGetPadPosition(int note, out int x, out int y)
        {
            if (note < PadFirst || note > PadLast)
            {
                x = -1;
                y = -1;
                return false;
            }

            var index = note - PadFirst;
            x = index % GridSize;
            y = index / GridSize;
            return true;
        }

        public static void ValidateFaderIndex(int index)
        {
            if (index < 0 || index >= FaderCount) throw new ArgumentOutOfRangeException(nameof(index));
        }

        public static void ValidateChannelFaderIndex(int index)
        {
            if (index < 0 || index >= ChannelFaderCount) throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}
