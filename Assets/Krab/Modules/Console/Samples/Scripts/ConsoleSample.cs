using System.Collections.Generic;
using Krab.Console.Midi;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Krab.Console.Samples
{
    /// <summary>
    /// Rebuilds the HTML mock (Shows/2612_shirt-meets-lausbub/Docs/UIMock) with the Console library and dummy data,
    /// driving a small primitive stage through a program camera. Keys: 1–4 world, T tap, B blackout, Space cut.
    /// </summary>
    public sealed partial class ConsoleSample : MonoBehaviour
    {
        private const float ShowSeconds = 30f * 60f;
        private const float TapTimeoutSeconds = 2f;

        [SerializeField] private Camera _programCamera;
        [SerializeField] private Transform _subject;
        [SerializeField] private Vector2Int _programResolution = new(1280, 720);

        private readonly List<float> _tapTimes = new();
        private ConsoleRoot _console;
        private ConsoleMidi _midi;
        private RenderTexture _programTexture;
        private float _bpm = 128f;
        private double _beatOrigin;
        private int _lastBeat = -1;
        private bool _timerRunning;
        private float _elapsedSeconds;
        private int _world;
        private int _shot;
        private Pose _shotFrom;
        private float _shotStartTime;
        private float _shotBlendSeconds;
        private bool _blackout;
        private float _fpsTime;
        private int _fpsFrames;

        private void Awake()
        {
            _console = GetComponent<ConsoleRoot>();
            _midi = GetComponent<ConsoleMidi>();
            CreateParameters();
            _programTexture = new RenderTexture(_programResolution.x, _programResolution.y, 24) { name = "Console Sample Program" };
            if (_programCamera) _programCamera.targetTexture = _programTexture;
            else Debug.LogError($"{nameof(ConsoleSample)} requires a program {nameof(Camera)}.", this);

            if (!_console)
            {
                Debug.LogError($"{nameof(ConsoleSample)} requires {nameof(ConsoleRoot)}.", this);
                return;
            }

            RegisterPanels();
            RegisterBarItems();
            if (_midi) RegisterMidi();
        }

        private void Start()
        {
            _beatOrigin = Time.timeAsDouble;
            SetWorld(0, "init");
            SetShot(0, true, "init");
            Log("ui", "Console sample ready — drag panel headers to rearrange");
        }

        private void Update()
        {
            UpdateBeat();
            UpdateTimer();
            UpdateKeyboard();
            UpdateCamera();
            UpdateFps();
        }

        private void OnDestroy()
        {
            if (_programCamera) _programCamera.targetTexture = null;
            if (!_programTexture) return;

            _programTexture.Release();
            Destroy(_programTexture);
        }

        private void UpdateBeat()
        {
            var beat = (int)((Time.timeAsDouble - _beatOrigin) * _bpm / 60.0);
            if (beat == _lastBeat) return;

            _lastBeat = beat;
            _beats?.SetBeat(beat);
        }

        private void UpdateTimer()
        {
            if (_timerRunning) _elapsedSeconds = Mathf.Min(ShowSeconds, _elapsedSeconds + Time.deltaTime);
            var remain = Mathf.Max(0f, ShowSeconds - _elapsedSeconds);
            if (_timerLabel != null) _timerLabel.text = $"{(int)(remain / 60):00}:{(int)(remain % 60):00}";

            var minutes = _elapsedSeconds / 60f;
            for (var index = 0; index < Worlds.Length && index < _worldCards.Count; index++)
            {
                var world = Worlds[index];
                _worldCards[index].SetProgress((minutes - world.FromMinute) / (world.ToMinute - world.FromMinute));
            }
        }

        private void UpdateKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || (_console && _console.IsTyping)) return;

            if (keyboard.digit1Key.wasPressedThisFrame) SetWorld(0, "key");
            if (keyboard.digit2Key.wasPressedThisFrame) SetWorld(1, "key");
            if (keyboard.digit3Key.wasPressedThisFrame) SetWorld(2, "key");
            if (keyboard.digit4Key.wasPressedThisFrame) SetWorld(3, "key");
            if (keyboard.tKey.wasPressedThisFrame) Tap();
            if (keyboard.bKey.wasPressedThisFrame) ToggleBlackout("key");
            if (keyboard.spaceKey.wasPressedThisFrame) SetShot((_shot + 1) % Shots.Length, true, "key");
        }

        private void UpdateCamera()
        {
            if (!_programCamera || !_subject) return;

            var target = ShotPose(_shot, Time.time);
            var blend = _shotBlendSeconds <= 0f ? 1f : Mathf.Clamp01((Time.time - _shotStartTime) / _shotBlendSeconds);
            var eased = blend * blend * (3f - 2f * blend);
            var position = Vector3.Lerp(_shotFrom.position, target.position, eased);
            var rotation = Quaternion.Slerp(_shotFrom.rotation, target.rotation, eased);

            var shake = (float)_handheld.Value;
            if (shake > 0f)
            {
                var time = Time.time * 1.3f;
                rotation *= Quaternion.Euler((Mathf.PerlinNoise(time, 0f) - 0.5f) * 4f * shake,
                    (Mathf.PerlinNoise(0f, time) - 0.5f) * 4f * shake, 0f);
            }

            _programCamera.transform.SetPositionAndRotation(position, rotation);
            _programCamera.fieldOfView = Mathf.Clamp(40f * (float)_zoom.Value, 5f, 120f);

            var master = (float)_master.Value;
            if (_previewPanel != null) _previewPanel.Tint = new Color(master, master, master, 1f);
        }

        private void UpdateFps()
        {
            _fpsFrames++;
            _fpsTime += Time.unscaledDeltaTime;
            if (_fpsTime < 0.5f) return;

            if (_fpsStatus != null) _fpsStatus.Text = $"{Mathf.RoundToInt(_fpsFrames / _fpsTime)} fps";
            _fpsFrames = 0;
            _fpsTime = 0f;
        }

        private void SetWorld(int index, string source)
        {
            _world = Mathf.Clamp(index, 0, Worlds.Length - 1);
            var world = Worlds[_world];
            if (_programCamera) _programCamera.backgroundColor = world.Sky;
            RenderSettings.fogColor = world.Sky;

            for (var card = 0; card < _worldCards.Count; card++)
            {
                var live = card == _world;
                var next = card == (_world + 1) % Worlds.Length;
                _worldCards[card].Selected = live;
                if (live) _worldCards[card].SetBadge("LIVE", ConsolePalette.Error, Color.white);
                else if (next) _worldCards[card].SetBadge("NEXT");
                else _worldCards[card].SetBadge(null);
            }

            if (_worldLabel != null) _worldLabel.text = world.Name;
            if (_worldStatus != null) _worldStatus.Text = "World: " + world.Name;
            if (source != "init") Log(source, $"world → {world.Name} ({_joinMode})");
        }

        private void SetShot(int index, bool cut, string source)
        {
            _shotFrom = _programCamera ? new Pose(_programCamera.transform.position, _programCamera.transform.rotation) : default;
            _shot = index;
            _shotStartTime = Time.time;
            _shotBlendSeconds = cut ? 0f : (float)_blendSeconds.Value;
            for (var card = 0; card < _shotCards.Count; card++) _shotCards[card].Selected = card == index;
            if (_shotLabel != null) _shotLabel.text = Shots[index];
            if (source != "init") Log(source, $"shot → {Shots[index]} {(cut ? "(カット)" : $"(移る {_blendSeconds.FormattedValue})")}");
        }

        private Pose ShotPose(int index, float time)
        {
            var center = _subject.position + Vector3.up * 1.2f;
            Vector3 position = Shots[index] switch
            {
                "Low" => center + new Vector3(0.6f, -1.0f, -3.2f),
                "Truck" => center + new Vector3(Mathf.Sin(time * 0.4f) * 4f, 0.3f, -5f),
                "Canopy" => center + new Vector3(0.5f, 7f, -2.5f),
                "Orbit" => center + new Vector3(Mathf.Sin(time * 0.5f) * 6f, 1.2f, Mathf.Cos(time * 0.5f) * 6f),
                _ => center + new Vector3(0f, 0.4f, -6f),
            };
            return new Pose(position, Quaternion.LookRotation(center - position, Vector3.up));
        }

        private void Tap()
        {
            var now = Time.unscaledTime;
            _tapTimes.RemoveAll(time => now - time > TapTimeoutSeconds);
            _tapTimes.Add(now);
            if (_tapTimes.Count >= 2) SetBpm(60f * (_tapTimes.Count - 1) / (_tapTimes[^1] - _tapTimes[0]));
            _beatOrigin = Time.timeAsDouble;
            Log("key", $"tap → {_bpm:0.0} BPM");
        }

        private void SetBpm(float bpm)
        {
            _bpm = Mathf.Clamp(bpm, 40f, 240f);
            if (_bpmLabel != null) _bpmLabel.text = _bpm.ToString("0.0");
        }

        private void ToggleBlackout(string source)
        {
            _blackout = !_blackout;
            if (_previewPanel != null) _previewPanel.Veiled = _blackout;
            if (_blackoutButton != null) ConsoleUi.SetOn(_blackoutButton, _blackout);
            Log(source, $"blackout {(_blackout ? "ON" : "off")}");
        }

        private void Log(string source, string message)
        {
            if (_console) _console.Log.Add(source, message);
        }
    }
}
