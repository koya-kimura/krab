using Krab.Common.Midi.Core;

namespace Krab.Console.Midi
{
    // Two controls of one kind trade what is on them (pads, faders, knobs): dragged one onto the other in the MIDI
    // panels (MidiSwapDrag). A row of triggers moves whole, with its name and colors; an action keeps its own name
    // and LED color, which go with it.
    public sealed partial class ConsoleMidi
    {
        /// <summary>
        /// Puts what is on <paramref name="first"/> on <paramref name="second"/> and the other way round; false when
        /// they cannot trade (no MIDI, the same control, another device or kind).
        /// </summary>
        public bool SwapControls(MidiControl first, MidiControl second)
        {
            if (_bindings == null || first == second || first.Device != second.Device || first.Type != second.Type)
                return false;

            var firstRow = RowOn(first);
            var secondRow = RowOn(second);
            if (firstRow.Steps.Count == 0 && secondRow.Steps.Count == 0) return false;

            Clear(first);
            Clear(second);
            SetChain(second, firstRow);
            SetChain(first, secondRow);
            if (_console) _console.Log.Add("midi", $"{Describe(first)} ⇄ {Describe(second)}");
            return true;
        }

        // What is on the control as a row: a row of triggers as it is, one action as a row of one, else empty.
        private ChainRow RowOn(MidiControl control)
        {
            var chain = FindChain(control);
            if (chain != null) return chain.Copy();

            var action = Find(control);
            return action == null ? new ChainRow() : new ChainRow(action.Id, -1);
        }

        private void Clear(MidiControl control)
        {
            if (FindChain(control) != null)
            {
                RemoveChain(control);
                return;
            }

            var action = Find(control);
            if (action != null) _bindings.Unbind(action.Id, control.Device);
        }
    }
}
