using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Console.Unity.Dock;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>
    /// Lets the items of a container (the rows of a settings column, the cards of a grid) be put in another order by
    /// dragging them, while 並べ替え is on (View menu): then a press on an item picks it up instead of working it.
    /// An item moves only among its own group, between two headings (<c>kc-section</c>). The order is kept per panel
    /// with the settings (<see cref="ConsoleStore"/>, so it goes into a build) and put back when the items are shown.
    /// </summary>
    public static class ConsoleReorder
    {
        public const string ContainerClass = "kc-reorder";
        public const string EditingClass = "kc-reorder--editing";
        public const string DraggingClass = "kc-reorder__dragging";
        private const string SectionClass = "kc-section";
        private const string PrefsPrefix = "Krab.Console.Order.";
        private const char Separator = '\n';
        private const long CheckMilliseconds = 500;

        private static readonly List<VisualElement> Containers = new();
        private static VisualElement _dragged;
        private static VisualElement _dragContainer;

        public static event Action EditingChanged;

        /// <summary>While on, items are dragged instead of used.</summary>
        public static bool Editing { get; private set; }

        public static void SetEditing(bool editing)
        {
            if (Editing == editing) return;

            Editing = editing;
            Containers.RemoveAll(container => container.panel == null);
            foreach (var container in Containers) container.EnableInClassList(EditingClass, editing);
            EditingChanged?.Invoke();
        }

        /// <summary>Makes the container's items reorderable; returns it.</summary>
        public static T Enable<T>(T container) where T : VisualElement
        {
            container.AddToClassList(ContainerClass);
            var shownCount = -1;
            container.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!Containers.Contains(container)) Containers.Add(container);
                container.EnableInClassList(EditingClass, Editing);
                Apply(container);
                shownCount = container.childCount;
            });
            container.RegisterCallback<DetachFromPanelEvent>(_ => Containers.Remove(container));
            // Items made again (a panel rebuilding its cards) are put in order again.
            container.schedule.Execute(() =>
            {
                if (container.panel == null || container.childCount == shownCount) return;

                Apply(container);
                shownCount = container.childCount;
            }).Every(CheckMilliseconds);
            container.RegisterCallback<PointerDownEvent>(evt => OnPointerDown(container, evt), TrickleDown.TrickleDown);
            container.RegisterCallback<PointerMoveEvent>(evt => OnPointerMove(container, evt));
            container.RegisterCallback<PointerUpEvent>(evt => OnPointerUp(container, evt));
            container.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag(container));
            return container;
        }

        private static void OnPointerDown(VisualElement container, PointerDownEvent evt)
        {
            if (!Editing || evt.button != 0 || evt.target is not VisualElement target) return;
            // The innermost reorderable container under the pointer takes it.
            if (Nearest(target) != container) return;

            var item = ItemOf(container, target);
            if (item == null || !IsMovable(item) || Scope(container) == null) return;

            _dragged = item;
            _dragContainer = container;
            item.AddToClassList(DraggingClass);
            container.CapturePointer(evt.pointerId);
            evt.StopImmediatePropagation();
        }

        private static void OnPointerMove(VisualElement container, PointerMoveEvent evt)
        {
            if (_dragContainer != container || _dragged == null || !container.HasPointerCapture(evt.pointerId)) return;

            var target = DropIndex(container, _dragged, evt.position);
            var current = container.IndexOf(_dragged);
            if (target < 0 || target == current) return;

            container.Insert(target, _dragged);
        }

        private static void OnPointerUp(VisualElement container, PointerUpEvent evt)
        {
            if (_dragContainer != container || !container.HasPointerCapture(evt.pointerId)) return;

            container.ReleasePointer(evt.pointerId);
            EndDrag(container);
            evt.StopImmediatePropagation();
        }

        // Dropped (or the pointer lost): kept where it is now.
        private static void EndDrag(VisualElement container)
        {
            if (_dragContainer != container || _dragged == null) return;

            _dragged.RemoveFromClassList(DraggingClass);
            _dragged = null;
            _dragContainer = null;
            Save(container);
        }

        // Where the dragged item goes: before the first item of its group (in reading order) that the pointer is
        // before, else after the group's last.
        private static int DropIndex(VisualElement container, VisualElement dragged, Vector2 pointer)
        {
            var group = Group(container, dragged);
            var others = group.Where(item => item != dragged).ToList();
            if (others.Count == 0) return -1;

            foreach (var item in others)
            {
                var bound = item.worldBound;
                var sameLine = pointer.y >= bound.yMin && pointer.y <= bound.yMax;
                if (pointer.y < bound.yMin || (sameLine && pointer.x < bound.center.x))
                {
                    var index = container.IndexOf(item);
                    return container.IndexOf(dragged) < index ? index - 1 : index;
                }
            }

            var last = container.IndexOf(others[others.Count - 1]);
            return container.IndexOf(dragged) < last ? last : last + 1;
        }

        // The items between the headings around the item.
        private static List<VisualElement> Group(VisualElement container, VisualElement item)
        {
            var groups = Groups(container);
            return groups.FirstOrDefault(group => group.Contains(item)) ?? new List<VisualElement>();
        }

        private static List<List<VisualElement>> Groups(VisualElement container)
        {
            var groups = new List<List<VisualElement>> { new() };
            foreach (var child in container.Children())
            {
                if (child.ClassListContains(SectionClass)) groups.Add(new List<VisualElement>());
                else if (IsMovable(child)) groups[^1].Add(child);
            }

            return groups;
        }

        private static bool IsMovable(VisualElement item) =>
            !item.ClassListContains(SectionClass) && !string.IsNullOrEmpty(IdOf(item));

        private static VisualElement Nearest(VisualElement element)
        {
            for (var ancestor = element; ancestor != null; ancestor = ancestor.parent)
            {
                if (ancestor.ClassListContains(ContainerClass)) return ancestor;
            }

            return null;
        }

        private static VisualElement ItemOf(VisualElement container, VisualElement target)
        {
            for (var element = target; element != null; element = element.parent)
            {
                if (element.parent == container) return element;
            }

            return null;
        }

        // An item's name: its search text (settings rows), its own name, else the first named or written part in it.
        private static string IdOf(VisualElement item)
        {
            if (item.userData is string text && text.Length > 0) return text;
            if (!string.IsNullOrEmpty(item.name)) return item.name;

            foreach (var element in item.Query<VisualElement>().ToList())
            {
                if (element == item) continue;
                if (!string.IsNullOrEmpty(element.name)) return element.name;
                if (element is TextElement written && !string.IsNullOrWhiteSpace(written.text))
                    return written.text.TrimStart('▾', '▸', ' ');
            }

            return null;
        }

        // The panel the container is on: orders are kept per panel.
        private static string Scope(VisualElement container) => container.GetFirstAncestorOfType<PanelView>()?.Id;

        private static List<string> Load(string scope)
        {
            var text = ConsoleStore.GetString(PrefsPrefix + scope, string.Empty);
            return text.Length == 0 ? new List<string>() : text.Split(Separator).ToList();
        }

        // The panel's order with this container's items as they are now, at the place of the first of them.
        private static void Save(VisualElement container)
        {
            var scope = Scope(container);
            if (scope == null) return;

            var ids = container.Children().Where(IsMovable).Select(IdOf).Distinct().ToList();
            var order = Load(scope);
            var at = order.FindIndex(ids.Contains);
            order.RemoveAll(ids.Contains);
            order.InsertRange(at < 0 ? order.Count : Math.Min(at, order.Count), ids);
            ConsoleStore.SetString(PrefsPrefix + scope, string.Join(Separator, order));
        }

        // Each group's items sorted by the kept order; ones never ordered stay after, as they came.
        private static void Apply(VisualElement container)
        {
            var scope = Scope(container);
            if (scope == null) return;

            var order = Load(scope);
            if (order.Count == 0) return;

            var rank = new Dictionary<string, int>();
            for (var i = 0; i < order.Count; i++) rank.TryAdd(order[i], i);

            foreach (var group in Groups(container))
            {
                if (group.Count < 2) continue;

                var slots = group.Select(container.IndexOf).OrderBy(index => index).ToList();
                var sorted = group.Select((item, index) => (item, index))
                    .OrderBy(pair => rank.TryGetValue(IdOf(pair.item), out var r) ? r : int.MaxValue)
                    .ThenBy(pair => pair.index).Select(pair => pair.item).ToList();
                if (sorted.SequenceEqual(group)) continue;

                // All out first, then each into the next place the group had, from the top.
                foreach (var item in group) item.RemoveFromHierarchy();
                for (var i = 0; i < sorted.Count; i++)
                    container.Insert(Math.Min(slots[i], container.childCount), sorted[i]);
            }
        }
    }
}
