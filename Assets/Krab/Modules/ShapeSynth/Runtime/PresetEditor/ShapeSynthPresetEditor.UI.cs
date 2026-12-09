using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.ShapeSynth.Core.Presets;
using Krab.ShapeSynth.PresetEditor.Drawing;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.ShapeSynth.PresetEditor
{
    public sealed partial class ShapeSynthPresetEditor
    {
        private IReadOnlyList<PresetDocument> _savedPresets = Array.Empty<PresetDocument>();

        // Kept apart from _error so that a later successful edit does not hide it; replaced on each list refresh.
        private string _listWarning;
        private int _savedRevision;
        private int _openIndex;
        private string _presetFilesSignature;
        private double _nextPresetCheck;

        private ISettingsWindow _visualWindow;
        private ISettingsWindow _valuesWindow;
        private ISettingsWindow _galleryWindow;
        private ISettingsWindow _valueGalleryWindow;

        public string SettingsTitle => "Preset Editor";

        /// <summary>
        /// Buttons that open the authoring and gallery windows. Visual owns the document and playback, Values edits
        /// its signals, Gallery compares saved presets without replacing the draft, and Value Gallery lists every
        /// Value as a graph. The Bind picker opens from the Bind buttons instead. The edited preset stays in the
        /// background output. Each window can scroll in both directions.
        /// </summary>
        public VisualElement CreateSettings(ISettingsUi ui)
        {
            _ui = ui;
            EnsureDocument();
            _visualWindow = ui.Window("Preset Editor - Visual", BuildVisualWindow);
            _valuesWindow = ui.Window("Preset Editor - Values", BuildValuesWindow);
            _galleryWindow = ui.Window("Preset Editor - Gallery", BuildGalleryWindow);
            _valueGalleryWindow = ui.Window("Preset Editor - Value Gallery", BuildValueGalleryWindow);
            _bindWindow = ui.Window("Preset Editor - Bind", BuildBindPickerWindow);
            _galleryDetailsWindow = ui.Window("Preset Editor - Parameters", BuildGalleryDetailsWindow);
            return ui.Column(
                WindowButton("Visual", _visualWindow),
                WindowButton("Values", _valuesWindow),
                WindowButton("Gallery", _galleryWindow),
                WindowButton("Value Gallery", _valueGalleryWindow));
        }

        private Button WindowButton(string name, ISettingsWindow window)
        {
            Button button = null;
            button = _ui.Button(name, () =>
            {
                if (window.IsOpen) window.Close();
                else window.Open(button);
            });
            return button;
        }

        private VisualElement BuildVisualWindow()
        {
            return Stack(
                BuildFileBar(),
                BuildTransportBar(),
                BuildMessages(),
                Line(
                    BuildHierarchyPane().Width(170),
                    Gap(8),
                    BuildInspectorPane().Width(620)));
        }

        private VisualElement BuildValuesWindow()
        {
            return Stack(
                BuildValueMessages(),
                BuildValuesView());
        }

        /// <summary>
        /// The Values windows show only what concerns the shared Values: an unreadable library and failed Value
        /// operations. Preset messages, such as a missing ADSR Lifetime for Preview, stay in the Visual window.
        /// </summary>
        private VisualElement BuildValueMessages()
        {
            return Stack(
                ErrorLine(() => _valuesLoadError),
                ErrorLine(() => _valueError));
        }

        private VisualElement BuildMessages()
        {
            return Stack(
                ErrorLine(() => _error),
                ErrorLine(() => _listWarning));
        }

        private VisualElement ErrorLine(Func<string> message) =>
            Show(() => message() != null, () => _ui.Label(() => message() ?? string.Empty).Tint(PresetEditorPalette.Error));

        private VisualElement BuildFileBar()
        {
            return Stack(
                // "group/name" files the preset under a Performance tab named after the group.
                _ui.Text("Name (group/name)", () => Document.Name, value =>
                {
                    Document.Name = value;
                    _dirty = true;
                }),
                Line(
                    _ui.Button("New", NewDocument),
                    _ui.Button("Duplicate", DuplicateDocument),
                    _ui.Dynamic(() => _savedRevision, BuildOpenChoice),
                    // Saving is the Settings Save button or Cmd+S, as for Prefs; this only shows that it is due.
                    _ui.Label(() => _dirty ? "● Unsaved (Cmd+S)" : "Saved").Tint(PresetEditorPalette.Title)));
        }

        private VisualElement BuildOpenChoice()
        {
            var presets = _savedPresets;
            var open = _ui.Button("Open", () =>
            {
                if (_openIndex < presets.Count) OpenDocument(presets[_openIndex].Id);
            });
            open.SetEnabled(presets.Count > 0);
            return Line(
                _ui.Dropdown(
                    null,
                    presets.Select(preset => preset.Name).ToList(),
                    () => Math.Min(_openIndex, Math.Max(0, presets.Count - 1)),
                    index => _openIndex = index).Width(200),
                open);
        }

        /// <summary>Reloads the Open list; unreadable files stay out of it and their reasons go to the warning line.</summary>
        private void RefreshSavedPresets()
        {
            IReadOnlyList<string> errors = Array.Empty<string>();
            Guard(() =>
            {
                _savedPresets = Repository.List(out errors);
                _savedRevision++;
            });
            _presetFilesSignature = PresetFilesSignature();
            _galleryNeedsReload = true;
            _listWarning = errors.Count > 0 ? "Some presets could not be read: " + string.Join("; ", errors) : null;
        }

        private void RefreshSavedPresetsWhenFilesChange()
        {
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextPresetCheck) return;

            _nextPresetCheck = now + 1;
            if (PresetFilesSignature() == _presetFilesSignature) return;

            ReloadValuesWhenFileChanges();
            RefreshSavedPresets();
        }

        private string PresetFilesSignature() => Repository.FilesSignature();
    }
}
