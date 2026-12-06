using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// A small pop-up menu at the pointer, e.g. on right-click. Runtime UI Toolkit has no context menu of its own.
    /// It closes on a choice or on any press outside it.
    /// </summary>
    public static class ConsoleMenu
    {
        public readonly struct Item
        {
            public Item(string text, Action action, bool enabled = true)
            {
                Text = text;
                Action = action;
                Enabled = enabled;
            }

            public string Text { get; }
            public Action Action { get; }
            public bool Enabled { get; }
        }

        /// <summary>Shows the menu inside the console root nearest to <paramref name="from"/>.</summary>
        public static void Show(VisualElement from, Vector2 worldPosition, IEnumerable<Item> items)
        {
            var host = from.GetFirstAncestorWithClass("kc-root") ?? from.panel?.visualTree;
            if (host == null) return;

            var menu = new VisualElement();
            menu.AddToClassList("kc-menu");
            var local = host.WorldToLocal(worldPosition);
            menu.style.left = local.x;
            menu.style.top = local.y;

            EventCallback<PointerDownEvent> outside = null;
            void Close()
            {
                host.UnregisterCallback(outside, TrickleDown.TrickleDown);
                menu.RemoveFromHierarchy();
            }

            outside = evt =>
            {
                if (evt.target is VisualElement target && menu.Contains(target)) return;

                Close();
            };

            foreach (var item in items)
            {
                var row = new VisualElement();
                row.AddToClassList("kc-menu__item");
                row.Add(ConsoleUi.Label(item.Text));
                row.SetEnabled(item.Enabled);
                var action = item.Action;
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    Close();
                    action?.Invoke();
                });
                menu.Add(row);
            }

            host.Add(menu);
            // Registered after this press finishes, so the right-click that opened the menu does not close it.
            host.schedule.Execute(() => host.RegisterCallback(outside, TrickleDown.TrickleDown));
            // Keep it inside the host once its size is known.
            menu.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var bounds = host.contentRect;
                menu.style.left = Mathf.Clamp(local.x, 0f, Mathf.Max(0f, bounds.width - menu.layout.width));
                menu.style.top = Mathf.Clamp(local.y, 0f, Mathf.Max(0f, bounds.height - menu.layout.height));
            });
        }

        private static VisualElement GetFirstAncestorWithClass(this VisualElement element, string className)
        {
            for (var current = element; current != null; current = current.parent)
            {
                if (current.ClassListContains(className)) return current;
            }

            return null;
        }
    }
}
