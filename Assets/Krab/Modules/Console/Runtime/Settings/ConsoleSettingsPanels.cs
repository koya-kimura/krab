using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Settings
{
    /// <summary>
    /// The settings of a scene on the console: "settings" (保管庫) lists the <see cref="ISettingsTarget"/>s it is given
    /// (active ones) with a search field, plus "その他" for PrefsGUI settings no component shows; "live" shows a chosen few
    /// again (by PrefsGUI key or MIDI id), sharing values with the 保管庫. Build runs once, so MIDI pads and learned
    /// knobs of every setting work before a panel is opened.
    /// </summary>
    public sealed class ConsoleSettingsPanels
    {
        public const string VaultId = "settings";
        public const string LiveId = "live";

        private const string OtherTitle = "その他";
        private const string UnlistedGroup = "ほか";

        private readonly ConsoleSettingsUi _ui;
        private readonly IEnumerable<ISettingsTarget> _targets;
        private readonly IReadOnlyList<(string Group, string[] Keys)> _live;
        private readonly string _selectionKey;
        private readonly List<Entry> _entries = new();
        private readonly List<(string Title, string Group, string Name)> _directory = new();
        private VisualElement _body;
        private Label _heading;
        private TextField _search;
        private int _selected;
        private string _query = string.Empty;

        /// <param name="live">
        /// Groups of PrefsGUI keys (with or without the scene prefix) or button MIDI ids, each optionally followed by
        /// "|" and the name to show ("Layers Type Layout Visible|文字"). Empty: no Live panel (see <see cref="CreateLive"/>).
        /// </param>
        /// <param name="targets">The components to show, e.g. the <c>IEnumerable&lt;ISettingsTarget&gt;</c> the scene
        /// container injects.</param>
        /// <param name="selectionKey">ConsoleStore key remembering the chosen component.</param>
        public ConsoleSettingsPanels(ConsoleSettingsUi ui, IEnumerable<ISettingsTarget> targets,
            IReadOnlyList<(string Group, string[] Keys)> live, string selectionKey)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _targets = targets ?? Array.Empty<ISettingsTarget>();
            _live = live ?? Array.Empty<(string, string[])>();
            _selectionKey = selectionKey;
        }

        /// <summary>
        /// How the 保管庫 lists the components: by group, in this order, each under a name of its own (a component's
        /// <see cref="ISettingsTarget.SettingsTitle"/> as the key). Components not listed come last, under their title.
        /// </summary>
        public void SetDirectory(IEnumerable<(string Title, string Group, string Name)> directory)
        {
            _directory.Clear();
            if (directory != null) _directory.AddRange(directory);
        }

        public void Register(ConsoleRoot console)
        {
            if (_live.Count > 0) console.Register(new ConsolePanel(LiveId, "Live", () => CreateLive(_live), "◇"));
            console.Register(new ConsolePanel(VaultId, "保管庫", CreateVault, "≡"));
        }

        /// <summary>Builds every component's settings (once). Call from Start, after all Awakes.</summary>
        public void Build()
        {
            if (_entries.Count > 0) return;

            foreach (var target in SceneTargets.Active(_targets)
                         .OrderBy(target => Order(target.SettingsTitle))
                         .ThenBy(target => target.SettingsTitle, StringComparer.Ordinal))
            {
                _ui.BeginOwner(target.SettingsTitle);
                AddEntry(target.SettingsTitle, target.CreateSettings(_ui));
            }

            AddOthers();
        }

        // PrefsGUI settings shown by no component (Common's output, layer order...), by first word; each named
        // without that word ("Layers Type Layout Visible" shows as "Type Layout Visible" under "Layers").
        private void AddOthers()
        {
            var others = PrefsParam.all.Where(prefs => !_ui.IsClaimed(prefs.key))
                .OrderBy(prefs => prefs.key, StringComparer.Ordinal).ToList();
            if (others.Count == 0) return;

            _ui.BeginOwner(OtherTitle);
            var content = _ui.Column();
            foreach (var group in others.GroupBy(prefs => prefs.key.Split(' ', '.')[0]))
            {
                content.Add(_ui.Section(group.Key));
                foreach (var prefs in group) content.Add(_ui.Plain(prefs, WithoutFirstWord(prefs.key)));
            }

            AddEntry(OtherTitle, content);
        }

        private static string WithoutFirstWord(string key)
        {
            var space = key.IndexOfAny(new[] { ' ', '.' });
            return space > 0 && space < key.Length - 1 ? key[(space + 1)..] : key;
        }

        private void AddEntry(string title, VisualElement content)
        {
            var index = _entries.Count;
            var (group, name) = Listed(title);
            var tab = ConsoleUi.Button(name, () => Select(index), "kc-button--small");
            tab.tooltip = title;
            tab.style.unityTextAlign = TextAnchor.MiddleLeft;
            _entries.Add(new Entry(title, group, name, content, tab));
        }

        private int Order(string title)
        {
            var index = _directory.FindIndex(item => item.Title == title);
            return index < 0 ? int.MaxValue : index;
        }

        private (string Group, string Name) Listed(string title)
        {
            var index = _directory.FindIndex(item => item.Title == title);
            return index < 0 ? (UnlistedGroup, title) : (_directory[index].Group, _directory[index].Name);
        }

        /// <summary>
        /// Settings already built, shown again by group (for a panel of one's own), each group folding under its
        /// name: toggles and buttons in a wrapping row first, then faders and choices. Keys as for the Live panel; unknown ones are skipped.
        /// </summary>
        public VisualElement CreateLive(IReadOnlyList<(string Group, string[] Keys)> groups)
        {
            Build();
            var root = ConsoleUi.Stack();
            foreach (var (group, keys) in groups)
            {
                var faders = new List<VisualElement>();
                var switches = new List<VisualElement>();
                foreach (var entry in keys)
                {
                    var bar = entry.IndexOf('|');
                    var key = bar < 0 ? entry : entry[..bar];
                    if (!_ui.TryCreateLive(key, out var element)) continue;

                    if (bar >= 0) Rename(element, entry[(bar + 1)..]);
                    // Live names are short: the narrow label column leaves the fader room.
                    element.AddToClassList("kc-field--live");
                    (element is ToggleChip or Button ? switches : faders).Add(element);
                }

                if (faders.Count + switches.Count == 0) continue;

                // Switches first (an effect's on and off over its settings), then the faders and choices.
                var body = new List<VisualElement>();
                if (switches.Count > 0) body.Add(ConsoleUi.Wrap(switches.ToArray()));
                body.AddRange(faders);
                if (string.IsNullOrEmpty(group))
                    foreach (var element in body) root.Add(element);
                else
                    root.Add(ConsoleUi.Fold(group, group + "|" + keys[0], body.ToArray()));
            }

            return root;
        }

        // A button's text, else the first label (a field's, a choice's or a toggle's name).
        private static void Rename(VisualElement element, string name)
        {
            if (element is Button button)
            {
                button.text = name;
                return;
            }

            var label = element.Q<Label>();
            if (label == null) return;

            label.text = name;
            label.tooltip = name;
        }

        // A search field over the list of components by group (left) and the chosen one's settings (right), under
        // its name.
        private VisualElement CreateVault()
        {
            Build();
            var list = ConsoleUi.Stack();
            string lastGroup = null;
            foreach (var entry in _entries)
            {
                if (entry.Group != lastGroup)
                {
                    var section = ConsoleUi.Label(entry.Group, "kc-dim", "kc-small");
                    section.style.marginTop = lastGroup == null ? 0f : 8f;
                    list.Add(section);
                    lastGroup = entry.Group;
                }

                entry.Tab.style.marginLeft = 0f;
                list.Add(entry.Tab);
            }

            list.style.width = 170f;
            list.style.flexShrink = 0f;
            list.style.marginRight = 8f;
            _heading = ConsoleUi.Label(string.Empty);
            _heading.style.color = ConsolePalette.Accent;
            _heading.style.marginBottom = 6f;
            _body = new VisualElement();
            _body.style.flexGrow = 1f;
            var right = ConsoleUi.Stack(_heading, _body);
            right.style.flexGrow = 1f;
            var row = ConsoleUi.Row(list, right);
            row.style.alignItems = Align.FlexStart;

            var saved = string.IsNullOrEmpty(_selectionKey) ? string.Empty : ConsoleStore.GetString(_selectionKey, "");
            _selected = Mathf.Max(0, _entries.FindIndex(entry => entry.Title == saved));
            Show();
            var search = ConsoleUi.SearchField(Search, "検索（設定の名前・部品の名前）");
            _search = search;
            search.style.flexGrow = 1f;
            var clear = ConsoleUi.Button("×", () =>
            {
                search.value = string.Empty;
                Search(string.Empty);
            }, "kc-button--small");
            return ConsoleUi.Stack(ConsoleUi.Row(search, clear), row);
        }

        /// <summary>
        /// Puts the keyboard in the 保管庫's search field, its text selected, once the panel is on the screen (show it
        /// first, e.g. with <see cref="ConsoleRoot.ShowPanel"/>).
        /// </summary>
        public void FocusSearch()
        {
            if (_search == null || _search.panel == null) return;

            _search.schedule.Execute(() =>
            {
                _search.Focus();
                _search.SelectAll();
            });
        }

        private void Select(int index)
        {
            _selected = index;
            if (!string.IsNullOrEmpty(_selectionKey)) ConsoleStore.SetString(_selectionKey, _entries[index].Title);
            Show();
        }

        private void Search(string query)
        {
            _query = (query ?? string.Empty).Trim().ToLowerInvariant();
            Show();
        }

        // Without a query: the chosen component. With one: every component that matches, matching rows only.
        private void Show()
        {
            if (_body == null || _entries.Count == 0) return;

            _body.Clear();
            var searching = _query.Length > 0;
            for (var index = 0; index < _entries.Count; index++)
            {
                var entry = _entries[index];
                var titleMatch = !searching || entry.Title.ToLowerInvariant().Contains(_query) ||
                                 entry.Name.ToLowerInvariant().Contains(_query);
                var rowMatch = false;
                foreach (var row in entry.Content.Query(className: ConsoleSettingsUi.RowClass).ToList())
                {
                    var match = titleMatch || (row.userData is string text && text.Contains(_query));
                    row.style.display = match ? DisplayStyle.Flex : DisplayStyle.None;
                    rowMatch |= match;
                }

                foreach (var fold in entry.Content.Query(className: ConsoleSettingsUi.FoldBodyClass).ToList())
                    ConsoleSettingsUi.SetFoldOpen(fold, searching);

                var shown = !searching || titleMatch || rowMatch;
                entry.Tab.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                ConsoleUi.SetOn(entry.Tab, !searching && index == _selected);
                if (!searching || !shown) continue;

                _body.Add(ConsoleUi.Section(entry.Name));
                _body.Add(entry.Content);
            }

            if (searching)
            {
                if (_heading != null) _heading.text = $"「{_query}」の検索結果";
                return;
            }

            var selected = _entries[Mathf.Clamp(_selected, 0, _entries.Count - 1)];
            if (_heading != null) _heading.text = $"{selected.Group} ／ {selected.Name}";
            _body.Add(selected.Content);
        }

        private sealed class Entry
        {
            public Entry(string title, string group, string name, VisualElement content, Button tab)
            {
                Title = title;
                Group = group;
                Name = name;
                Content = content;
                Tab = tab;
            }

            public string Title { get; }
            public string Group { get; }
            public string Name { get; }
            public VisualElement Content { get; }
            public Button Tab { get; }
        }
    }
}
