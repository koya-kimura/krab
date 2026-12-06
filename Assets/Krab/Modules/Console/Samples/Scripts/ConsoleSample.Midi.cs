using System;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Console.Unity;
using UnityEngine;

namespace Krab.Console.Samples
{
    public sealed partial class ConsoleSample
    {
        // Placeholder assignments mirroring the HTML mock. Pad 1 (index 0) is bottom-left, as on the MPD218.
        private void RegisterMidi()
        {
            for (var index = 0; index < Worlds.Length; index++)
            {
                var world = index;
                Pad(0, index, $"World.{index}", $"{Worlds[index].Name}へ", Worlds[index].Accent, () => SetWorld(world, "midi"));
            }

            for (var index = 0; index < 4; index++)
            {
                var shot = index;
                Pad(0, 4 + index, $"Move.{index}", $"{Shots[index]} 移る", ConsolePalette.Blue, () => SetShot(shot, false, "midi"));
                Pad(0, 8 + index, $"Cut.{index}", $"{Shots[index]} カット", ConsolePalette.Cyan, () => SetShot(shot, true, "midi"));
            }

            Pad(0, 12, "Move.4", $"{Shots[4]} 移る", ConsolePalette.Blue, () => SetShot(4, false, "midi"));
            Pad(0, 13, "Matte.Next", "Cutout 切替", ConsolePalette.Purple, CycleMatte);
            Pad(0, 14, "Fill.Flash", "Fill フラッシュ", ConsolePalette.Yellow, () => Log("midi", "fill flash"));
            Pad(0, 15, "Blackout", "Blackout", ConsolePalette.Red, () => ToggleBlackout("midi"));

            for (var index = 0; index < 4; index++)
            {
                var fill = index;
                Pad(1, index, $"Fill.{index}", $"Fill {index + 1}", Fills[index], () => _swatches?.SetSelectedWithoutNotify(fill));
            }

            for (var index = 0; index < Ids.Length; index++)
            {
                var id = index;
                Pad(1, 4 + index, $"Id.{index}", $"ID {Ids[index].Name}", Ids[index].Color, () => ToggleId(id));
            }

            Pad(1, 15, "White", "White", Color.white, () => Log("midi", "white flash"));

            // On screen but not on a pad yet: right-click a pad, Learn, then click the button to put them there.
            _midi.RegisterTrigger("Tap", "TAP", ConsolePalette.Yellow, Tap);
            _midi.RegisterTrigger("Timer", "SHOW ▶ / ❚❚", ConsolePalette.Teal, ToggleTimer);
            _midi.RegisterTrigger("Panic", "全消し", ConsolePalette.Orange, Panic);

            // Knob bank 1 plays the show; bank 2 holds the slower settings.
            var knobs = new[] { _zoom, _fNumber, _blendSeconds, _handheld, _fill, _master, _feather, _joinBeats };
            for (var index = 0; index < knobs.Length; index++)
            {
                _midi.RegisterParameter(knobs[index], Mpd218.GetKnobCc(index / Mpd218.KnobsPerBank, index % Mpd218.KnobsPerBank));
            }
        }

        private void Pad(int bank, int index, string id, string label, Color color, Action press)
        {
            _midi.RegisterTrigger(id, label, color, press, Mpd218.GetPadNote(bank, index));
        }

        private void CycleMatte()
        {
            var modes = new[] { "Cutout", "SplitMatte", "Join" };
            var current = Array.IndexOf(modes, _matteControl?.Value ?? "Cutout");
            SetMatte(modes[(current + 1) % modes.Length], "midi");
        }

        private void ToggleId(int index)
        {
            if (index < _idChips.Count) _idChips[index].Value = !_idChips[index].Value;
        }
    }
}
