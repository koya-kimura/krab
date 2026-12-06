using System;
using Krab.Console.Unity;
using UnityEngine;

namespace Krab.Console.Samples
{
    public sealed partial class ConsoleSample
    {
        private void AssignPads()
        {
            if (_pads == null) return;

            for (var index = 0; index < _pads.Count; index++)
            {
                var (label, color, _) = PadAssignment(_bank, index);
                _pads[index].SetAssignment(label, color, BankFirstNote[_bank] + index);
            }
        }

        private void HitPad(int index, string source)
        {
            var (label, _, action) = PadAssignment(_bank, index);
            _pads?[index].Flash();
            Log(source == "ui" ? "midi" : source, $"NoteOn n{BankFirstNote[_bank] + index} → {(string.IsNullOrEmpty(label) ? "—" : label)}");
            action?.Invoke();
        }

        // Pad 1 is bottom-left, as on the MPD218. Placeholder assignments mirroring the HTML mock.
        private (string Label, Color? Color, Action Action) PadAssignment(string bank, int index)
        {
            return bank switch
            {
                "A" => index switch
                {
                    < 4 => ($"{Worlds[index].Name}へ", Worlds[index].Accent, () => SetWorld(index, "midi")),
                    < 8 => ($"{Shots[index - 4]} 移る", ConsolePalette.Blue, () => SetShot(index - 4, false, "midi")),
                    < 12 => ($"{Shots[index - 8]} カット", ConsolePalette.Cyan, () => SetShot(index - 8, true, "midi")),
                    12 => ("Orbit 移る", ConsolePalette.Blue, () => SetShot(4, false, "midi")),
                    13 => ("Cutout 切替", ConsolePalette.Purple, CycleMatte),
                    14 => ("Fill フラッシュ", ConsolePalette.Yellow, null),
                    _ => ("Blackout", ConsolePalette.Red, () => ToggleBlackout("midi")),
                },
                "B" => index switch
                {
                    < 4 => ($"Fill {index + 1}", Fills[index], () => _swatches?.SetSelectedWithoutNotify(index)),
                    < 12 => ($"ID {Ids[index - 4].Name}", Ids[index - 4].Color, () => ToggleId(index - 4)),
                    15 => ("White", Color.white, null),
                    _ => (null, null, null),
                },
                _ => (null, null, null),
            };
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
