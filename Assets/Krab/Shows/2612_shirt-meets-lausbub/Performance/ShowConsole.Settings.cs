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
            ("切り抜き", new[]
            {
                "Arbor Collage", "Arbor Fill", "World.Arbor.Shutter", "World.Arbor.Collage Clear",
                "Arbor Cutout Allow Edge", "Arbor Cutout Animals", "Arbor Cutout Sea Life", "Arbor Cutout Cars",
                "Arbor Cutout Buckets", "Arbor Cutout Buildings", "Arbor Cutout Trees"
            }),
            ("森", new[] { "Arbor Wind", "World.Arbor.Gust" }),
            // A cut-out on a plain color, the text in front: the paper (the Fill's color) on all or half of the
            // screen, one cut-out large (Feature) or many scattered, and the layers that stay over it.
            ("見せ方", new[]
            {
                "World.Arbor.Backdrop", "Arbor Collage Paper Area", "Arbor Collage Feature",
                "Arbor Collage Feature Place", "Arbor Fill Color Index", "World.Arbor.Fill Color"
            }),
            ("加工", new[]
            {
                "Arbor Collage Mono", "Arbor Collage Posterize", "Arbor Collage Posterize Levels",
                "Arbor Collage Contrast", "Arbor Collage Tint"
            }),
            ("レイヤー", new[]
            {
                "Layers Type Layout Visible", "Layers Shape Synth Visible", "Layers Image Layer Visible",
                "Layers World Visible"
            }),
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
