using PrefsGUI;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    /// <summary>
    /// The lights' master switch, apart from the presets: while off, neither the spotlights nor the beams show;
    /// while on, each shows as its own switch (which the presets set) says.
    /// </summary>
    public static class WorldLightsSwitch
    {
        private static PrefsBool _on;

        public static bool IsOn
        {
            get => On.Get();
            set => On.Set(value);
        }

        private static PrefsBool On => _on ??= new PrefsBool("World Lights On", true);
    }
}
