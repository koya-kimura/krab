using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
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
            _console.Register(new ConsolePanel("live", "Live", CreateLive, "◇"));
            _console.Register(new ConsolePanel("settings", "保管庫", CreateVault, "≡"));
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
                var card = new SelectCard(ZoneName(zone), ZoneColor(zone), $"{zone + 1}");
                card.Clicked += _ => _zones.Select(zone);
                MarkTrigger(card, ZoneMidiPrefix + zone, $"World {ZoneName(zone)}");
                _worldCards.Add(card);
            }

            var next = ConsoleUi.Button("次の世界", () => _zones.Next());
            MarkTrigger(next, NextWorldMidiId, "Next World");
            return ConsoleUi.Stack(ConsoleUi.CardGrid(_worldCards.ToArray()), next);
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
                _shotCards.Add(card);
            }

            var next = ConsoleUi.Button("次のショット", rig.Next);
            MarkTrigger(next, ShotMidiId, "Next Shot");
            return ConsoleUi.Stack(ConsoleUi.CardGrid(_shotCards.ToArray()), next);
        }

        private VisualElement CreateTempo()
        {
            var readout = ConsoleUi.Readout(out _bpmLabel, "BPM");
            _beats = new BeatIndicator();
            return ConsoleUi.Group(ConsoleUi.IconButton("−", () => NudgeBpm(-BpmStep), "BPM −1"), readout,
                ConsoleUi.IconButton("+", () => NudgeBpm(BpmStep), "BPM +1"), _beats);
        }

        private void MarkTrigger(VisualElement element, string midiId, string label)
        {
            ConsoleBind.Trigger(element, midiId);
            if (_midi) _midi.RegisterExternalTrigger(midiId, label);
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
