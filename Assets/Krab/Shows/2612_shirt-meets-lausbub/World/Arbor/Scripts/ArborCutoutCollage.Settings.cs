using System.Text;
using Krab.Common.Midi.Bindings;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    // The collage's settings, console panel and MIDI pads.
    public sealed partial class ArborCutoutCollage
    {
        private const string MidiPrefix = "World.Arbor.";
        private const int MaxPieces = 40;

        private static readonly string[] PaperAreaNames = { "Full", "Left", "Right", "Top", "Bottom" };
        private static readonly string[] FeaturePlaceNames = { "Center", "Left", "Right" };

        private readonly PrefsBool _on = new("Arbor Collage", true);
        private readonly PrefsBool _autoPlace = new("Arbor Collage Auto Place", true);
        private readonly PrefsFloat _playbackFps = new("Arbor Collage Playback Fps", 8f);

        // Feature: one cut-out, large and upright.
        private readonly PrefsBool _feature = new("Arbor Collage Feature", false);
        private readonly PrefsInt _featurePlace = new("Arbor Collage Feature Place", 0);
        private readonly PrefsFloat _featureSize = new("Arbor Collage Feature Size", 0.8f);

        // Collage: pasted here and there.
        private readonly PrefsInt _limit = new("Arbor Collage Limit", 10);
        private readonly PrefsFloat _zoom = new("Arbor Collage Zoom", 2.5f);
        private readonly PrefsFloat _zoomVariation = new("Arbor Collage Zoom Variation", 0.3f);
        private readonly PrefsFloat _maxSize = new("Arbor Collage Max Size", 0.5f);
        private readonly PrefsFloat _rotation = new("Arbor Collage Rotation", 6f);
        private readonly PrefsFloat _quarterTurns = new("Arbor Collage Quarter Turns", 0.3f);
        private readonly PrefsFloat _mirror = new("Arbor Collage Mirror", 0.3f);
        private readonly PrefsFloat _popSeconds = new("Arbor Collage Pop Seconds", 0.25f);
        private readonly PrefsFloat _outline = new("Arbor Collage Outline", 0f);
        private readonly PrefsColor _outlineColor = new("Arbor Collage Outline Color", new Color(0.97f, 0.96f, 0.93f));
        private readonly PrefsFloat _shadowOffset = new("Arbor Collage Shadow Offset", 10f);
        private readonly PrefsFloat _shadowSoftness = new("Arbor Collage Shadow Softness", 6f);
        private readonly PrefsFloat _shadowOpacity = new("Arbor Collage Shadow Opacity", 0.15f);
        private readonly PrefsColor _shadowColor = new("Arbor Collage Shadow Color", new Color(0.1f, 0.12f, 0.1f));

        // Look: on the cut-outs' own colors.
        private readonly PrefsBool _mono = new("Arbor Collage Mono", false);
        private readonly PrefsBool _posterize = new("Arbor Collage Posterize", false);
        private readonly PrefsInt _posterizeLevels = new("Arbor Collage Posterize Levels", 4);
        private readonly PrefsFloat _contrast = new("Arbor Collage Contrast", 1f);
        private readonly PrefsFloat _tint = new("Arbor Collage Tint", 0f);
        private readonly PrefsColor _tintColor = new("Arbor Collage Tint Color", new Color(0.3f, 0.45f, 0.9f));

        // Paper: what lies behind.
        private readonly PrefsFloat _backdrop = new("Arbor Collage Backdrop", 1f);
        private readonly PrefsBool _matchFill = new("Arbor Collage Paper Matches Fill", true);
        private readonly PrefsColor _backdropColor = new("Arbor Collage Backdrop Color", new Color(0.88f, 0.9f, 0.9f));
        private readonly PrefsInt _paperArea = new("Arbor Collage Paper Area", 0);
        private readonly PrefsFloat _flash = new("Arbor Collage Flash", 0.3f);

        private readonly WorldMidiActions _midi = new();
        private float _lastBackdrop = 1f;

        public string SettingsTitle => "Arbor Cutout Collage";

        // x: monochrome, y: posterize levels (0 = off), z: contrast, w: tint.
        private Vector4 Look => new(_mono.Get() ? 1f : 0f, _posterize.Get() ? Mathf.Max(2, _posterizeLevels.Get()) : 0f,
            _contrast.Get(), _tint.Get());

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_pieces.Count} pieces · slots {SlotText()}"),
                ui.Row(ui.Toggle(_on, "Collage", MidiPrefix + "Collage", "Collage On / Off"),
                    ui.Button("Clear", Clear, MidiPrefix + "Collage Clear", "Collage Clear")),
                ui.Row(SlotButtons(ui, 0, SlotCount / 2)),
                ui.Row(SlotButtons(ui, SlotCount / 2, SlotCount)),
                ui.Slider(_playbackFps, "Playback (fps, stop motion)", 1f, 30f),
                ui.Fold("Feature (one, large)",
                    ui.Toggle(_feature, "Feature", MidiPrefix + "Feature", "Feature On / Off"),
                    ui.Choice(_featurePlace, "Place", FeaturePlaceNames),
                    ui.Button("Next Place", NextFeaturePlace, MidiPrefix + "Feature Place", "Feature Place Next"),
                    ui.Slider(_featureSize, "Size (paper height)", 0.2f, 1f)),
                ui.Fold("Collage (scattered)",
                    ui.Toggle(_autoPlace, "Auto Place (paste every new cut-out)"),
                    ui.Slider(_limit, "Limit (oldest fade out)", 1, MaxPieces),
                    ui.Slider(_zoom, "Zoom (x as shot)", 0.5f, 8f),
                    ui.Slider(_zoomVariation, "Zoom Variation", 0f, 1f),
                    ui.Slider(_maxSize, "Max Size (screen height)", 0.1f, 1f),
                    ui.Slider(_rotation, "Rotation (±deg)", 0f, 45f),
                    ui.Slider(_quarterTurns, "Quarter Turns (chance)", 0f, 1f),
                    ui.Slider(_mirror, "Mirror (chance)", 0f, 1f),
                    ui.Slider(_popSeconds, "Pop (s)", 0f, 1f),
                    ui.Slider(_outline, "Edge (px)", 0f, 24f),
                    ui.Color(_outlineColor, "Edge Color"),
                    ui.Slider(_shadowOffset, "Shadow Offset (px)", 0f, 40f),
                    ui.Slider(_shadowSoftness, "Shadow Softness (px)", 0f, 24f),
                    ui.Slider(_shadowOpacity, "Shadow Opacity", 0f, 1f),
                    ui.Color(_shadowColor, "Shadow Color")),
                ui.Fold("Look",
                    ui.Toggle(_mono, "Mono", MidiPrefix + "Collage Mono", "Cutout Mono"),
                    ui.Toggle(_posterize, "Posterize", MidiPrefix + "Collage Posterize", "Cutout Posterize"),
                    ui.Slider(_posterizeLevels, "Posterize Levels", 2, 8),
                    ui.Slider(_contrast, "Contrast", 0.5f, 2.5f),
                    ui.Slider(_tint, "Tint", 0f, 1f),
                    ui.Color(_tintColor, "Tint Color")),
                ui.Fold("Paper",
                    ui.Row(ui.Slider(_backdrop, "Paper (0 = world, 1 = paper)", 0f, 1f),
                        ui.Button("Paper / World", ToggleBackdrop, MidiPrefix + "Backdrop", "Paper / World")),
                    ui.Choice(_paperArea, "Area", PaperAreaNames),
                    ui.Button("Next Area", NextPaperArea, MidiPrefix + "Paper Area", "Paper Area Next"),
                    ui.Toggle(_matchFill, "Same Color as Fill"),
                    ui.Color(_backdropColor, "Own Color (when not the Fill's)"),
                    ui.Slider(_flash, "Shutter Flash", 0f, 1f)));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }

        // Paper and world in turn, back to the last paper amount.
        private void ToggleBackdrop()
        {
            var current = _backdrop.Get();
            if (current > 0f)
            {
                _lastBackdrop = current;
                _backdrop.Set(0f);
            }
            else
            {
                _backdrop.Set(_lastBackdrop > 0f ? _lastBackdrop : 1f);
            }
        }

        private void NextPaperArea() => _paperArea.Set((Mathf.Max(0, _paperArea.Get()) + 1) % PaperAreas.Length);

        private void NextFeaturePlace() =>
            _featurePlace.Set((Mathf.Max(0, _featurePlace.Get()) + 1) % FeaturePlaces.Length);

        private void RegisterMidi()
        {
            _midi.AddToggle(MidiPrefix + "Collage", () => _on.Get(), value => _on.Set(value));
            _midi.Add(MidiPrefix + "Collage Clear", Clear);
            _midi.Add(MidiPrefix + "Backdrop", ToggleBackdrop);
            _midi.Add(MidiPrefix + "Paper Area", NextPaperArea);
            _midi.AddToggle(MidiPrefix + "Feature", () => _feature.Get(), value => _feature.Set(value));
            _midi.Add(MidiPrefix + "Feature Place", NextFeaturePlace);
            _midi.AddToggle(MidiPrefix + "Collage Mono", () => _mono.Get(), value => _mono.Set(value));
            _midi.AddToggle(MidiPrefix + "Collage Posterize", () => _posterize.Get(), value => _posterize.Set(value));
            for (var i = 0; i < SlotCount; i++)
            {
                var slot = i;
                _midi.Add(MidiPrefix + $"Slot {slot + 1}", () => PlaceSlot(slot));
            }
        }

        private VisualElement[] SlotButtons(ConsoleSettingsUi ui, int from, int to)
        {
            var buttons = new VisualElement[to - from];
            for (var i = from; i < to; i++)
            {
                var slot = i;
                buttons[i - from] = ui.Button($"{slot + 1}", () => PlaceSlot(slot), MidiPrefix + $"Slot {slot + 1}",
                    $"Cutout Slot {slot + 1}");
            }

            return buttons;
        }

        // A for small subjects, S for scenery, with the frame count; - when empty.
        private string SlotText()
        {
            var text = new StringBuilder();
            for (var i = 0; i < SlotCount; i++)
            {
                var book = _slots[i];
                if (book == null)
                    text.Append("- ");
                else
                    text.Append(WorldCutoutIds.IsScenery(book.Subject) ? 'S' : 'A').Append(book.Frames.Count).Append(' ');
            }

            return text.ToString();
        }
    }
}
