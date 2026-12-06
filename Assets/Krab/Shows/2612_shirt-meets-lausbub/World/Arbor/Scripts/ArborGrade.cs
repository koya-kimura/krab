using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Shows.ShirtMeetsLausbub.Performance;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Color grading for the Arbor layer only: split toning (green-teal shadows, warm highlights by default),
    /// saturation, contrast and lifted blacks. Sets globals that every opaque Arbor shader applies to its final
    /// color (<c>ArborGrade</c> in <c>ArborAtmosphere.hlsl</c>), so other layers are not graded.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArborGrade : MonoBehaviour, IShowSettings
    {
        private const string MidiPrefix = "World.Arbor.";

        private static readonly int ShadowsId = Shader.PropertyToID("_ArborGradeShadows");
        private static readonly int HighlightsId = Shader.PropertyToID("_ArborGradeHighlights");
        private static readonly int ParamsId = Shader.PropertyToID("_ArborGradeParams");

        private readonly PrefsBool _on = new("Arbor Grade", true);
        private readonly PrefsColor _shadows = new("Arbor Grade Shadows", new Color(0.25f, 0.62f, 0.55f));
        private readonly PrefsFloat _shadowStrength = new("Arbor Grade Shadow Strength", 0.5f);
        private readonly PrefsColor _highlights = new("Arbor Grade Highlights", new Color(0.85f, 0.62f, 0.6f));
        private readonly PrefsFloat _highlightStrength = new("Arbor Grade Highlight Strength", 0.15f);
        private readonly PrefsFloat _saturation = new("Arbor Grade Saturation", 0.85f);
        private readonly PrefsFloat _contrast = new("Arbor Grade Contrast", 1.1f);
        private readonly PrefsFloat _lift = new("Arbor Grade Lift", 0.04f);

        private readonly List<string> _midiActionIds = new();

        private MidiBindingManager _midiBindings;

        private void Start()
        {
            RegisterMidi();
        }

        private void Update()
        {
            // Tints are used as picked (gamma), because the grade works in a gamma-like space.
            var shadows = _shadows.Get();
            var highlights = _highlights.Get();
            Shader.SetGlobalVector(ShadowsId, new Vector4(shadows.r, shadows.g, shadows.b, _shadowStrength.Get()));
            Shader.SetGlobalVector(HighlightsId,
                new Vector4(highlights.r, highlights.g, highlights.b, _highlightStrength.Get()));
            Shader.SetGlobalVector(ParamsId,
                new Vector4(_saturation.Get(), _contrast.Get(), _lift.Get(), _on.Get() ? 1f : 0f));
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
        }

        public string SettingsTitle => "Arbor Grade";

        public VisualElement CreateSettings(SettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "Grade", MidiPrefix + "Grade", "Grade On / Off"),
                ui.Color(_shadows, "Shadows"),
                ui.Slider(_shadowStrength, "Shadow Strength", 0f, 1.5f),
                ui.Color(_highlights, "Highlights"),
                ui.Slider(_highlightStrength, "Highlight Strength", 0f, 1.5f),
                ui.Slider(_saturation, "Saturation", 0f, 2f),
                ui.Slider(_contrast, "Contrast", 0.5f, 2f),
                ui.Slider(_lift, "Lift (blacks)", 0f, 0.3f));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midiBindings = midi?.Bindings;
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            const string id = MidiPrefix + "Grade";
            var pressed = new Param<bool>(false);

            // A press flips the setting, so the pad never disagrees with the checkbox.
            pressed.Changed += value =>
            {
                if (value) _on.Set(!_on.Get());
            };
            _midiBindings.RegisterOneShot(id, pressed);
            _midiActionIds.Add(id);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }
    }
}
