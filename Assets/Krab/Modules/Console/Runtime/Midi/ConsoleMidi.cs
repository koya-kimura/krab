using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.ApcMiniMk2;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Console.Midi
{
    /// <summary>
    /// Puts console actions on Common's MIDI bindings: triggers become OneShot actions and parameters Float actions,
    /// so bindings are saved by MidiBindingManager like any other, apart for each controller. Adds an APC mini mk2
    /// panel (8 pages from the side buttons, 8×8 pads, 9 faders) and an MPD218 panel (pad banks A–C and knob banks
    /// 1–3 apart, as the hardware switches them separately), each showing whether its controller is plugged in.
    /// Right-click a pad, knob or fader there to rename it or to learn: the next UI element clicked (marked with
    /// ConsoleBind) is bound to it. Without MIDI in the scene the on-screen pads call the trigger bound to them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class ConsoleMidi : MonoBehaviour
    {
        public const string PadsPanelId = "mpd";
        public const string ApcPanelId = "apc";

        private const string LabelPrefsPrefix = "Krab.Console.Midi.Label.";

        [SerializeField, Tooltip("Prefix of binding ids; keep it unique per scene so saved bindings do not collide.")]
        private string _idPrefix = "Console.";
        [SerializeField] private bool _registerPanels = true;

        private readonly List<ConsoleMidiAction> _actions = new();
        private ConsoleRoot _console;
        private MidiBindingManager _bindings;
        private Mpd218InputAdapter _mpd218;
        private IApcMiniMk2Surface _apc;
        private IMidiConnections _connections;
        private bool _apcConnected;
        private bool _mpd218Connected;
        private bool _attached;

        private void Awake()
        {
            _console = GetComponent<ConsoleRoot>();
            if (!_registerPanels || !_console) return;

            _console.Register(new ApcMiniMk2Panel(this));
            _console.Register(new Mpd218Panel(this));
        }

        // Registered after Awake so actions added by other components' Awake are bound too.
        private void Start()
        {
            _attached = true;
            ListenForLearn();
            if (_connections != null)
            {
                _apcConnected = _connections.IsInputConnected(MidiDeviceKind.ApcMiniMk2);
                _mpd218Connected = _connections.IsInputConnected(MidiDeviceKind.Mpd218);
                _connections.Changed += OnConnectionsChanged;
            }

            if (_bindings == null) return;

            _bindings.BindingChanged += OnBindingChanged;
            foreach (var action in _actions) Attach(action);
            LoadChains();
            Changed?.Invoke();
        }

        private void Update()
        {
            if (_bindings != null && _attached) UpdateChains();
        }

        private void OnDestroy()
        {
            StopListeningForLearn();
            if (_connections != null) _connections.Changed -= OnConnectionsChanged;
            if (_bindings == null || !_attached) return;

            _bindings.BindingChanged -= OnBindingChanged;
            foreach (var action in _actions.Where(action => !action.IsExternal)) _bindings.UnregisterAction(action.Id);
        }

        /// <summary>Raised when an action, label or binding changed.</summary>
        public event Action Changed;

        /// <summary>Raised when MIDI (or an on-screen pad) fires a trigger or turns a knob.</summary>
        public event Action<ConsoleMidiAction> Received;

        public bool HasMidi => _bindings != null;

        /// <summary>The APC mini mk2's input, pages and faders; null without MIDI in the scene.</summary>
        public IApcMiniMk2Surface Apc => _apc;

        /// <summary>The controller's input is plugged in now.</summary>
        public bool IsConnected(MidiDeviceKind device) => _connections != null && _connections.IsInputConnected(device);

        /// <summary>The APC mini mk2's LEDs can be sent (its output port is open).</summary>
        public bool IsApcLedConnected => _connections is { IsOutputConnected: true };
        public IReadOnlyList<ConsoleMidiAction> Actions => _actions;

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMpd218Surface mpd218,
            [Nullable] IApcMiniMk2Surface apc, [Nullable] IMidiConnections connections)
        {
            _bindings = midi?.Bindings;
            _mpd218 = mpd218?.Adapter;
            _apc = apc;
            _connections = connections;
        }

        /// <summary>
        /// A pad action. defaultNote is bound when nothing was learned yet (see Mpd218.GetPadNote). Its pads light in
        /// its color, bright while isOn says so (see <see cref="SetLight"/>).
        /// </summary>
        public ConsoleMidiAction RegisterTrigger(string id, string label, Color color, Action press, int? defaultNote = null,
            Func<bool> isOn = null)
        {
            var control = defaultNote.HasValue ? Mpd218.CreateNoteControl(defaultNote.Value) : (MidiControl?)null;
            var action = Add(new ConsoleMidiAction(_idPrefix + id, label, color, press, null, control));
            SetLight(action.Id, isOn);
            return action;
        }

        /// <summary>
        /// A pad action its owner already registered on Common's MIDI (a OneShot under bindingId, without prefix).
        /// The console shows its label on the pads and lets Learn bind it; mark the UI with ConsoleBind.Trigger(element, bindingId).
        /// </summary>
        public ConsoleMidiAction RegisterExternalTrigger(string bindingId, string label, Color? color = null,
            Func<bool> isOn = null)
        {
            var existing = _actions.FirstOrDefault(action => action.IsExternal && action.Id == bindingId);
            // The same id may be marked twice (a panel and the vault): the one that knows the state lights it.
            if (existing != null)
            {
                if (isOn != null) SetLight(bindingId, isOn, color);
                return existing;
            }

            var action = Add(new ConsoleMidiAction(bindingId, label, color ?? ConsolePalette.Foreground, null, null, null,
                true));
            SetLight(bindingId, isOn, color);
            return action;
        }

        /// <summary>
        /// Lights the action's pads (APC mini mk2 LEDs, the MPD218 simulator) in its color (or the one given): bright
        /// while isOn says so or the pad is held, dim otherwise.
        /// </summary>
        public void SetLight(string bindingId, Func<bool> isOn = null, Color? color = null)
        {
            if (_bindings == null) return;

            RememberLight(bindingId, isOn);
            var action = _actions.FirstOrDefault(candidate => candidate.Id == bindingId);
            _bindings.SetLedSource(bindingId, color ?? action?.Color ?? ConsolePalette.Foreground, isOn);
        }

        /// <summary>A knob action. defaultCc is bound when nothing was learned yet (see Mpd218.GetKnobCc).</summary>
        public ConsoleMidiAction RegisterParameter(ConsoleParameter parameter, int? defaultCc = null, string label = null,
            Color? color = null)
        {
            if (parameter == null) throw new ArgumentNullException(nameof(parameter));

            // A knob turns over the range set on the slider, even before the slider is shown.
            ParameterRanges.Apply(parameter);
            var control = defaultCc.HasValue ? Mpd218.CreateCcControl(defaultCc.Value) : (MidiControl?)null;
            return Add(new ConsoleMidiAction(_idPrefix + parameter.Id, label ?? parameter.Label,
                color ?? ConsolePalette.Accent, null, parameter, control));
        }

        /// <summary>Where the action is on the controller; the default (MPD218) control without MIDI in the scene.</summary>
        public MidiControl? GetControl(ConsoleMidiAction action, MidiDeviceKind device)
        {
            if (_bindings != null) return _bindings.GetControl(action.Id, device);

            return action.DefaultControl is { } control && control.Device == device ? control : null;
        }

        /// <summary>The action now on the control (of the control's device), if any.</summary>
        public ConsoleMidiAction Find(MidiControl control) =>
            _actions.FirstOrDefault(action => GetControl(action, control.Device) == control);

        public ConsoleMidiAction FindByNote(int note) => Find(Mpd218.CreateNoteControl(note));

        public ConsoleMidiAction FindByCc(int cc) => Find(Mpd218.CreateCcControl(cc));

        public static string Describe(MidiControl? control)
        {
            if (!control.HasValue) return "—";

            return control.Value.Device == MidiDeviceKind.Mpd218
                ? Mpd218.Describe(control.Value)
                : ApcMiniMk2.Describe(control.Value);
        }

        /// <summary>Plays the note as if the MPD218 sent it, so Learn and bindings behave as with the hardware.</summary>
        public void PressNote(int note)
        {
            if (_mpd218 != null)
            {
                _mpd218.OnNoteOn(note, 1f);
                _mpd218.OnNoteOff(note);
                return;
            }

            var action = FindByNote(note);
            if (action is { IsTrigger: true }) Fire(action);
        }

        /// <summary>Plays a pad of the APC mini mk2's current page as if the hardware sent it.</summary>
        public void PressApcPad(int x, int y)
        {
            var note = ApcMiniMk2.GetPadNote(x, y);
            if (_apc != null)
            {
                _apc.Adapter.OnNoteOn(note, 1f);
                _apc.Adapter.OnNoteOff(note);
                return;
            }

            var action = Find(ApcMiniMk2.CreatePadControl(0, x, y));
            if (action is { IsTrigger: true }) Fire(action);
        }

        /// <summary>Turns to a page of the APC mini mk2 as its side button does.</summary>
        public void SelectApcPage(int page) => _apc?.Adapter.OnNoteOn(ApcMiniMk2.PageButtonFirst + page, 1f);

        /// <summary>Moves an APC mini mk2 fader as the hardware does (0–1).</summary>
        public void MoveApcFader(int index, float value) =>
            _apc?.Adapter.OnControlChange(ApcMiniMk2.FaderCcFirst + index, value);

        /// <summary>Empty text or the default label clears the override.</summary>
        /// <summary>The APC mini mk2 color picked for the action's pads (ApcMiniMk2LedPalette.Entries), or -1.</summary>
        public int GetLedChoice(ConsoleMidiAction action) =>
            action == null || _bindings == null ? -1 : _bindings.GetLedChoice(action.Id);

        /// <summary>Lights the action's pads in a color of the palette (-1 for the action's own); saved with Save.</summary>
        public void SetLedChoice(ConsoleMidiAction action, int choice)
        {
            if (action == null || _bindings == null) return;

            _bindings.SetLedChoice(action.Id, choice);
            Changed?.Invoke();
        }

        /// <summary>The color the action's pad shows: the picked LED color, or the action's own.</summary>
        public Color PadColor(ConsoleMidiAction action)
        {
            // A row shows the color of its step now.
            if (action.IsChain && ChainColor(action) is { } chainColor) return chainColor;

            var choice = GetLedChoice(action);
            var entries = ApcMiniMk2LedPalette.Entries;
            return choice >= 0 && choice < entries.Count ? entries[choice].Color : action.Color;
        }

        public void SetLabel(ConsoleMidiAction action, string label)
        {
            // A row is named by its triggers.
            if (action == null || action.IsChain) return;

            _chainsDirty = true;
            label = label?.Trim();
            if (string.IsNullOrEmpty(label) || label == action.DefaultLabel)
            {
                ConsoleStore.Delete(LabelPrefsPrefix + action.Id);
                action.Label = action.DefaultLabel;
            }
            else
            {
                ConsoleStore.SetString(LabelPrefsPrefix + action.Id, label);
                action.Label = label;
            }

            Changed?.Invoke();
        }

        public void Unbind(ConsoleMidiAction action, MidiDeviceKind device) => _bindings?.Unbind(action.Id, device);

        private ConsoleMidiAction Add(ConsoleMidiAction action)
        {
            if (_actions.Any(existing => existing.Id == action.Id))
                throw new InvalidOperationException($"{nameof(ConsoleMidi)}: '{action.Id}' is already registered.");

            _chainsDirty = true;

            var saved = ConsoleStore.GetString(LabelPrefsPrefix + action.Id, null);
            if (!string.IsNullOrEmpty(saved)) action.Label = saved;
            _actions.Add(action);
            if (_attached && _bindings != null) Attach(action);
            Changed?.Invoke();
            return action;
        }

        private void Attach(ConsoleMidiAction action)
        {
            if (action.IsExternal) return;

            if (action.IsTrigger)
            {
                var pressed = new Param<bool>(false);
                pressed.Changed += down =>
                {
                    if (down) Fire(action);
                };
                _bindings.RegisterOneShot(action.Id, pressed);
            }
            else
            {
                // -1 so the first message always applies, even a 0.
                var value = new Param<float>(-1f);
                value.Changed += normalized =>
                {
                    if (normalized < 0f) return;

                    action.Parameter.SetNormalized(normalized, ParameterSource.Midi);
                    Received?.Invoke(action);
                };
                _bindings.RegisterFloat(action.Id, value);
            }

            // A cleared binding comes back on the next run: the repository does not tell "cleared" from "never set".
            if (action.DefaultControl is { } control && _bindings.GetControl(action.Id, control.Device) == null)
            {
                _bindings.Bind(action.Id, control);
            }
        }

        private void Fire(ConsoleMidiAction action)
        {
            // A row logs the trigger it plays instead.
            if (_console && !action.IsChain) _console.Log.Add("midi", $"→ {action.Label}");
            action.Press?.Invoke();
            Received?.Invoke(action);
        }

        // Plugging a controller in or out is logged and redraws the panels' connection marks.
        private void OnConnectionsChanged()
        {
            LogConnection(MidiDeviceKind.ApcMiniMk2, ApcMiniMk2.ProductName, ref _apcConnected);
            LogConnection(MidiDeviceKind.Mpd218, Mpd218.ProductName, ref _mpd218Connected);
            Changed?.Invoke();
        }

        private void LogConnection(MidiDeviceKind device, string name, ref bool was)
        {
            var now = _connections.IsInputConnected(device);
            if (now == was) return;

            was = now;
            if (_console) _console.Log.Add("midi", now ? $"{name} をつないだ" : $"{name} が外れた");
        }

        private void OnBindingChanged(string id)
        {
            if (_actions.Any(action => action.Id == id)) Changed?.Invoke();
        }
    }
}
