using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using UnityEngine;

namespace Krab.Common.Midi.Input
{
    // LEDs: the colors the bindings want each frame, and the APC mini mk2 messages that bring the device there.
    public sealed partial class MidiInputManager
    {
        private const float LedFlushInterval = 1f / 15f;
        private const int MaxPadMessagesPerFlush = 32;

        private readonly Color[] _desiredMpd218Colors = new Color[128];
        private readonly Color[] _sentPadColors = new Color[ApcMiniMk2.GridSize * ApcMiniMk2.GridSize];
        private readonly bool[] _sentTrackLeds = new bool[ApcMiniMk2.GridSize];
        private readonly Color[] _desiredPadColors = new Color[ApcMiniMk2.GridSize * ApcMiniMk2.GridSize];
        private readonly bool[] _desiredTrackLeds = new bool[ApcMiniMk2.GridSize];
        private ApcMiniMk2OutputAdapter _ledOutput;
        private Color _desiredShiftColor;
        private bool _refreshAllLeds = true;
        private float _nextLedFlushTime;

        public Color GetPadColor(int note)
        {
            return note >= ApcMiniMk2.PadFirst && note <= ApcMiniMk2.PadLast
                ? _desiredPadColors[note - ApcMiniMk2.PadFirst]
                : Color.black;
        }

        public bool GetTrackLed(int index)
        {
            return index >= 0 && index < _desiredTrackLeds.Length && _desiredTrackLeds[index];
        }

        public Color GetShiftColor()
        {
            return _desiredShiftColor;
        }

        Color IMpd218Surface.GetPadColor(int note)
        {
            return note >= 0 && note < _desiredMpd218Colors.Length ? _desiredMpd218Colors[note] : Color.black;
        }

        private void OnConnectionChanged(bool connected)
        {
            if (connected) _refreshAllLeds = true;
            Changed?.Invoke();
        }

        // Every LED dark; they are all sent again when the output is next enabled.
        private void TurnLedsOff()
        {
            if (!_output || !_output.IsConnected) return;

            _ledOutput.AllOff();
            _refreshAllLeds = true;
        }

        private void OnPageChanged(int page)
        {
            _refreshAllLeds = true;
        }

        private void OnBindingChanged(string paramId)
        {
            _refreshAllLeds = true;
        }

        private void UpdateDesiredLeds()
        {
            for (var i = 0; i < _desiredPadColors.Length; i++) _desiredPadColors[i] = Color.black;
            for (var i = 0; i < _desiredTrackLeds.Length; i++)
                _desiredTrackLeds[i] = FaderModes.IsAssignedModeActive(i);

            for (var i = 0; i < _desiredMpd218Colors.Length; i++) _desiredMpd218Colors[i] = Color.black;

            _desiredShiftColor = Color.black;
            foreach (var binding in Bindings.Bindings)
            {
                // The MPD218 LEDs are not driven; these colors only reach its simulator.
                if (binding.GetControl(MidiDeviceKind.Mpd218) is { Type: MidiMessageType.Note } mpd218 &&
                    mpd218.Number >= 0 && mpd218.Number < _desiredMpd218Colors.Length)
                    _desiredMpd218Colors[mpd218.Number] = Bindings.ResolveLedColor(binding);

                if (binding.GetControl(MidiDeviceKind.ApcMiniMk2) is not { Type: MidiMessageType.Note } control)
                    continue;

                if (control.Number == ApcMiniMk2.ShiftButton && control.Page == ApcMiniMk2.GlobalPage)
                {
                    _desiredShiftColor = Bindings.ResolveLedColor(binding);
                    continue;
                }

                if (control.Page != Adapter.CurrentPage) continue;
                if (control.Number >= ApcMiniMk2.PadFirst && control.Number <= ApcMiniMk2.PadLast)
                    _desiredPadColors[control.Number - ApcMiniMk2.PadFirst] = Bindings.ResolveLedColor(binding);
            }
        }

        private void FlushLeds()
        {
            if (!_output.IsConnected || Time.unscaledTime < _nextLedFlushTime) return;

            _nextLedFlushTime = Time.unscaledTime + LedFlushInterval;

            if (_refreshAllLeds)
            {
                // Clear the previous page before painting the selected page.
                _ledOutput.SetPadRange(ApcMiniMk2.PadFirst, ApcMiniMk2.PadLast, Color.black);
                for (var i = 0; i < _sentPadColors.Length; i++) _sentPadColors[i] = Color.black;
                for (var i = 0; i < ApcMiniMk2.GridSize; i++)
                {
                    _ledOutput.SetButton(ApcMiniMk2.TrackButtonFirst + i, false);
                    _ledOutput.SetButton(ApcMiniMk2.PageButtonFirst + i, i == Adapter.CurrentPage);
                    _sentTrackLeds[i] = false;
                }

                _refreshAllLeds = false;
            }

            var sent = 0;
            for (var i = 0; i < _desiredPadColors.Length && sent < MaxPadMessagesPerFlush; i++)
            {
                if (_sentPadColors[i] == _desiredPadColors[i]) continue;

                _ledOutput.SetPad(ApcMiniMk2.PadFirst + i, _desiredPadColors[i]);
                _sentPadColors[i] = _desiredPadColors[i];
                sent++;
            }

            for (var i = 0; i < _desiredTrackLeds.Length; i++)
            {
                if (_sentTrackLeds[i] == _desiredTrackLeds[i]) continue;

                _ledOutput.SetButton(ApcMiniMk2.TrackButtonFirst + i, _desiredTrackLeds[i]);
                _sentTrackLeds[i] = _desiredTrackLeds[i];
            }
        }
    }
}
