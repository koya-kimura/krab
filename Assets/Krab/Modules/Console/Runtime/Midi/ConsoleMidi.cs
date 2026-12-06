using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Devices.Mpd218;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Console.Midi
{
    /// <summary>
    /// Puts console actions on Common's MIDI bindings: triggers become OneShot actions and parameters Float actions,
    /// so bindings are saved by MidiBindingManager like any other. Adds an MPD218 panel (pad banks A–C and knob banks
    /// 1–3 apart, as the hardware switches them separately). Right-click a pad or knob there to rename it or to learn:
    /// the next UI element clicked (marked with ConsoleBind) is bound to it.
    /// Without MIDI in the scene the on-screen pads call the trigger registered with that default note.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class ConsoleMidi : MonoBehaviour
    {
        public const string PadsPanelId = "mpd";

        private const string LabelPrefsPrefix = "Krab.Console.Midi.Label.";
        private const MidiDeviceKind Device = MidiDeviceKind.Mpd218;

        [SerializeField] private ConsoleRoot _console;
        [SerializeField, Tooltip("Prefix of binding ids; keep it unique per scene so saved bindings do not collide.")]
        private string _idPrefix = "Console.";
        [SerializeField] private bool _registerPanels = true;

        private readonly List<ConsoleMidiAction> _actions = new();
        private MidiBindingManager _bindings;
        private Mpd218InputAdapter _mpd218;
        private bool _attached;

        private void Awake()
        {
            if (!_console) _console = GetComponent<ConsoleRoot>();
            if (!_registerPanels || !_console) return;

            _console.Register(new Mpd218Panel(this));
        }

        // Registered after Awake so actions added by other components' Awake are bound too.
        private void Start()
        {
            _attached = true;
            ListenForLearn();
            if (_bindings == null) return;

            _bindings.BindingChanged += OnBindingChanged;
            foreach (var action in _actions) Attach(action);
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            StopListeningForLearn();
            if (_bindings == null || !_attached) return;

            _bindings.BindingChanged -= OnBindingChanged;
            foreach (var action in _actions.Where(action => !action.IsExternal)) _bindings.UnregisterAction(action.Id);
        }

        /// <summary>Raised when an action, label or binding changed.</summary>
        public event Action Changed;

        /// <summary>Raised when MIDI (or an on-screen pad) fires a trigger or turns a knob.</summary>
        public event Action<ConsoleMidiAction> Received;

        public bool HasMidi => _bindings != null;
        public IReadOnlyList<ConsoleMidiAction> Actions => _actions;

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMpd218Surface mpd218)
        {
            _bindings = midi?.Bindings;
            _mpd218 = mpd218?.Adapter;
        }

        /// <summary>A pad action. defaultNote is bound when nothing was learned yet (see Mpd218.GetPadNote).</summary>
        public ConsoleMidiAction RegisterTrigger(string id, string label, Color color, Action press, int? defaultNote = null)
        {
            var control = defaultNote.HasValue ? Mpd218.CreateNoteControl(defaultNote.Value) : (MidiControl?)null;
            return Add(new ConsoleMidiAction(_idPrefix + id, label, color, press, null, control));
        }

        /// <summary>
        /// A pad action its owner already registered on Common's MIDI (a OneShot under bindingId, without prefix).
        /// The console shows its label on the pads and lets Learn bind it; mark the UI with ConsoleBind.Trigger(element, bindingId).
        /// </summary>
        public ConsoleMidiAction RegisterExternalTrigger(string bindingId, string label, Color? color = null)
        {
            var existing = _actions.FirstOrDefault(action => action.IsExternal && action.Id == bindingId);
            return existing ?? Add(new ConsoleMidiAction(bindingId, label, color ?? ConsolePalette.Foreground, null, null,
                null, true));
        }

        /// <summary>A knob action. defaultCc is bound when nothing was learned yet (see Mpd218.GetKnobCc).</summary>
        public ConsoleMidiAction RegisterParameter(ConsoleParameter parameter, int? defaultCc = null, string label = null,
            Color? color = null)
        {
            if (parameter == null) throw new ArgumentNullException(nameof(parameter));

            var control = defaultCc.HasValue ? Mpd218.CreateCcControl(defaultCc.Value) : (MidiControl?)null;
            return Add(new ConsoleMidiAction(_idPrefix + parameter.Id, label ?? parameter.Label,
                color ?? ConsolePalette.Accent, null, parameter, control));
        }

        public MidiControl? GetControl(ConsoleMidiAction action) =>
            _bindings != null ? _bindings.GetControl(action.Id, Device) : action.DefaultControl;

        /// <summary>The action now on the control, if any.</summary>
        public ConsoleMidiAction Find(MidiControl control) =>
            _actions.FirstOrDefault(action => GetControl(action) == control);

        public ConsoleMidiAction FindByNote(int note) => Find(Mpd218.CreateNoteControl(note));

        public ConsoleMidiAction FindByCc(int cc) => Find(Mpd218.CreateCcControl(cc));

        public static string Describe(MidiControl? control) => control.HasValue ? Mpd218.Describe(control.Value) : "—";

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

        /// <summary>Empty text or the default label clears the override.</summary>
        public void SetLabel(ConsoleMidiAction action, string label)
        {
            label = label?.Trim();
            if (string.IsNullOrEmpty(label) || label == action.DefaultLabel)
            {
                PlayerPrefs.DeleteKey(LabelPrefsPrefix + action.Id);
                action.Label = action.DefaultLabel;
            }
            else
            {
                PlayerPrefs.SetString(LabelPrefsPrefix + action.Id, label);
                action.Label = label;
            }

            Changed?.Invoke();
        }

        public void Unbind(ConsoleMidiAction action) => _bindings?.Unbind(action.Id, Device);

        public void ResetBinding(ConsoleMidiAction action)
        {
            if (_bindings == null) return;

            if (action.DefaultControl is { } control) _bindings.Bind(action.Id, control);
            else _bindings.Unbind(action.Id, Device);
        }

        private ConsoleMidiAction Add(ConsoleMidiAction action)
        {
            if (_actions.Any(existing => existing.Id == action.Id))
                throw new InvalidOperationException($"{nameof(ConsoleMidi)}: '{action.Id}' is already registered.");

            var saved = PlayerPrefs.GetString(LabelPrefsPrefix + action.Id, null);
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
            if (action.DefaultControl is { } control && _bindings.GetControl(action.Id, Device) == null)
            {
                _bindings.Bind(action.Id, control);
            }
        }

        private void Fire(ConsoleMidiAction action)
        {
            if (_console) _console.Log.Add("midi", $"{Describe(GetControl(action))} → {action.Label}");
            action.Press?.Invoke();
            Received?.Invoke(action);
        }

        private void OnBindingChanged(string id)
        {
            if (_actions.Any(action => action.Id == id)) Changed?.Invoke();
        }
    }
}
