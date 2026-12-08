using System.Collections.Generic;
using System.Linq;
using Krab.Common.Output;
using Krab.Common.Timing;
using Krab.Console.Midi;
using Krab.Console.Prefs;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World;
using PrefsGUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    /// <summary>
    /// The show's console: the program preview, worlds, camera shots and BPM for performing, and the settings of
    /// every <see cref="IConsoleSettings"/> in the scene in place of the RosettaUI window: a few in Live, all in 保管庫.
    /// Settings are built at Start, so their MIDI pads and learned knobs work before a panel is opened.
    /// Save writes PrefsGUI (also Cmd/Ctrl+S); F1–F3 switch the Perform / Bind / Tune layouts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class ShowConsole : MonoBehaviour
    {
        private const string ShotMidiId = "World.Arbor.Camera.Next";
        private const string ShuffleShotMidiId = "World.Arbor.Camera.Shuffle";
        private const string JumpMidiId = "World.Arbor.Camera.Jump";
        private const string NextWorldMidiId = "World.Zones.Next";
        private const string ZoneMidiPrefix = "World.Zones.Zone.";
        private const float FpsSmoothing = 0.1f;

        private static readonly Color[] ZoneColors =
        {
            ConsolePalette.Foreground, ConsolePalette.Orange, ConsolePalette.Cyan, ConsolePalette.Green
        };

        [SerializeField] private ConsoleRoot _console;
        [SerializeField] private ConsoleMidi _midi;
        [SerializeField] private WorldZones _zones;

        private IBPMManager _bpmManager;
        private IOutputTextureContainer _output;
        private ConsoleSettingsUi _ui;
        private float _fps;
        private ShowFrameRate _frameRate;

        private void Awake()
        {
            if (!_console) _console = GetComponent<ConsoleRoot>();
            if (!_midi) _midi = GetComponent<ConsoleMidi>();
            _frameRate = GetComponent<ShowFrameRate>();
            _ui = new ConsoleSettingsUi(_midi);
            RegisterPanels();
        }

        private void Start()
        {
            BuildSettings();
            if (_output != null) _output.TextureChanged += OnTextureChanged;
            OnTextureChanged();
        }

        private void Update()
        {
            UpdateKeyboard();
            UpdateWorlds();
            UpdateShots();
            UpdateTempo();
            UpdateStatus();
        }

        private void OnDestroy()
        {
            if (_output != null) _output.TextureChanged -= OnTextureChanged;
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, IEnumerable<IOutputTextureContainer> outputs)
        {
            _bpmManager = bpmManager;
            _output = outputs?.FirstOrDefault();
        }

        private void UpdateKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || (_console && _console.IsTyping)) return;

            var modifier = keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed ||
                           keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (modifier && keyboard.sKey.wasPressedThisFrame) Save();
            if (keyboard.f1Key.wasPressedThisFrame) ApplyLayout("Perform");
            if (keyboard.f2Key.wasPressedThisFrame) ApplyLayout("Bind");
            if (keyboard.f3Key.wasPressedThisFrame) ApplyLayout("Tune");
        }

        private void ApplyLayout(string preset)
        {
            if (_console && _console.Presets.Any(candidate => candidate.Name == preset)) _console.ApplyPreset(preset);
        }

        private void Save()
        {
            Prefs.Save();
            if (_console) _console.Log.Add("ui", "settings saved");
        }

        private void UpdateStatus()
        {
            var delta = Time.unscaledDeltaTime;
            if (delta > 0f) _fps = Mathf.Lerp(_fps <= 0f ? 1f / delta : _fps, 1f / delta, FpsSmoothing);
            if (_fpsStatus != null)
            {
                var target = _frameRate ? _frameRate.FixedFrameRate : 0;
                _fpsStatus.Text = target > 0 ? $"{_fps:0} / {target} fps" : $"{_fps:0} fps";
            }
            if (_worldStatus != null && _zones && _zones.Zones.Length > 0)
                _worldStatus.Text = ZoneName(_zones.Current);
        }

        private void OnTextureChanged()
        {
            if (_program != null) _program.Texture = _output?.Texture;
        }

        private string ZoneName(int index)
        {
            var zone = _zones && index >= 0 && index < _zones.Zones.Length ? _zones.Zones[index] : null;
            return zone ? zone.DisplayName : $"Zone {index}";
        }

        private static Color ZoneColor(int index) => ZoneColors[index % ZoneColors.Length];
    }
}
