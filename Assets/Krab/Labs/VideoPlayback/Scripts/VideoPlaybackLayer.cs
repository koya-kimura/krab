using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Klak.Hap;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Labs.VideoPlayback
{
    /// <summary>
    /// Plays one HAP clip on this overlay camera. The playhead is driven here (free speed or locked to the beat,
    /// reverse, cue points) and handed to a <see cref="HapPlayer"/> every frame.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Video Playback")]
    public sealed partial class VideoPlaybackLayer : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Labs/VideoPlayback";
        private const string FolderName = "Labs/VideoPlayback";
        private const string MidiPrefix = "Labs.VideoPlayback.";
        private const int CueCount = 8;

        private static readonly int VideoId = Shader.PropertyToID("_Video");
        private static readonly int FitId = Shader.PropertyToID("_Fit");

        // Referenced so player builds include the shader.
        [SerializeField] private Shader _shader;

        private readonly PrefsString _clipName = new("VideoPlayback Clip", string.Empty);
        private readonly PrefsString _externalFolder = new("VideoPlayback External Folder", string.Empty);
        private readonly PrefsBool _syncToBeat = new("VideoPlayback Sync To Beat", true);
        private readonly PrefsFloat _loopBeats = new("VideoPlayback Loop Beats", 8f);
        private readonly PrefsFloat _speed = new("VideoPlayback Speed", 1f);
        private readonly PrefsBool _reverse = new("VideoPlayback Reverse", false);
        private readonly PrefsBool _cover = new("VideoPlayback Cover", true);
        private readonly PrefsFloat _opacity = new("VideoPlayback Opacity", 1f);

        private readonly List<string> _clipPaths = new();
        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private Mesh _quad;
        private HapPlayer _player;
        private RenderTexture _frame;
        private string _openedPath;
        private string _error;
        private double _position;
        private double _lastBeat;
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(VideoPlaybackLayer)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _quad = CreateUnitQuad();
            _lastBeat = CurrentBeat();
            RegisterMidi();
            Rescan();
        }

        private void Update()
        {
            var path = SelectedPath();
            if (path != _openedPath) Open(path);

            var beat = CurrentBeat();
            var beatDelta = beat - _lastBeat;
            _lastBeat = beat;
            if (!_player || !_player.isValid) return;

            var duration = _player.streamDuration;
            if (duration <= 0.0) return;

            // Advanced by deltas, so changing speed, loop length or direction never jumps the playhead.
            var rate = PlaybackRate(duration);
            var advance = _syncToBeat.Get() ? beatDelta * duration / LoopBeats() : Time.deltaTime * rate;
            if (_reverse.Get()) advance = -advance;

            _position = Wrap(_position + advance, duration);
            _player.time = (float)_position;

            // HapPlayer prefetches in the direction of speed and resyncs when it changes, so only hand over changes.
            var speed = (float)(_reverse.Get() ? -rate : rate);
            if (!Mathf.Approximately(_player.speed, speed)) _player.speed = speed;
        }

        // HapPlayer decodes in its LateUpdate; the camera renders after that, so the quad is queued here.
        private void LateUpdate()
        {
            if (!_material || !_frame || !_player || !_player.isValid) return;

            var screenAspect = (float)_camera.pixelWidth / Mathf.Max(_camera.pixelHeight, 1);
            var videoAspect = (float)_player.frameWidth / Mathf.Max(_player.frameHeight, 1);
            _material.SetTexture(VideoId, _frame);
            _material.SetVector(FitId, new Vector4(screenAspect / videoAspect, _cover.Get() ? 1f : 0f,
                Mathf.Clamp01(_opacity.Get()), 0f));

            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f)
            };
            Graphics.RenderMesh(renderParams, _quad, 0, Matrix4x4.identity);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Close();
            Destroy(_material);
            Destroy(_quad);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] IMidiBindingUi midiUi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        /// <summary>Lists .mov files in the private, public and external folders, in that order.</summary>
        public void Rescan()
        {
            _clipPaths.Clear();
            foreach (var folder in SearchFolders().Where(Directory.Exists))
            {
                _clipPaths.AddRange(Directory.GetFiles(folder, "*.mov", SearchOption.AllDirectories)
                    .OrderBy(file => file, StringComparer.OrdinalIgnoreCase));
            }

            if (_clipPaths.Count > 0 && SelectedIndex() < 0) _clipName.Set(ClipName(_clipPaths[0]));
        }

        /// <summary>Jumps to one of the evenly spaced cue points (0 is the start of the clip).</summary>
        public void Cue(int index)
        {
            if (!_player || !_player.isValid) return;

            _position = _player.streamDuration * Mathf.Clamp(index, 0, CueCount - 1) / CueCount;
        }

        public void Step(int offset)
        {
            if (_clipPaths.Count == 0) return;

            var index = Mathf.Max(SelectedIndex(), 0);
            index = (index + offset % _clipPaths.Count + _clipPaths.Count) % _clipPaths.Count;
            _clipName.Set(ClipName(_clipPaths[index]));
        }

        private IEnumerable<string> SearchFolders()
        {
            yield return Path.Combine(Application.streamingAssetsPath, "Private", FolderName);
            yield return Path.Combine(Application.streamingAssetsPath, "Krab", FolderName);

            var external = _externalFolder.Get();
            if (!string.IsNullOrWhiteSpace(external)) yield return external.Trim();
        }

        // Clips are stored by file name so the choice survives rescans and moving the external folder.
        private static string ClipName(string path) => Path.GetFileName(path);

        private int SelectedIndex() => _clipPaths.FindIndex(path => ClipName(path) == _clipName.Get());

        private string SelectedPath()
        {
            var index = SelectedIndex();
            return index < 0 ? null : _clipPaths[index];
        }

        // A HapPlayer opens only once, so switching clips replaces the component.
        private void Open(string path)
        {
            Close();
            _openedPath = path;
            _error = null;
            if (path == null) return;

            _player = gameObject.AddComponent<HapPlayer>();
            _player.loop = true;
            _player.Open(path, HapPlayer.PathMode.LocalFileSystem);
            if (!_player.isValid)
            {
                _error = $"Could not open {ClipName(path)}. Is it a HAP .mov?";
                Close();
                _openedPath = path;
                return;
            }

            _frame = new RenderTexture(_player.frameWidth, _player.frameHeight, 0, RenderTextureFormat.ARGB32)
            {
                name = "VideoPlayback Frame",
                wrapMode = TextureWrapMode.Clamp
            };
            _player.targetTexture = _frame;
            _position = Wrap(_position, _player.streamDuration);
        }

        private void Close()
        {
            if (_player) Destroy(_player);
            if (_frame)
            {
                _frame.Release();
                Destroy(_frame);
            }

            _player = null;
            _frame = null;
            _openedPath = null;
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.timeAsDouble * 2.0;

        private float LoopBeats() => Mathf.Max(_loopBeats.Get(), 0.25f);

        // Seconds of video per second of real time, before the direction is applied.
        private double PlaybackRate(double duration)
        {
            if (!_syncToBeat.Get()) return Mathf.Max(_speed.Get(), 0f);

            var bpm = _bpmManager?.CurrentBpm ?? 120f;
            return duration / LoopBeats() * bpm / 60.0;
        }

        private static double Wrap(double value, double length)
        {
            if (length <= 0.0) return 0.0;

            value %= length;
            return value < 0.0 ? value + length : value;
        }

        private static Mesh CreateUnitQuad()
        {
            var mesh = new Mesh
            {
                name = "VideoPlayback Quad",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[] { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(0f, 1f), new Vector3(1f, 1f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };

            // Positions are placed in the shader; the bounds only need to keep the quad from being culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }
    }
}
