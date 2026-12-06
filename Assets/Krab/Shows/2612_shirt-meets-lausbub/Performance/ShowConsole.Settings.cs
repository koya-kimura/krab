using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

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
            ("森", new[] { "Arbor Wind", "World.Arbor.Gust" })
        };

        private readonly List<(IShowSettings Target, VisualElement Content, Button Tab)> _settings = new();
        private VisualElement _settingsBody;
        private int _selectedSettings;
        private string _query = string.Empty;

        private void BuildSettings()
        {
            if (_settings.Count > 0) return;

            var targets = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).OfType<IShowSettings>()
                .OrderBy(target => target.SettingsTitle, StringComparer.Ordinal);
            foreach (var target in targets)
            {
                var index = _settings.Count;
                var tab = ConsoleUi.Button(target.SettingsTitle, () => SelectSettings(index), "kc-button--small");
                _ui.BeginOwner(target.SettingsTitle);
                _settings.Add((target, target.CreateSettings(_ui), tab));
            }
        }

        // Toggles and buttons sit together in a wrapping row under the group's faders.
        private VisualElement CreateLive()
        {
            BuildSettings();
            var root = ConsoleUi.Stack();
            foreach (var (group, keys) in LiveSettings)
            {
                var faders = new List<VisualElement>();
                var switches = new List<VisualElement>();
                foreach (var key in keys)
                {
                    if (!_ui.TryCreateLive(key, out var element)) continue;

                    (element is ToggleChip || element is Button ? switches : faders).Add(element);
                }

                if (faders.Count + switches.Count == 0) continue;

                root.Add(ConsoleUi.Section(group));
                foreach (var fader in faders) root.Add(fader);
                if (switches.Count > 0) root.Add(ConsoleUi.Wrap(switches.ToArray()));
            }

            return root;
        }

        // A search field over a list of components (left) and the chosen one's settings (right).
        private VisualElement CreateVault()
        {
            BuildSettings();
            var list = ConsoleUi.Stack(_settings.Select(entry => (VisualElement)entry.Tab).ToArray());
            list.style.width = 150f;
            list.style.flexShrink = 0f;
            list.style.marginRight = 8f;
            _settingsBody = new VisualElement();
            _settingsBody.style.flexGrow = 1f;
            var row = ConsoleUi.Row(list, _settingsBody);
            row.style.alignItems = Align.FlexStart;

            var saved = PlayerPrefs.GetString(SelectedSettingsKey, string.Empty);
            _selectedSettings = Mathf.Max(0, _settings.FindIndex(entry => entry.Target.SettingsTitle == saved));
            ShowSettings();
            return ConsoleUi.Stack(ConsoleUi.SearchField(Search, "検索（名前・コンポーネント）"), row);
        }

        private void SelectSettings(int index)
        {
            _selectedSettings = index;
            PlayerPrefs.SetString(SelectedSettingsKey, _settings[index].Target.SettingsTitle);
            ShowSettings();
        }

        private void Search(string query)
        {
            _query = (query ?? string.Empty).Trim().ToLowerInvariant();
            ShowSettings();
        }

        // Without a query: the chosen component. With one: every component that matches, matching rows only.
        private void ShowSettings()
        {
            if (_settingsBody == null || _settings.Count == 0) return;

            _settingsBody.Clear();
            var searching = _query.Length > 0;
            for (var index = 0; index < _settings.Count; index++)
            {
                var (target, content, tab) = _settings[index];
                var titleMatch = !searching || target.SettingsTitle.ToLowerInvariant().Contains(_query);
                var rowMatch = false;
                foreach (var row in content.Query(className: SettingsUi.RowClass).ToList())
                {
                    var match = titleMatch || (row.userData is string text && text.Contains(_query));
                    row.style.display = match ? DisplayStyle.Flex : DisplayStyle.None;
                    rowMatch |= match;
                }

                foreach (var fold in content.Query(className: SettingsUi.FoldBodyClass).ToList())
                    SettingsUi.SetFoldOpen(fold, searching);

                var shown = !searching || titleMatch || rowMatch;
                tab.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                ConsoleUi.SetOn(tab, !searching && index == _selectedSettings);
                if (searching && shown)
                {
                    _settingsBody.Add(ConsoleUi.Section(target.SettingsTitle));
                    _settingsBody.Add(content);
                }
            }

            if (!searching) _settingsBody.Add(_settings[Mathf.Clamp(_selectedSettings, 0, _settings.Count - 1)].Content);
        }
    }
}
