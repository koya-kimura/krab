using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Krab.Console.Unity;
using Krab.Common.Timing;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    // Panels and bar items. Cards and buttons carry the MIDI ids the components registered, so Learn can bind pads.
    public sealed partial class ShowConsole
    {
        private const float BpmStep = 1f;

        private readonly List<SelectCard> _worldCards = new();
        private readonly List<SelectCard> _shotCards = new();
        private TexturePreview _program;
        private Label _bpmLabel;
        private BeatIndicator _beats;
        private StatusItem _worldStatus;
        private StatusItem _fpsStatus;
        private int _lastBeat = -1;

        private void RegisterPanels()
        {
            if (!_console) return;

            _console.Register(new ConsolePanel("program", "Program", CreateProgram, "▣", false));
            _console.Register(new ConsolePanel("worlds", "Worlds", CreateWorlds, "◐"));
            _console.Register(new ConsolePanel("camera", "Camera", CreateCamera, "◎"));
            _console.Register(new ConsoleStatsPanel());
            RegisterSettings();
            RegisterMemo();
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.TitleCenter, CreateTempo));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.TitleRight,
                () => ConsoleUi.Button("Save", Save, "kc-button--small"), -1));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusLeft,
                () => _worldStatus = new StatusItem("—", StatusState.Ok, true)));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusRight,
                () => _fpsStatus = new StatusItem("— fps")));
        }

        private VisualElement CreateProgram()
        {
            _program = new TexturePreview("PGM") { Texture = _output?.Texture };
            return _program;
        }

        private VisualElement CreateWorlds()
        {
            _worldCards.Clear();
            var count = _zones ? _zones.Zones.Length : 0;
            for (var index = 0; index < count; index++)
            {
                var zone = index;
                var card = new SelectCard($"{zone + 1} {ZoneName(zone)}", ZoneColor(zone), compact: true);
                card.Clicked += _ => _zones.Select(zone);
                MarkTrigger(card, ZoneMidiPrefix + zone, $"World {ZoneName(zone)}", () => _zones.Current == zone,
                    ZoneColor(zone));
                _worldCards.Add(card);
            }

            if (count == 0) return ConsoleUi.CardGrid(_worldCards.ToArray());

            // The world behind changes in one frame, the camera and the arrangement held in front staying.
            var cut = ConsoleUi.Button("カットで次の世界へ", _zones.CutNext, "kc-button--small");
            MarkTrigger(cut, CutWorldMidiId, "Cut to Next World");
            return ConsoleUi.Stack(ConsoleUi.CardGrid(_worldCards.ToArray()), Pads(cut),
                _settings.CreateLive(WorldSettings));
        }

        private VisualElement CreateCamera()
        {
            _shotCards.Clear();
            var rig = _zones ? _zones.Rig : null;
            if (!rig) return ConsoleUi.Label("No camera rig", "kc-dim");

            for (var index = 0; index < rig.ShotCount; index++)
            {
                var shot = index;
                var card = new SelectCard(rig.ShotName(shot), ConsolePalette.Accent, compact: true);
                card.Clicked += _ => rig.Select(shot);
                MarkTrigger(card, ShotMidiPrefix + shot, $"Camera Shot {rig.ShotName(shot)}", () => rig.CurrentShot == shot,
                    ConsolePalette.Accent);
                _shotCards.Add(card);
            }

            var next = ConsoleUi.Button("次のショット", rig.Next, "kc-button--small");
            MarkTrigger(next, NextShotMidiId, "Camera Next Shot");
            var shuffle = ConsoleUi.Button("別のショットへ", rig.Shuffle, "kc-button--small");
            MarkTrigger(shuffle, ShuffleShotMidiId, "Camera Random Shot");
            var shuffleLit = ConsoleUi.Button("ライトのショットへ", rig.ShuffleLit, "kc-button--small");
            MarkTrigger(shuffleLit, ShuffleLitShotMidiId, "Camera Random Lit Shot");
            var jump = ConsoleUi.Button("時間を飛ばす", rig.Jump, "kc-button--small");
            MarkTrigger(jump, JumpMidiId, "Camera Jump Time");
            var freeze = new ToggleChip("静止", ConsolePalette.Accent, value: rig.Frozen);
            freeze.ValueChanged += (_, value) => rig.Frozen = value;
            freeze.schedule.Execute(() => freeze.SetValueWithoutNotify(rig.Frozen)).Every(200);
            MarkTrigger(freeze, FreezeMidiId, "Camera Freeze", () => rig.Frozen, ConsolePalette.Accent);
            var unroll = ConsoleUi.Button("ロールを戻す", rig.ResetRoll, "kc-button--small");
            MarkTrigger(unroll, RollResetMidiId, "Camera Roll Reset");
            return ConsoleUi.Stack(ConsoleUi.CardGrid(_shotCards.ToArray()), Pads(freeze, next, shuffle, shuffleLit, jump, unroll),
                _settings.CreateLive(CameraSettings), _settings.CreateLive(WorldCameraRig.CutLive));
        }

        // Buttons that act each time they are pressed (for the pads), apart from the choices above them.
        private static VisualElement Pads(params VisualElement[] buttons) =>
            ConsoleUi.Wrap(buttons);

        private VisualElement CreateTempo()
        {
            var readout = ConsoleUi.Readout(out _bpmLabel, "BPM");
            _beats = new BeatIndicator();
            var tap = ConsoleUi.Button("TAP", TapTempo, "kc-button--small");
            ConsoleBind.Trigger(tap, TapTempoMidiId);
            var pause = new ToggleChip("一時停止 P", ConsolePalette.Accent, value: Paused);
            pause.ValueChanged += (_, value) => Paused = value;
            Learnable(pause, "Pause", "一時停止", () => Paused = !Paused, () => Paused);
            pause.schedule.Execute(() => pause.SetValueWithoutNotify(Paused)).Every(200);
            var down = Learnable(ConsoleUi.IconButton("−", () => NudgeBpm(-BpmStep), "BPM −1"), "Tempo.Down", "BPM −1",
                () => NudgeBpm(-BpmStep));
            var up = Learnable(ConsoleUi.IconButton("+", () => NudgeBpm(BpmStep), "BPM +1"), "Tempo.Up", "BPM +1",
                () => NudgeBpm(BpmStep));
            return ConsoleUi.Group(down, readout, up, tap, _beats, pause);
        }

        // Stops the whole show where it is (Unity's time: the beat, the world, the camera and the text),
        // for a still; the console keeps working. Played again, everything goes on from the same moment.
        private static bool Paused
        {
            get => Time.timeScale == 0f;
            set => Time.timeScale = value ? 0f : 1f;
        }

        // The common tap tempo (its Tap Count of taps averaged); a MIDI pad can be bound to it.
        private void TapTempo()
        {
            if (!_tapTempo) _tapTempo = FindFirstObjectByType<TapTempoController>();
            if (_tapTempo) _tapTempo.Tap();
        }

        private void RegisterTempoMidi()
        {
            if (_midi) _midi.RegisterTrigger(TapTempoMidiId, "Tap Tempo", ConsolePalette.Accent, TapTempo);
        }

        private readonly HashSet<string> _ownTriggers = new();

        // Lets Learn bind a control of these panels that had no pad: a trigger under id (registered the first time,
        // so what was learned onto it comes back), pressing it as a click would.
        private T Learnable<T>(T element, string id, string label, Action press, Func<bool> isOn = null)
            where T : VisualElement
        {
            if (_midi && _ownTriggers.Add(id))
                _midi.RegisterTrigger(id, label, ConsolePalette.Accent, press, isOn: isOn);
            return ConsoleBind.Trigger(element, id);
        }

        // isOn lights the pad while what it plays is on (the world, the shot); without it only while held.
        private void MarkTrigger(VisualElement element, string midiId, string label, Func<bool> isOn = null,
            Color? color = null)
        {
            ConsoleBind.Trigger(element, midiId);
            if (_midi) _midi.RegisterExternalTrigger(midiId, label, color, isOn);
        }

        private void NudgeBpm(float delta)
        {
            if (_bpmManager != null) _bpmManager.SetBpm(Mathf.Max(1f, _bpmManager.CurrentBpm + delta));
        }

        private void UpdateWorlds()
        {
            if (!_zones) return;

            for (var index = 0; index < _worldCards.Count; index++)
            {
                var live = index == _zones.Current;
                if (_worldCards[index].Selected == live) continue;

                _worldCards[index].Selected = live;
                _worldCards[index].SetBadge(live ? "LIVE" : null);
            }
        }

        private void UpdateShots()
        {
            var rig = _zones ? _zones.Rig : null;
            if (!rig) return;

            for (var index = 0; index < _shotCards.Count; index++)
            {
                var live = index == rig.CurrentShot;
                if (_shotCards[index].Selected != live) _shotCards[index].Selected = live;
            }
        }

        private void UpdateTempo()
        {
            if (_bpmManager == null) return;

            if (_bpmLabel != null) _bpmLabel.text = _bpmManager.CurrentBpm.ToString("0.0", CultureInfo.InvariantCulture);
            var beat = (int)System.Math.Floor(_bpmManager.Beat);
            if (beat == _lastBeat || _beats == null) return;

            _lastBeat = beat;
            _beats.SetBeat(beat);
        }
    }
}
