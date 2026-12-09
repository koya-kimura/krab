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

        private int _valueNamesRevision;
        private string _valuesTab;

        private VisualElement BuildValuesView()
        {
            var signalGraph = new PresetSignalGraph(() => SelectedValue, () => _beat);
            return Line(
                Stack(
                    // Adding sits beside the title so it stays in reach however long the list grows.
                    Line(PaneTitle("Values"), Gap(8), _ui.Button("+ Value", AddValue)),
                    _ui.Scroll(
                        _ui.Dynamic(() => (_documentRevision, _valuesRevision, _valueNamesRevision), BuildValueList),
                        400)
                ).Width(200),
                Gap(8),
                Stack(
                    PaneTitle("Output"),
                    signalGraph.CreateElement(),
                    _ui.Dynamic(
                        () => (_documentRevision, _selectedValueId, _valuesRevision),
                        () => BuildValueFields(SelectedValue)))
                    .Width(520));
        }

        /// <summary>Tabs per Value group. A rebuild after an edit shows the group of the selected Value.</summary>
        private VisualElement BuildValueList()
        {
            if (SelectedValue != null) _valuesTab = TabOf(SelectedValue);
            return ValueTabs(
                values => Stack(values.Select(ValueRow).ToArray()),
                _valuesTab,
                tab => _valuesTab = tab);
        }

        private VisualElement ValueRow(PresetValue value)
        {
            return TintWhile(TextButton(() => DisplayName(value), () => SelectValue(value.Id)),
                () => value.Id == _selectedValueId ? PresetEditorPalette.Selected : null, true);
        }

        private VisualElement BuildValueFields(PresetValue value)
        {
            if (value == null) return null;

            var remove = _ui.Button("Remove Value", () => DeleteValue(value));
            _ui.Every(remove, () => remove.SetEnabled(!IsValueInUse(value.Id)));
            return Stack(
                // Removing acts on the whole Value, so it sits with its name rather than with the Component buttons.
                Line(
                    // "group/name" files the Value under a tab named after the group, as presets are.
                    _ui.Text("Name (group/name)", () => value.Name, name =>
                    {
                        value.Name = name;
                        _valueNamesRevision++;
                        _dirty = true;
                    }).Grow(),
                    _ui.Button("Duplicate", () => DuplicateValue(value)),
                    remove),
                ValueScopeLine(value),
                PaneTitle("Components"),
                Stack(value.Components.Select(component => ComponentFold(value, component)).ToArray()),
                Line(
                    _ui.Button("+ ADSR", () => AddComponent(value, ModulatorKind.Adsr)),
                    _ui.Button("+ LFO", () => AddComponent(value, ModulatorKind.Lfo))));
        }

        private VisualElement ComponentFold(PresetValue value, PresetComponent component)
        {
            // The header's text follows the Weight; a bar in the Modulator color marks ADSR or LFO.
            var fold = _ui.Fold(() => $"{ComponentTitle(component.Kind)}  × {component.Weight:0.##}", true,
                ComponentFields(value, component).ToArray());
            fold.style.borderLeftWidth = 3;
            fold.style.borderLeftColor = PresetEditorPalette.Modulator(component.Kind);
            fold.style.paddingLeft = 4;
            return fold;
        }

        private static string ComponentTitle(ModulatorKind kind)
        {
            switch (kind)
            {
                case ModulatorKind.Adsr:
                    return "● ADSR";
                default:
                    return "◆ LFO";
            }
        }

        private void AddValue()
        {
            var value = new PresetValue
            {
                Id = PresetDocument.NewId(),
                Name = NewValueName(),
                Components = new List<PresetComponent> { PresetComponent.Create(ModulatorKind.Adsr) }
            };
            // The This Preset tab adds a local Value; any other tab adds to the shared library.
            (_valuesTab == ThisPresetTab ? Document.LocalValues : Document.Values).Add(value);
            _valuesRevision++;
            SelectValue(value.Id);
            Changed();
        }

        /// <summary>
        /// "New Value", numbered when taken. It has no group, so it lands in Ungrouped until it is renamed.
        /// </summary>
        private string NewValueName() => UniqueName("New Value", Document.AllValues().Select(value => value.Name));

        /// <summary>
        /// Adds a copy named "… Copy" right after the original and selects it. A shared Value is copied into the
        /// library, a local one stays local.
        /// </summary>
        private void DuplicateValue(PresetValue value)
        {
            GuardValues(() =>
            {
                var copy = value.Duplicate(PresetDocument.NewId(),
                    UniqueName(value.Name + " Copy", Document.AllValues().Select(other => other.Name)));
                var list = Document.IsLocal(value.Id) ? Document.LocalValues : Document.Values;
                list.Insert(list.IndexOf(value) + 1, copy);
                _valuesRevision++;
                SelectValue(copy.Id);
                Changed();
            });
        }

        private void DeleteValue(PresetValue value)
        {
            GuardValues(() =>
            {
                var user = SavedPresetUsing(value.Id);
                if (user != null) throw new ArgumentException($"Value is used by the preset '{user.Name}'.");

                Document.DeleteValue(value.Id);
                _valuesRevision++;
                _selectedValueId = Document.Values.FirstOrDefault()?.Id;
                Changed();
            });
        }

        /// <summary>Values are shared, so one bound by the open preset or by any saved preset stays.</summary>
        private bool IsValueInUse(string id) => Document.BindingCount(id) > 0 || SavedPresetUsing(id) != null;

        /// <summary>
        /// Says whose Value this is: a local one changes only the open preset; a shared one lists every preset
        /// it would change, so an edit here is not a surprise.
        /// </summary>
        private VisualElement ValueScopeLine(PresetValue value)
        {
            return _ui.Label(() =>
            {
                if (Document.IsLocal(value.Id)) return "This preset only.";

                var users = PresetsUsing(value.Id);
                return users.Count == 0
                    ? "Shared. Not used by any preset."
                    : $"Shared. Editing changes {users.Count} preset(s): {string.Join(", ", users)}";
            }).Tint(PresetEditorPalette.Title);
        }

        /// <summary>Names of the presets binding the Value: the open one (saved or not) and the other saved ones.</summary>
        private List<string> PresetsUsing(string id)
        {
            var names = _savedPresets.Where(preset => preset.Id != Document.Id && preset.BindingCount(id) > 0)
                .Select(preset => preset.Name).ToList();
            if (Document.BindingCount(id) > 0) names.Insert(0, Document.Name);
            return names;
        }

        /// <summary>A saved preset other than the open one that binds the Value, or null.</summary>
        private PresetDocument SavedPresetUsing(string id) =>
            _savedPresets.FirstOrDefault(preset => preset.Id != Document.Id && preset.BindingCount(id) > 0);

        private void AddComponent(PresetValue value, ModulatorKind kind)
        {
            value.Components.Add(PresetComponent.Create(kind));
            _valuesRevision++;
            Changed();
        }

        private void RemoveComponent(PresetValue value, PresetComponent component)
        {
            value.Components.Remove(component);
            _valuesRevision++;
            Changed();
        }
    }
}
