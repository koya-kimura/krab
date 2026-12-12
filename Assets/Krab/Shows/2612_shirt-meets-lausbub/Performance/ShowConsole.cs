using System.Collections.Generic;
using System.Linq;
using Krab.Common.Output;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.Console.Midi;
using Krab.Console.Settings;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using Krab.Shows.ShirtMeetsLausbub.World;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using Krab.TypeLayout.Performance;
using PrefsGUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    /// <summary>
    /// The show's console: the program preview, worlds, camera shots and BPM for performing, and the settings of
    /// every <see cref="ISettingsTarget"/> in the scene in place of the settings window: a few in Live, all in 保管庫.
    /// Settings are built at Start, so their MIDI pads and learned knobs work before a panel is opened.
    /// Save writes PrefsGUI (also Cmd/Ctrl+S); F1–F3 switch the Perform / Bind / Tune layouts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class ShowConsole : MonoBehaviour
    {
        // The program alone on the whole screen; D puts it on and back.
        private const string PreviewPreset = "Preview";
        private const string ShuffleShotMidiId = "World.Arbor.Camera.Shuffle";
        private const string ShuffleLitShotMidiId = "World.Arbor.Camera.Lit Shuffle";
        private const string NextShotMidiId = "World.Arbor.Camera.Next";
        private const string ShotMidiPrefix = "World.Arbor.Camera.Shot.";
        private const string JumpMidiId = "World.Arbor.Camera.Jump";
        private const string FreezeMidiId = "World.Arbor.Camera.Freeze";
        private const string TapTempoMidiId = "Tempo.Tap";
        private const string RollResetMidiId = "World.Arbor.Camera.Roll Reset";
        private const string ZoneMidiPrefix = "World.Zones.Zone.";
        private const string CutWorldMidiId = "World.Zones.Cut Next";
        private const float FpsSmoothing = 0.1f;

        private static readonly Color[] ZoneColors =
        {
            ConsolePalette.Foreground, ConsolePalette.Orange, ConsolePalette.Cyan, ConsolePalette.Green
        };

        private ConsoleRoot _console;
        private ConsoleMidi _midi;
        private WorldZones _zones;
        private IBPMManager _bpmManager;
        private IOutputTextureContainer _output;
        private ConsoleSettingsUi _ui;
        private float _fps;
        private ShowFrameRate _frameRate;
        private TapTempoController _tapTempo;

        private void Awake()
        {
            _console = GetComponent<ConsoleRoot>();
            _midi = GetComponent<ConsoleMidi>();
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
            UpdateLights();
            UpdateLightStage();
            UpdateStatus();
        }

        private void OnDestroy()
        {
            Paused = false;
            if (_lightStage) LeaveLightStage();
            if (_output != null) _output.TextureChanged -= OnTextureChanged;
            DisposeCredits();
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, IEnumerable<IOutputTextureContainer> outputs,
            IEnumerable<ISettingsTarget> settingsTargets, [Nullable] WorldZones zones,
            [Nullable] WorldLayerEffects effects, [Nullable] TypeLayoutPerformance type)
        {
            _bpmManager = bpmManager;
            _output = outputs?.FirstOrDefault();
            _settingsTargets = settingsTargets;
            _zones = zones;
            _effects = effects;
            _type = type;
            AddCredits(type);
        }

        private void UpdateKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || (_console && _console.IsTyping)) return;

            var modifier = keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed ||
                           keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (modifier && keyboard.sKey.wasPressedThisFrame) Save();
            // The parts' size: ⌘ = (or ⌘ ;, as on a JIS keyboard, or the keypad's +) larger, ⌘ - smaller, ⌘ 0 back.
            if (modifier && _console)
            {
                if (keyboard.equalsKey.wasPressedThisFrame || keyboard.semicolonKey.wasPressedThisFrame ||
                    keyboard.numpadPlusKey.wasPressedThisFrame) _console.ZoomIn();
                if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
                    _console.ZoomOut();
                if (keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame)
                    _console.ResetZoom();
            }
            if (keyboard.f1Key.wasPressedThisFrame) ApplyLayout("Perform");
            if (keyboard.f2Key.wasPressedThisFrame) ApplyLayout("Bind");
            if (keyboard.f3Key.wasPressedThisFrame) ApplyLayout("Tune");
            if (keyboard.f4Key.wasPressedThisFrame) ApplyLayout("Light");
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) TapTempo();
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                ColorPopup.Close();
                PadEditor.Close();
                RangePopup.Close();
            }
            if (!modifier && keyboard.pKey.wasPressedThisFrame) Paused = !Paused;
            if (!modifier && keyboard.dKey.wasPressedThisFrame && _console) _console.TogglePreset(PreviewPreset, true);
            if (modifier && keyboard.fKey.wasPressedThisFrame) OpenVaultSearch();
        }

        // The 保管庫 on the screen (Tune when it is not), the keyboard in its search field.
        private void OpenVaultSearch()
        {
            if (!_console || _settings == null) return;

            if (_console.Layout != null && !_console.Layout.Contains(ConsoleSettingsPanels.VaultId)) ApplyLayout("Tune");
            _console.ShowPanel(ConsoleSettingsPanels.VaultId);
            _settings.FocusSearch();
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
