using System;
using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Common.Midi.Output;
using Krab.Common.Timing;
using Minis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnitySimpleContainer;

namespace Krab.Common.Midi.Input
{
    [RequireComponent(typeof(MidiOutput))]
    public sealed partial class MidiInputManager : MonoBehaviour, IMidiBindingProvider, IApcMiniMk2Surface,
        IMpd218Surface, IMidiConnections
    {
        private readonly Dictionary<MidiDevice, MidiDeviceKind> _subscribedDevices = new();
        private MidiBindingManager _bindings;
        private ApcMiniMk2InputAdapter _adapter;
        private Mpd218InputAdapter _mpd218Adapter;
        private ApcMiniMk2FaderModeController _faderModes;
        private MidiOutput _output;
        private IBPMManager _bpm;

        private void Awake()
        {
            _output = GetComponent<MidiOutput>();
            _ledOutput = new ApcMiniMk2OutputAdapter(_output);
            Bindings.BindingChanged += OnBindingChanged;
            Adapter.PageChanged += OnPageChanged;
        }

        private void Update()
        {
            var beatIndex = _bpm == null ? 0L : (long)Math.Floor(_bpm.Beat);
            Bindings.UpdateActions(Time.frameCount, beatIndex);
            FaderModes.SetBeat(beatIndex);
            UpdateDesiredLeds();
            FlushLeds();
        }

        private void OnEnable()
        {
            _refreshAllLeds = true;
            _output.ConnectionChanged += OnConnectionChanged;
            _output.Closing += TurnLedsOff;
            InputSystem.onDeviceChange += OnDeviceChange;
            foreach (var device in InputSystem.devices)
            {
                if (device is MidiDevice midi) Subscribe(midi);
            }
        }

        private void OnDisable()
        {
            // Lights left on would stay lit after Play stops or the app quits.
            TurnLedsOff();
            _output.Closing -= TurnLedsOff;
            _output.ConnectionChanged -= OnConnectionChanged;
            InputSystem.onDeviceChange -= OnDeviceChange;
            foreach (var midi in _subscribedDevices.Keys) UnsubscribeCallbacks(midi);

            _subscribedDevices.Clear();
            _mpd218Adapter?.ReleaseAllNotes();
            _bindings?.ReleaseTransientActions();
        }

        private void OnDestroy()
        {
            if (_bindings != null) _bindings.BindingChanged -= OnBindingChanged;
            if (_adapter != null) _adapter.PageChanged -= OnPageChanged;

            _adapter?.Dispose();
            _bindings?.Dispose();
        }

        public MidiBindingManager Bindings => _bindings ??= new MidiBindingManager();
        public ApcMiniMk2FaderModeController FaderModes => _faderModes ??= new ApcMiniMk2FaderModeController();
        public ApcMiniMk2InputAdapter Adapter => _adapter ??= new ApcMiniMk2InputAdapter(Bindings, FaderModes);
        public Mpd218InputAdapter Mpd218Adapter => _mpd218Adapter ??= new Mpd218InputAdapter(Bindings);
        Mpd218InputAdapter IMpd218Surface.Adapter => Mpd218Adapter;

        public bool IsOutputConnected => _output && _output.IsConnected;
        public string OutputPortName => IsOutputConnected ? _output.PortName : null;

        public event Action Changed;

        public bool IsInputConnected(MidiDeviceKind device) => _subscribedDevices.ContainsValue(device);

        [Inject]
        public void Construct(IBPMManager bpm)
        {
            _bpm = bpm;
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is not MidiDevice midi) return;

            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
                Subscribe(midi);
            else if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected)
                Unsubscribe(midi);
        }

        private void Subscribe(MidiDevice midi)
        {
            if (_subscribedDevices.ContainsKey(midi) || !TryGetDeviceKind(midi, out var kind)) return;

            _subscribedDevices.Add(midi, kind);
            midi.onWillNoteOn += OnNoteOn;
            midi.onWillNoteOff += OnNoteOff;
            midi.onWillControlChange += OnControlChange;
            Changed?.Invoke();
        }

        private void Unsubscribe(MidiDevice midi)
        {
            if (!_subscribedDevices.Remove(midi, out var kind)) return;

            UnsubscribeCallbacks(midi);
            if (kind == MidiDeviceKind.Mpd218) Mpd218Adapter.ReleaseAllNotes();
            Bindings.ReleaseTransientActions();
            Changed?.Invoke();
        }

        private void UnsubscribeCallbacks(MidiDevice midi)
        {
            midi.onWillNoteOn -= OnNoteOn;
            midi.onWillNoteOff -= OnNoteOff;
            midi.onWillControlChange -= OnControlChange;
        }

        private void OnNoteOn(MidiNoteControl note, float velocity)
        {
            if (GetSubscribedKind(note.device) == MidiDeviceKind.Mpd218)
                Mpd218Adapter.OnNoteOn(note.noteNumber, velocity);
            else
                Adapter.OnNoteOn(note.noteNumber, velocity);
        }

        private void OnNoteOff(MidiNoteControl note)
        {
            if (GetSubscribedKind(note.device) == MidiDeviceKind.Mpd218)
                Mpd218Adapter.OnNoteOff(note.noteNumber);
            else
                Adapter.OnNoteOff(note.noteNumber);
        }

        private void OnControlChange(MidiValueControl cc, float value)
        {
            if (GetSubscribedKind(cc.device) == MidiDeviceKind.Mpd218)
                Mpd218Adapter.OnControlChange(cc.controlNumber, value);
            else
                Adapter.OnControlChange(cc.controlNumber, value);
        }

        // Callbacks only arrive from subscribed devices, so the lookup always succeeds.
        private MidiDeviceKind GetSubscribedKind(InputDevice device)
        {
            return _subscribedDevices[(MidiDevice)device];
        }

        // Other MIDI devices are ignored so their notes never reach APC or MPD218 bindings.
        private static bool TryGetDeviceKind(MidiDevice midi, out MidiDeviceKind kind)
        {
            var product = midi.description.product;
            if (Mpd218.IsProduct(product))
            {
                kind = MidiDeviceKind.Mpd218;
                return true;
            }

            kind = MidiDeviceKind.ApcMiniMk2;
            return ApcMiniMk2.IsProduct(product);
        }
    }
}
