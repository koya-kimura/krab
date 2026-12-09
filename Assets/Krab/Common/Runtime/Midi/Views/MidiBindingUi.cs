using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Midi.Views
{
    /// <summary>
    /// MIDI buttons beside parameters; each opens the parameter's MIDI settings below it, and only one is open at a time.
    /// </summary>
    public sealed class MidiBindingUi : MonoBehaviour, IMidiBindingUi
    {
        private const float ButtonWidth = 64f;

        private MidiBindingManager _bindings;
        private VisualElement _openDetails;

        [Inject]
        public void Construct(IMidiBindingProvider midi)
        {
            _bindings = midi.Bindings;
        }

        public VisualElement CreateButton(ISettingsUi ui, string paramId, string displayName)
        {
            var title = ui.Label($"MIDI: {(string.IsNullOrEmpty(displayName) ? paramId : displayName)}");
            var details = ui.Column(title,
                ui.Dynamic(() => _bindings.GetBinding(paramId), () => CreateContents(ui, paramId)));
            details.style.display = DisplayStyle.None;
            var button = ui.Button("MIDI", () => SetOpen(details, details.style.display == DisplayStyle.None));
            button.style.width = ButtonWidth;
            ui.Every(button, () =>
            {
                var binding = _bindings.GetBinding(paramId);
                button.text = binding?.HasControl == true ? "MIDI ●" : "MIDI";
                button.SetEnabled(binding != null);
                if (binding == null && details.style.display == DisplayStyle.Flex) SetOpen(details, false);
            });
            return ui.Column(button, details);
        }

        private void SetOpen(VisualElement details, bool open)
        {
            if (open && _openDetails != null && _openDetails != details) _openDetails.style.display = DisplayStyle.None;
            details.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            _openDetails = open ? details : _openDetails == details ? null : _openDetails;
        }

        private VisualElement CreateContents(ISettingsUi ui, string paramId)
        {
            var binding = _bindings.GetBinding(paramId);
            if (binding == null) return ui.Label("This parameter is no longer registered.");

            var cancel = ui.Button("Cancel", _bindings.CancelLearn);
            ui.Every(cancel, () => cancel.SetEnabled(_bindings.LearningParamId == paramId));
            return ui.Column(
                ui.Label($"Action: {binding.Action.DisplayName}"),
                CreateControlRow(ui, paramId, "APC mini mk2", MidiDeviceKind.ApcMiniMk2),
                CreateControlRow(ui, paramId, "MPD218", MidiDeviceKind.Mpd218),
                ui.Label(() => _bindings.LearningParamId == paramId
                    ? "Learning: press a control on a device or simulator"
                    : ""),
                ui.Row(ui.Button("Learn", () => _bindings.Learn(paramId)), cancel),
                ui.Dynamic(() => SupportsLedColor(binding), () => SupportsLedColor(binding)
                    ? ui.Plain(binding.LedColor, "Pad LED color")
                    : ui.Label("LED color is available for pads and the simulated Shift button.")),
                ui.Button("Save", Prefs.Save));
        }

        private VisualElement CreateControlRow(ISettingsUi ui, string paramId, string deviceName, MidiDeviceKind device)
        {
            return ui.Row(
                ui.Label(() => $"{deviceName}: {DescribeControl(_bindings.GetControl(paramId, device))}"),
                ui.Button("Clear", () => _bindings.Unbind(paramId, device)));
        }

        private static bool SupportsLedColor(MidiBinding binding)
        {
            if (!binding.HasControl) return true;

            if (binding.GetControl(MidiDeviceKind.Mpd218) is { Type: MidiMessageType.Note }) return true;

            return binding.GetControl(MidiDeviceKind.ApcMiniMk2) is { Type: MidiMessageType.Note } apc &&
                   (ApcMiniMk2.TryGetPadPosition(apc.Number, out _, out _) || apc.Number == ApcMiniMk2.ShiftButton);
        }

        private static string DescribeControl(MidiControl? control)
        {
            if (!control.HasValue) return "Unassigned";

            var value = control.Value;
            if (value.Device == MidiDeviceKind.Mpd218) return Mpd218.Describe(value);

            if (value.Type == MidiMessageType.Note)
            {
                if (ApcMiniMk2.TryGetPadPosition(value.Number, out var x, out var y))
                    return $"Pad ({value.Page}, {x}, {y})";
                if (value.Number >= ApcMiniMk2.TrackButtonFirst && value.Number <= ApcMiniMk2.TrackButtonLast)
                    return $"Track {value.Number - ApcMiniMk2.TrackButtonFirst} / page {value.Page}";
                if (value.Number == ApcMiniMk2.ShiftButton)
                    return value.Page == ApcMiniMk2.GlobalPage ? "Shift (global)" : $"Shift / page {value.Page}";
            }
            else if (value.Type == MidiMessageType.ControlChange &&
                     value.Number >= ApcMiniMk2.FaderCcFirst && value.Number <= ApcMiniMk2.FaderCcLast)
            {
                var index = value.Number - ApcMiniMk2.FaderCcFirst;
                return index == ApcMiniMk2.GridSize
                    ? $"Master fader / page {value.Page}"
                    : $"Fader {index} / page {value.Page}";
            }

            return $"{value.Type} / page {value.Page} / number {value.Number}";
        }
    }
}
