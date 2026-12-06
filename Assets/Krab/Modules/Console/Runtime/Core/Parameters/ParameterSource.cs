namespace Krab.Console.Core.Parameters
{
    /// <summary>Who changed a parameter, so listeners can log it or avoid echoing MIDI back to the device.</summary>
    public enum ParameterSource
    {
        Code,
        Ui,
        Midi,
    }
}
