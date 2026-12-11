using System;
using Krab.Common.Views;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Midi.Devices.ApcMiniMk2
{
    /// <summary>
    /// An on-screen APC mini mk2. UI input uses the same adapter as the physical device,
    /// including the current page and MIDI Learn.
    /// </summary>
    [SettingsCategory("MIDI/Devices", 100)]
    public sealed class ApcMiniMk2Simulator : MonoBehaviour, ISettingsTarget
    {
        private const float ButtonWidth = 38f;
        private const float ButtonHeight = 34f;

        private static readonly Color OffPadColor = new(0.13f, 0.13f, 0.13f);
        private static readonly Color OffTrackColor = new(0.23f, 0.09f, 0.09f);
        private static readonly Color OffPageColor = new(0.08f, 0.2f, 0.1f);
        private static readonly Color RandomModeColor = new Color32(243, 141, 178, 255);

        private IApcMiniMk2Surface _surface;

        [Inject]
        public void Construct(IApcMiniMk2Surface surface)
        {
            _surface = surface;
        }

        public string SettingsTitle => "APC mini mk2 Simulator";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            if (_surface == null) return ui.Label("APC mini mk2 simulator: MIDI surface unavailable");

            var rows = new VisualElement[ApcMiniMk2.GridSize + 4];
            rows[0] = ui.Label(() => $"Page {_surface.Adapter.CurrentPage} / 7");
            for (var row = 0; row < ApcMiniMk2.GridSize; row++)
            {
                // The first row of notes (0–7) at the top, as the controller is seen.
                var y = row;
                var buttons = new VisualElement[ApcMiniMk2.GridSize + 1];
                for (var x = 0; x < ApcMiniMk2.GridSize; x++)
                {
                    var padNote = ApcMiniMk2.GetPadNote(x, y);
                    buttons[x] = CreateSurfaceButton(ui, $"{x},{y}", padNote,
                        () => _surface.GetPadColor(padNote), OffPadColor);
                }

                var page = row;
                buttons[ApcMiniMk2.GridSize] = CreateSurfaceButton(ui, $"P{page}",
                    ApcMiniMk2.PageButtonFirst + page,
                    () => _surface.Adapter.CurrentPage == page ? Color.green : OffPageColor,
                    OffPageColor);
                rows[row + 1] = SimulatorSurface.Line(buttons);
            }

            var bottomButtons = new VisualElement[ApcMiniMk2.GridSize + 1];
            for (var i = 0; i < ApcMiniMk2.GridSize; i++)
            {
                var track = i;
                bottomButtons[i] = CreateSurfaceButton(ui, $"T{i}", ApcMiniMk2.TrackButtonFirst + i,
                    () => GetTrackColor(track), OffTrackColor);
            }

            bottomButtons[ApcMiniMk2.GridSize] = CreateSurfaceButton(ui, "Shift", ApcMiniMk2.ShiftButton,
                _surface.GetShiftColor, OffPadColor);
            rows[ApcMiniMk2.GridSize + 1] = SimulatorSurface.Line(bottomButtons);

            var faders = new VisualElement[ApcMiniMk2.GridSize + 1];
            for (var i = 0; i < faders.Length; i++)
            {
                var index = i;
                faders[i] = CreateFader(ui, index);
            }

            rows[ApcMiniMk2.GridSize + 2] = SimulatorSurface.Line(faders);

            var modes = Enum.GetNames(typeof(FaderModeAssignment));
            var settings = new VisualElement[ApcMiniMk2.ChannelFaderCount + 2];
            settings[0] = ui.Label("Fader button assignments (saved by explicit Prefs Save)");
            for (var i = 0; i < ApcMiniMk2.ChannelFaderCount; i++)
            {
                var index = i;
                settings[i + 1] = ui.Choice($"Fader {i}", modes,
                    () => (int)_surface.FaderModes.GetAssignment(index),
                    value => _surface.FaderModes.SetAssignment(index, (FaderModeAssignment)value));
            }

            settings[settings.Length - 1] = ui.Label("Master fader: normal (fixed)");
            rows[ApcMiniMk2.GridSize + 3] = ui.Column(settings);

            return ui.Column(rows);
        }

        // Vertical like the physical fader, with its name and the value it sends.
        private VisualElement CreateFader(ISettingsUi ui, int index)
        {
            var slider = new Slider(0f, 1f, SliderDirection.Vertical)
            {
                style = { width = ButtonWidth, height = 130f }
            };
            slider.SetValueWithoutNotify(_surface.Adapter.GetRawFaderValue(index));
            slider.RegisterValueChangedCallback(change =>
                _surface.Adapter.OnControlChange(ApcMiniMk2.FaderCcFirst + index, change.newValue));
            ui.Every(slider, () => slider.SetValueWithoutNotify(_surface.Adapter.GetRawFaderValue(index)));
            var column = ui.Column(slider, ui.Label(index == ApcMiniMk2.GridSize ? "M" : $"F{index}"),
                ui.Label(() => Mathf.RoundToInt(_surface.Adapter.GetFaderValue(index) * 127f).ToString()));
            column.style.width = ButtonWidth;
            return column;
        }

        private Color GetTrackColor(int index)
        {
            if (!_surface.FaderModes.IsAssignedModeActive(index)) return OffTrackColor;

            return _surface.FaderModes.GetAssignment(index) == FaderModeAssignment.Random
                ? RandomModeColor
                : Color.red;
        }

        private Button CreateSurfaceButton(ISettingsUi ui, string label, int note, Func<Color> readColor,
            Color fallback) =>
            SimulatorSurface.Pad(ui, label, () =>
            {
                _surface.Adapter.OnNoteOn(note, 1f);
                _surface.Adapter.OnNoteOff(note);
            }, ButtonWidth, ButtonHeight, readColor, fallback);
    }
}
