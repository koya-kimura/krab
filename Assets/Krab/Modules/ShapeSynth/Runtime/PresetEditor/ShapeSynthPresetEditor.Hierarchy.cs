using System;
using System.Linq;
using Krab.ShapeSynth.Core.Presets;
using Krab.ShapeSynth.PresetEditor.Drawing;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    public sealed partial class ShapeSynthPresetEditor
    {
        private static readonly PresetNodeKind[] ShapeKinds =
            { PresetNodeKind.Circle, PresetNodeKind.Rectangle, PresetNodeKind.Polygon };

        private PresetHierarchyDrag _hierarchyDrag;
        private PresetNodeKind _addKind = PresetNodeKind.Circle;

        private VisualElement BuildHierarchyPane()
        {
            return Stack(
                PaneTitle("Hierarchy"),
                _ui.Scroll(_ui.Dynamic(() => _documentRevision, () => NodeRow(Document.RootGroup, 0)), 320),
                // Two short rows keep the pane narrow: the Shape kind sits beside the button that adds it.
                Line(
                    Choice(
                        null,
                        () => Array.IndexOf(ShapeKinds, _addKind),
                        value => _addKind = ShapeKinds[value],
                        ShapeKinds.Select(kind => kind.ToString())).Width(92),
                    _ui.Button("+ Shape", () => AddNode(_addKind))),
                Line(
                    _ui.Button("+ Group", () => AddNode(PresetNodeKind.Group)),
                    _ui.Button("Delete", DeleteSelected)));
        }

        private VisualElement NodeRow(PresetNode node, int depth)
        {
            var isGroup = node.Kind == PresetNodeKind.Group;
            var title = TextButton(() => Icon(node.Kind) + "  " + node.Name + CopiesSuffix(node), () => SelectNode(node.Id));
            _hierarchyDrag ??= new PresetHierarchyDrag(id => id != Document.RootGroup.Id, CanDropNode, DropNode);
            _hierarchyDrag.Track(title, node.Id);
            TintWhile(title, () => RowColor(node.Id), true);
            TintWhile(title, () => node.Id == _hierarchyDrag.DraggingId ? PresetEditorPalette.DragSource : null);

            VisualElement expander = isGroup
                ? TextButton(() => _expandedGroups.Contains(node.Id) ? "▼" : "►", () =>
                {
                    if (!_expandedGroups.Remove(node.Id)) _expandedGroups.Add(node.Id);
                }).Width(24)
                : Gap(24);
            var row = Line(Gap(depth * 14), expander, title.Grow());
            if (!isGroup) return row;

            return Stack(
                row,
                Show(
                    () => _expandedGroups.Contains(node.Id),
                    () => _ui.Dynamic(
                        () => ChildRevision(node.Id),
                        () => Stack(node.Children.Select(child => NodeRow(child, depth + 1)).ToArray()))));
        }

        /// <summary>While dragging, colors where the Node can go; otherwise marks the selection.</summary>
        private Color? RowColor(string id)
        {
            var dragging = _hierarchyDrag.DraggingId;
            if (dragging == null) return id == _selectedId ? PresetEditorPalette.Selected : null;
            if (id == _hierarchyDrag.TargetId) return PresetEditorPalette.DropTarget;

            return CanDropAnywhere(dragging, id) ? PresetEditorPalette.DropCandidate : null;
        }

        private bool CanDropAnywhere(string source, string target)
        {
            return CanDropNode(source, target, PresetDropPosition.Inside)
                   || CanDropNode(source, target, PresetDropPosition.Before)
                   || CanDropNode(source, target, PresetDropPosition.After);
        }

        private static string CopiesSuffix(PresetNode node)
        {
            return node.Layout.Kind == PresetLayoutKind.None ? "" : $"  x{node.Layout.Count}";
        }

        private static string Icon(PresetNodeKind kind)
        {
            // Only glyphs present in the default UI font.
            if (kind == PresetNodeKind.Circle) return "○";
            if (kind == PresetNodeKind.Rectangle) return "◻";

            return kind == PresetNodeKind.Polygon ? "▲" : "■";
        }

        private bool DropDestination(
            string sourceId,
            string targetId,
            PresetDropPosition position,
            out PresetNode parent,
            out int index)
        {
            parent = null;
            index = 0;
            // Dropping a Node beside itself would be a no-op move that still marks the document dirty.
            if (sourceId == targetId) return false;

            if (position == PresetDropPosition.Inside)
            {
                parent = Document.Nodes().FirstOrDefault(node => node.Id == targetId);
                if (parent == null) return false;

                index = parent.Children.Count;
            }
            else
            {
                parent = ParentOf(targetId);
                if (parent == null) return false;

                index = parent.Children.FindIndex(child => child.Id == targetId)
                        + (position == PresetDropPosition.After ? 1 : 0);
            }

            // Core owns the rules (Group only, no cycles, index range, depth limit) shared with the move itself.
            return Document.CanMoveNode(sourceId, parent.Id, index);
        }

        private bool CanDropNode(string source, string target, PresetDropPosition position)
        {
            return DropDestination(source, target, position, out _, out _);
        }

        private void DropNode(string source, string target, PresetDropPosition position)
        {
            Guard(() =>
            {
                if (!DropDestination(source, target, position, out var parent, out var index)) return;

                var oldParent = ParentOf(source);
                Document.MoveNode(source, parent.Id, index);
                ChildrenChanged(oldParent.Id);
                if (parent != oldParent) ChildrenChanged(parent.Id);

                _expandedGroups.Add(parent.Id);
                SelectNode(source);
                Changed();
            });
        }
    }
}
