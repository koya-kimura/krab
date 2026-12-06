using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Console.Prefs;
using Krab.ImageLayer.Core.Presets;
using Krab.ImageLayer.Unity.Loading;
using Krab.TypeLayout.Performance;
using UnityEngine.UIElements;

namespace Krab.ImageLayer.Performance
{
    /// <summary>Console settings: the same tabs as the RosettaUI version, built with ConsoleSettingsUi.</summary>
    public sealed partial class ImageLayerPerformance : IConsoleSettings
    {
        public string SettingsTitle => "Image Layer";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Tabs(
                ("Decks", () => CreateDecksTab(ui)),
                ("Layouts", () => CreateLayoutsTab(ui)),
                ("Images", () => CreateImagesTab(ui)),
                ("Library", () => CreateLibraryTab(ui)),
                ("Display", () => CreateDisplayTab(ui)));
        }

        private VisualElement CreateDecksTab(ConsoleSettingsUi ui)
        {
            var elements = new List<VisualElement>
            {
                ui.Button("All Off", SetAllDecksOff),
                ui.Label("Deck B draws over Deck A. Pick a layout and an image on each deck.")
            };
            foreach (var deck in _decks)
                elements.Add(CreateDeckElement(ui, deck));

            return ui.Column(elements.ToArray());
        }

        private VisualElement CreateDeckElement(ConsoleSettingsUi ui, ImageDeck deck)
        {
            return ui.Fold($"Deck {deck.Name}",
                ui.Label(() => DeckStatus(deck)),
                RebuildOnStructureChange(ui, () => ui.Row(
                    ui.Column(CreateLayoutRadio(ui, deck).ToArray()),
                    ui.Column(CreateImageRadio(ui, deck).ToArray()))));
        }

        private IEnumerable<VisualElement> CreateLayoutRadio(ConsoleSettingsUi ui, ImageDeck deck)
        {
            yield return ui.Label("Layout");
            yield return RadioButton(ui, () => deck.LayoutKey == ImageDeck.OffKey, "Off",
                () => deck.SelectLayout(ImageDeck.OffKey), deck.LayoutBindingId(ImageDeck.OffKey),
                $"Deck {deck.Name} Layout Off");
            foreach (var preset in _layouts)
            {
                var id = preset.Id;
                yield return RadioButton(ui, () => deck.LayoutKey == id, preset.Name, () => deck.SelectLayout(id),
                    deck.LayoutBindingId(id), $"Deck {deck.Name} Layout {preset.Name}");
            }
        }

        private IEnumerable<VisualElement> CreateImageRadio(ConsoleSettingsUi ui, ImageDeck deck)
        {
            yield return ui.Label("Image");
            if (_imageEntries.Count == 0) yield return ui.Label("(no images: load a library)");

            foreach (var entry in _imageEntries)
            {
                var id = entry.Id;
                yield return RadioButton(ui, () => deck.ImageKey == id, entry.Name, () => deck.SelectImage(id),
                    deck.ImageBindingId(id), $"Deck {deck.Name} Image {entry.Name}");
            }
        }

        // The mark shows the selection, so the button is rebuilt when it changes; the MIDI id rides on the button.
        private static VisualElement RadioButton(ConsoleSettingsUi ui, Func<bool> isSelected, string name,
            Action select, string bindingId, string midiName)
        {
            return ui.Dynamic(() => isSelected(),
                () => ui.Button((isSelected() ? "● " : "○ ") + name, select, bindingId, midiName));
        }

        private VisualElement CreateLayoutsTab(ConsoleSettingsUi ui)
        {
            var patternNames = _patterns.Select(pattern => pattern.Name).ToList();
            return ui.Column(
                ui.Row(
                    ui.Choice("New", patternNames, () => _newLayoutPattern, value => _newLayoutPattern = value),
                    ui.Button("Add", () => AddLayout(patternNames[_newLayoutPattern]))),
                SaveRow(ui, SaveLayouts, LoadLayouts, () => _layoutsDirty, () => _layoutsStatus),
                ui.Space(),
                RebuildOnStructureChange(ui, () => ui.Column(_layouts.Select(preset => CreateLayoutRow(ui, preset))
                    .ToArray())));
        }

        private VisualElement CreateLayoutRow(ConsoleSettingsUi ui, LayoutPreset preset)
        {
            var pattern = FindPattern(preset.Pattern);
            var elements = new List<VisualElement>
            {
                ui.Text("Name", () => preset.Name, value =>
                {
                    preset.Name = value;
                    MarkLayoutsChanged();
                }),
                ui.Label(pattern == null
                    ? $"Unknown pattern '{preset.Pattern}'. Its values are kept but it does not draw."
                    : UiText.Wrap($"{pattern.Name}: {pattern.Description}", DescriptionLineLength))
            };
            if (pattern != null)
                elements.AddRange(pattern.Parameters.Select(parameter => CreateParameterElement(ui, preset, parameter)));

            return ui.Column(
                ui.Row(
                    ui.Label(() => $"{preset.Name}  ({preset.Pattern})"),
                    ui.Button("Copy", () => DuplicateLayout(preset)),
                    ui.Button("↑", () => MoveLayout(preset, -1)),
                    ui.Button("↓", () => MoveLayout(preset, 1)),
                    ui.Button("Delete", () => DeleteLayout(preset))),
                ui.Fold($"Edit Layout: {preset.Name}", elements.ToArray()));
        }

