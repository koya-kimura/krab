using System.Collections.Generic;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Console.Unity.Dock;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Midi
{
    // Where on the screen an action's button is (「文字 › パターン」): its panel, tab and folds, read when it is learned
    // (the button is on the screen then) and kept, so the pad editor can tell two 「オフ」 apart.
    public sealed partial class ConsoleMidi
    {
        private const string PlacePrefsPrefix = "Krab.Console.Midi.Place.";
        private const string PlaceSeparator = " › ";

        /// <summary>Where the action's button is (panel › tab › fold), or empty when it was never seen.</summary>
        public string GetPlace(string bindingId)
        {
            if (string.IsNullOrEmpty(bindingId)) return string.Empty;

            var saved = ConsoleStore.GetString(PlacePrefsPrefix + bindingId, string.Empty);
            if (saved.Length > 0) return saved;

            // Learned before places were kept: look for the button on the screen now.
            var marked = FindMarked(bindingId);
            if (marked == null) return string.Empty;

            RememberPlace(bindingId, marked);
            return ConsoleStore.GetString(PlacePrefsPrefix + bindingId, string.Empty);
        }

        private void RememberPlace(string bindingId, VisualElement marked)
        {
            var place = DescribePlace(marked);
            if (place.Length > 0) ConsoleStore.SetString(PlacePrefsPrefix + bindingId, place);
        }

        // A marked button of the action on the screen: owner triggers are marked with their id as registered (no
        // prefix), the console's own without it too.
        private VisualElement FindMarked(string bindingId)
        {
            if (_learnRoot == null) return null;

            VisualElement found = null;
            _learnRoot.Query(className: ConsoleBind.TriggerClass).ForEach(element =>
            {
                if (found != null || !ConsoleBind.TryFind(element, out var marked, out var id, out _) || id == null)
                    return;

                if (id == bindingId || _idPrefix + id == bindingId) found = marked;
            });
            return found;
        }

        // From the panel in: its title, the tab shown, the folds' titles.
        private static string DescribePlace(VisualElement element)
        {
            var parts = new List<string>();
            for (var ancestor = element.parent; ancestor != null; ancestor = ancestor.parent)
            {
                switch (ancestor)
                {
                    case PanelView panel:
                        parts.Add(panel.Title);
                        break;
                    case ConsoleTabs tabs when !string.IsNullOrEmpty(tabs.Current):
                        parts.Add(tabs.Current);
                        break;
                    default:
                        if (ancestor.ClassListContains("kc-fold") && ancestor.childCount > 0 &&
                            ancestor[0] is Label head)
                            parts.Add(head.text.TrimStart('▾', '▸', ' '));
                        break;
                }
            }

            parts.Reverse();
            return string.Join(PlaceSeparator, parts);
        }
    }
}
