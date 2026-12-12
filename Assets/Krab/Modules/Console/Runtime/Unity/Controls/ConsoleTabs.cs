using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// Tabs inside a panel: a full-width row of buttons over the chosen page. Pages are built when first shown and
    /// kept, so switching back is instant. The chosen tab is remembered in ConsoleStore when a key is given.
    /// </summary>
    public sealed class ConsoleTabs : VisualElement
    {
        private readonly List<(string Title, Func<VisualElement> Create)> _pages = new();
        private readonly Dictionary<string, VisualElement> _built = new();
        private readonly VisualElement _body = new();
        private readonly string _prefsKey;
        private SegmentedControl _bar;

        public ConsoleTabs(string prefsKey = null)
        {
            _prefsKey = prefsKey;
            AddToClassList("kc-tabs");
            _body.AddToClassList("kc-tabs__body");
        }

        public ConsoleTabs Page(string title, Func<VisualElement> create)
        {
            _pages.Add((title, create ?? throw new ArgumentNullException(nameof(create))));
            return this;
        }

        /// <summary>Builds the tab row and shows the remembered (or first) page. Call after adding the pages.</summary>
        public ConsoleTabs Build()
        {
            Clear();
            var saved = string.IsNullOrEmpty(_prefsKey) ? null : ConsoleStore.GetString(_prefsKey, null);
            var first = _pages.Any(page => page.Title == saved) ? saved : _pages.FirstOrDefault().Title;
            _bar = new SegmentedControl(_pages.Select(page => (page.Title, page.Title)), first, true);
            _bar.AddToClassList("kc-tabs__bar");
            _bar.ValueChanged += Show;
            Add(_bar);
            Add(_body);
            Show(first);
            return this;
        }

        public string Current => _bar?.Value;

        private void Show(string title)
        {
            _body.Clear();
            var index = _pages.FindIndex(page => page.Title == title);
            if (index < 0) return;

            if (!_built.TryGetValue(title, out var page))
            {
                page = _pages[index].Create();
                _built[title] = page;
            }

            _body.Add(page);
            if (!string.IsNullOrEmpty(_prefsKey)) ConsoleStore.SetString(_prefsKey, title);
        }
    }
}
