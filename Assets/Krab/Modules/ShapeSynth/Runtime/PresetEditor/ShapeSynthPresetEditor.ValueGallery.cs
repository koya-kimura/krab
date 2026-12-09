using System;
using System.Collections.Generic;
using System.Linq;
using Krab.ShapeSynth.Core.Presets;
using Krab.ShapeSynth.PresetEditor.Drawing;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    public sealed partial class ShapeSynthPresetEditor
    {
        private const int ValueGalleryColumns = 6;
        private const float ValueGalleryCellWidth = 180;
        private const float ValueGalleryGraphHeight = 90;
        private const float ValueGalleryGap = 16;

        /// <summary>
        /// Every Value as a small signal graph with its name, like Gallery does for presets, grouped by
        /// "group/name". Graphs follow edits. Like every Value graph, the Beat cursor follows the Visual
        /// window's playback, so all the graphs and the preview show the same moment.
        /// </summary>
        private VisualElement BuildValueGalleryWindow()
        {
            return Stack(
                BuildValueMessages(),
                _ui.Dynamic(() => (_documentRevision, _valuesRevision, _valueNamesRevision), BuildValueGallerySections));
        }

        /// <summary>
        /// Every group at once, one after another under its name, so the whole library can be looked over without
        /// switching tabs. The order is the tab order of the Values window.
        /// </summary>
        private VisualElement BuildValueGallerySections()
        {
            if (!Document.AllValues().Any()) return _ui.Label("No values.");

            return Stack(Gapped(ValueTabsContent().Select(section => Stack(
                    PaneTitle(section.Tab),
                    BuildValueGalleryGrid(section.Values, ValueGalleryCell))),
                () => Gap(0, ValueGalleryGap * 2)).ToArray());
        }

        /// <summary>Values in rows of six with gaps; Value Gallery and the Bind picker share it.</summary>
        private static VisualElement BuildValueGalleryGrid(
            IReadOnlyList<PresetValue> values, Func<PresetValue, VisualElement> cell, float gap = ValueGalleryGap)
        {
            var rows = (values.Count + ValueGalleryColumns - 1) / ValueGalleryColumns;
            return Stack(Gapped(Enumerable.Range(0, rows).Select(row =>
                    Line(Gapped(values.Skip(row * ValueGalleryColumns).Take(ValueGalleryColumns).Select(cell),
                        () => Gap(gap)).ToArray())),
                () => Gap(0, gap)).ToArray());
        }

        private static IEnumerable<VisualElement> Gapped(IEnumerable<VisualElement> elements, Func<VisualElement> gap)
        {
            var first = true;
            foreach (var element in elements)
            {
                if (!first) yield return gap();
                first = false;
                yield return element;
            }
        }

        private VisualElement ValueGalleryCell(PresetValue value)
        {
            var graph = new PresetSignalGraph(() => value, () => _beat, ValueGalleryGraphHeight);
            return Stack(graph.CreateElement(), _ui.Label(() => DisplayName(value))).Width(ValueGalleryCellWidth);
        }
    }
}
