using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using UnityEngine.UIElements;

namespace Krab.Labs.Storefront
{
    // Settings page and the 16 pad actions. Pads of MPD218 bank A are assigned on first run; Learn overrides them.
    public sealed partial class StorefrontLayer
    {
        private const string MidiPrefix = "Labs.Storefront.";

        private readonly Param<bool> _paused = new(false);
        private readonly Param<bool> _fast = new(false);
        private readonly Param<bool> _reverse = new(false);
        private readonly Param<bool> _zoomHeld = new(false);
        private readonly Param<bool> _sale = new(false);
        private readonly List<string> _midiActionIds = new();

        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        // Pad number (1 = bottom-left of bank A), name, and what it does.
        private IEnumerable<(int Pad, string Name, string Label, Action<Param<bool>, string> Register)> PadActions()
        {
            yield return (1, "Pause", "Pause scroll", Toggle(_paused));
            yield return (2, "Fast", "Fast (hold)", Momentary(_fast));
            yield return (3, "Reverse", "Reverse (hold)", Momentary(_reverse));
            yield return (4, "Jump", "Jump a row", Press(JumpRow));
            yield return (5, "Columns", "Columns", Press(NextColumns));
            yield return (6, "Theme", "Theme", Press(NextTheme));
            yield return (7, "Shuffle", "Shuffle", Press(Shuffle));
            yield return (8, "Category", "Category", Press(NextCategory));
            yield return (9, "Sale", "Sale", Toggle(_sale));
            yield return (10, "Cart", "Add to cart", Press(AddToCart));
            yield return (11, "Zoom", "Product page (hold)", Momentary(_zoomHeld));
            yield return (12, "SoldOut", "Sold out", Press(SoldOut));
            for (var i = 0; i < StorefrontMotion.Count; i++)
            {
                var kind = i;
                yield return (13 + i, $"Motion.{i + 1}", $"Motion {i + 1}", Press(() => TriggerMotion(kind)));
            }
        }

        public string SettingsTitle => "Storefront";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            var pads = PadActions().ToList();
            return ui.Column(
                ui.Label(() => $"{_status} · {_products.Count} products · {CategoryLabel()} · " +
                               $"{StorefrontTheme.Get(_theme.Get()).Name}"),
                ui.Text(_libraryName, "Library (restart)"),
                ui.Slider(_beatsPerRow, "Beats Per Row", 0.25f, 16f),
                ui.Slider(_clipFramesPerBeat, "Clip Frames Per Beat", 0f, 16f),
                ui.Slider(_motionEvery, "Motion Card Every", 2, 20),
                ui.Button("Rebuild Products", Rebuild),
                ui.Label("MPD218 bank A: 1 is bottom-left, 16 is top-right"),
                ui.Column(Enumerable.Range(0, 4).Reverse().Select(row => ui.Row(
                    pads.Skip(row * 4).Take(4).Select(pad => PadElement(ui, pad.Pad, pad.Name, pad.Label)).ToArray()))
                    .ToArray()));
        }

        private VisualElement PadElement(ISettingsUi ui, int pad, string name, string label)
        {
            var midi = _midiUi == null ? ui.Space() : _midiUi.CreateButton(ui, MidiPrefix + name, $"{pad} {label}");
            var column = ui.Column(ui.Label($"{pad}. {label}"), midi);
            column.style.width = 220f;
            return column;
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var (pad, name, _, register) in PadActions())
            {
                var id = MidiPrefix + name;
                register(new Param<bool>(false), id);
                _midiActionIds.Add(id);
                if (_midiBindings.GetControl(id, MidiDeviceKind.Mpd218) == null)
                    _midiBindings.Bind(id, Mpd218.CreateNoteControl(Mpd218.GetPadNote(0, pad - 1)));
            }
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }

        private Action<Param<bool>, string> Press(Action onPress)
        {
            return (pressed, id) =>
            {
                pressed.Changed += value =>
                {
                    if (value) onPress();
                };
                _midiBindings.RegisterOneShot(id, pressed);
            };
        }

        // A press flips the value, so the pad never disagrees with what is on screen.
        private Action<Param<bool>, string> Toggle(Param<bool> target) =>
            Press(() => target.SetValue(!target.Value));

        private Action<Param<bool>, string> Momentary(Param<bool> target)
        {
            return (_, id) => _midiBindings.RegisterMomentary(id, target);
        }
    }
}