        private VisualElement CreateParameterElement(ConsoleSettingsUi ui, LayoutPreset preset,
            PatternParameter parameter)
        {
            var values = preset.Values;
            var id = $"ImageLayer Layout {preset.Id} {parameter.Label}";
            switch (parameter.Kind)
            {
                case ParameterKind.Bool:
                    return ui.Toggle(parameter.Label, () => values.GetBool(parameter), (bool value) =>
                    {
                        values.Set(parameter, value ? 1 : 0);
                        MarkLayoutsChanged();
                    }, id);
                case ParameterKind.Int:
                    return ui.Slider(parameter.Label, () => values.GetInt(parameter), (int value) =>
                    {
                        values.Set(parameter, value);
                        MarkLayoutsChanged();
                    }, (int)parameter.Min, (int)parameter.Max, id);
                default:
                    return ui.Slider(parameter.Label, () => values.GetFloat(parameter), (float value) =>
                    {
                        values.Set(parameter, value);
                        MarkLayoutsChanged();
                    }, (float)parameter.Min, (float)parameter.Max, id);
            }
        }

        private VisualElement CreateImagesTab(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Row(
                    ui.Button("Add", AddImage),
                    ui.Button("Add Missing Sets", AddMissingImages)),
                SaveRow(ui, SaveImages, LoadImages, () => _imagesDirty, () => _imagesStatus),
                ui.Label(() => _imagesLibrary == null ? "No library loaded." : $"Library: {_imagesLibrary}"),
                ui.Space(),
                RebuildOnStructureChange(ui, () => ui.Column(_imageEntries.Select(entry => CreateImageRow(ui, entry))
                    .ToArray())));
        }

        private VisualElement CreateImageRow(ConsoleSettingsUi ui, ImageEntry entry)
        {
            var setNames = new List<string>(_setNames);
            if (!setNames.Contains(entry.SetName)) setNames.Insert(0, entry.SetName);

            var id = $"ImageLayer Image {entry.Id}";
            return ui.Column(
                ui.Row(
                    ui.Label(() => $"{entry.Name}  ({ImageSummary(entry)})"),
                    ui.Button("Copy", () => DuplicateImage(entry)),
                    ui.Button("↑", () => MoveImage(entry, -1)),
                    ui.Button("↓", () => MoveImage(entry, 1)),
                    ui.Button("Delete", () => DeleteImage(entry))),
                ui.Fold($"Edit Image: {entry.Name}",
                    ui.Text("Name", () => entry.Name, value =>
                    {
                        entry.Name = value;
                        MarkImagesChanged();
                    }),
                    ui.Choice("Set", setNames, () => setNames.IndexOf(entry.SetName), value =>
                    {
                        entry.SetName = setNames[value];
                        MarkImagesChanged();
                    }),
                    ui.Slider("Clip (-1 = all clips)", () => entry.Clip, (int value) =>
                    {
                        entry.Clip = value;
                        MarkImagesChanged();
                    }, ImageEntry.AllClips, MaxClipSlider, $"{id} Clip"),
                    ui.Choice("Look", LookNames, () => (int)ParseLook(entry.Look), value =>
                    {
                        entry.Look = LookNames[value];
                        MarkImagesChanged();
                    }),
                    ui.Slider("Frames Per Beat", () => (float)entry.FramesPerBeat, (float value) =>
                    {
                        entry.FramesPerBeat = value;
                        MarkImagesChanged();
                    }, 0f, MaxFramesPerBeatSlider, $"{id} Frames Per Beat")));
        }

        private static VisualElement SaveRow(ConsoleSettingsUi ui, Action save, Action revert, Func<bool> isDirty,
            Func<string> status)
        {
            return ui.Row(
                ui.Button("Save", save),
                ui.Button("Revert", revert),
                ui.Label(() => (isDirty() ? "Unsaved changes. " : string.Empty) + status()));
        }

        /// <summary>Rebuilt only when items come or go, not on every edit.</summary>
        private VisualElement RebuildOnStructureChange(ConsoleSettingsUi ui, Func<VisualElement> build) =>
            ui.Dynamic(() => _structureVersion, build);

        private VisualElement CreateLibraryTab(ConsoleSettingsUi ui)
        {
            var libraries = new List<string>(ImageLibraryPaths.ListLibraries());
            if (!libraries.Contains(_libraryName.Get())) libraries.Insert(0, _libraryName.Get());

            return ui.Column(
                ui.Choice("Library", libraries, () => libraries.IndexOf(_libraryName.Get()),
                    value => _libraryName.Set(libraries[value])),
                ui.Toggle(_compress, "Compress (DXT5, ~1/4 memory)"),
                ui.Button("Reload", Reload),
                ui.Label(StatusText),
                ui.Dynamic(() => _issuesText, () => _issuesText.Length > 0 ? ui.Label(() => _issuesText) : null));
        }

        private VisualElement CreateDisplayTab(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Color(_dark, "Dark"),
                ui.Color(_light, "Light"),
                ui.Slider(_thresholdLevel, "Threshold", 0f, 1f),
                ui.Label("Dark / Light / Threshold color the Duotone and Threshold looks of every image."));
        }
    }
}
