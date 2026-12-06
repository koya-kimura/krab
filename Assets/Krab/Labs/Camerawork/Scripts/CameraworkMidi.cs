using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using Krab.Labs.Arbor;
using RosettaUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Labs.Camerawork
{
    /// <summary>
    /// A trial MPD218 layout for the forest camera (<see cref="ArborCameraRig"/>), built on how the camera is played
    /// live: it only ever goes to one of the set shots, either moving there (over the rig's blend seconds) or cutting
    /// to it. Two pad rows do the one and the other; two knobs set the zoom and the f-number (<see cref="ArborFocus"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Camerawork MIDI")]
    public sealed class CameraworkMidi : MonoBehaviour, IUiTarget
    {
        private const string MidiPrefix = "Labs.Camerawork.";
        private const int CutFrames = 3;
        private const int CutPadOffset = 8;
        private const float MaxAperture = 22f;

        [SerializeField] private ArborCameraRig _rig;
        [SerializeField] private ArborFocus _focus;

        private readonly List<string> _actionIds = new();

        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;
        private float _blendSeconds;
        private int _cutFrames;

        private void Start()
        {
            if (!_rig)
            {
                Debug.LogError($"{nameof(CameraworkMidi)} needs the {nameof(ArborCameraRig)}.", this);
                enabled = false;
                return;
            }

            if (!_focus) _focus = FindAnyObjectByType<ArborFocus>();
            RegisterMidi();
        }

        // Holds the blend at 0 for the frames the rig and the Brain need to make the change a cut, then gives back
        // the blend it had.
        private void Update()
        {
            if (_cutFrames <= 0) return;

            if (--_cutFrames == 0) _rig.BlendSeconds = _blendSeconds;
        }

        private void OnDestroy()
        {
            if (_midiBindings == null) return;

            foreach (var id in _actionIds)
                _midiBindings.UnregisterAction(id);
        }

        public ArborCameraRig Rig
        {
            get => _rig;
            set => _rig = value;
        }

        public ArborFocus Focus
        {
            get => _focus;
            set => _focus = value;
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(() => $"いまのショット：{_rig.ShotName(_rig.CurrentShot)}"),
                UI.Label(() => $"MPD218 パッド（バンクA、1が左下）。移る秒数は Arbor Camera の Blend Seconds（{_rig.BlendSeconds:0.#}秒）"),
                UI.Column(Pads().GroupBy(pad => (pad.Number - 1) / 4).Reverse()
                    .Select(row => UI.Row(row.Select(pad => PadElement(pad.Number, pad.Name, pad.Label)).ToArray()))
                    .ToArray()),
                UI.Label("つまみ（バンク1）"),
                UI.Label(() => $"つまみ 1-1  ズーム（左：引き、右：寄り）：{_rig.Zoom:0.00}"),
                UI.Label(() => _focus
                    ? $"つまみ 1-2  F値（左：ぼける、右：くっきり）：f/{_focus.Aperture:0.0}"
                    : "つまみ 1-2  F値：森のピント（Arbor Focus）がない"));
        }

        private void MoveTo(int shot)
        {
            if (_cutFrames > 0) return;

            _rig.Select(shot);
        }

        private void CutTo(int shot)
        {
            if (_cutFrames == 0) _blendSeconds = _rig.BlendSeconds;
            _cutFrames = CutFrames;
            _rig.BlendSeconds = 0f;
            _rig.Select(shot);
        }

        // Moves on pads 1-5, cuts on pads 9-13: the same shot sits two pad rows above its move.
        private IEnumerable<(int Number, string Name, string Label, Action Press)> Pads()
        {
            for (var i = 0; i < _rig.ShotCount; i++)
            {
                var shot = i;
                yield return (i + 1, $"Move.{i}", $"{_rig.ShotName(i)}へ移る", () => MoveTo(shot));
            }

            for (var i = 0; i < _rig.ShotCount; i++)
            {
                var shot = i;
                yield return (i + 1 + CutPadOffset, $"Cut.{i}", $"{_rig.ShotName(i)}へカット", () => CutTo(shot));
            }
        }

        private Element PadElement(int number, string name, string label)
        {
            var learn = _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, $"{number} {label}");
            return UI.Column(UI.Label($"{number}. {label}"), learn).SetWidth(200f);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var (number, name, _, press) in Pads())
            {
                var id = MidiPrefix + name;
                var pressed = new Param<bool>(false);
                pressed.Changed += value =>
                {
                    if (value) press();
                };
                _midiBindings.RegisterOneShot(id, pressed);
                _actionIds.Add(id);
                BindDefault(id, Mpd218.CreateNoteControl(Mpd218.GetPadNote(0, number - 1)));
            }

            RegisterKnob("Zoom", 0, v => _rig.Zoom = Mathf.Pow(2f, (0.5f - v) * 2.4f));
            if (_focus) RegisterKnob("Aperture", 1, v => _focus.Aperture = Mathf.Pow(MaxAperture, v));
        }

        private void RegisterKnob(string name, int index, Action<float> apply)
        {
            var id = MidiPrefix + "Knob." + name;
            var value = new Param<float>(-1f);
            value.Changed += apply;
            _midiBindings.RegisterFloat(id, value);
            _actionIds.Add(id);
            BindDefault(id, Mpd218.CreateCcControl(Mpd218.GetKnobCc(0, index)));
        }

        private void BindDefault(string id, MidiControl control)
        {
            if (_midiBindings.GetControl(id, MidiDeviceKind.Mpd218) == null) _midiBindings.Bind(id, control);
        }
    }
}
