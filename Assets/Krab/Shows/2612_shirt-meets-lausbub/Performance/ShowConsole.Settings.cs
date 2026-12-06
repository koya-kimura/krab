using Krab.Console.Prefs;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // Live: the few settings worth touching or binding during the show. 保管庫: every setting, searchable.
    public sealed partial class ShowConsole
    {
        private const string SelectedSettingsKey = "Krab.Shows.2612.Console.Settings";

        // PrefsGUI keys (without the "World." prefix) or MIDI ids of buttons, by group. Add or remove freely.
        private static readonly (string Group, string[] Keys)[] LiveSettings =
        {
            ("世界", new[] { "World Zone Fade Beats", "World Zone Whiteout" }),
            ("空気", new[] { "Arbor Fog Density", "Arbor Ambient", "Arbor Key Light" }),
            ("カメラ", new[] { "Arbor Camera Zoom", "Arbor Camera Noise" }),
            ("効果", new[]
            {
                "Arbor Grade", "Arbor Dust", "Arbor Rays", "Arbor Focus", "Arbor Post Mosaic",
                "Arbor Post Posterize", "Arbor Post Edge"
            }),
            ("切り抜き", new[] { "Arbor Collage", "Arbor Fill", "World.Arbor.Shutter", "World.Arbor.Collage Clear" }),
            ("森", new[] { "Arbor Wind", "World.Arbor.Gust" }),
            ("フレームレート", new[] { "Show Frame Rate Fixed", "Show Frame Rate" })
        };

        private ConsoleSettingsPanels _settings;

        private void RegisterSettings()
        {
            _settings = new ConsoleSettingsPanels(_ui, LiveSettings, SelectedSettingsKey);
            _settings.Register(_console);
        }

        private void BuildSettings() => _settings?.Build();
    }
}
