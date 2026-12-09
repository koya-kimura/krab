using Krab.Common.Views;
using UnityEngine.UIElements;

namespace Krab.Common.Midi.Views
{
    /// <summary>Creates a MIDI button beside a parameter that opens its MIDI settings (learn, clear, LED color).</summary>
    public interface IMidiBindingUi
    {
        VisualElement CreateButton(ISettingsUi ui, string paramId, string displayName);
    }
}
