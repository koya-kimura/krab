using System;
using System.Collections.Generic;
using System.Threading;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Labs.TimeSlice
{
    /// <summary>
    /// Cuts the screen into slices and plays one frame set (the same place over time) in every slice, each slice
    /// shifted from a shared playhead by an offset pattern. Draws one full-screen quad on this overlay camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [SettingsCategory("Labs")]
    public sealed partial class TimeSliceLayer : MonoBehaviour, ISettingsTarget
    {
        private const string ShaderName = "Hidden/Krab/Labs/TimeSlice";
        private const string MidiPrefix = "Labs.TimeSlice.";
        private const int MaxSlices = 64;
        private const float BeatsPerBar = 4f;
        private const float FallbackBeatsPerSecond = 2f;

        private static readonly int FramesId = Shader.PropertyToID("_Frames");
        private static readonly int FrameInfoId = Shader.PropertyToID("_FrameInfo");
        private static readonly int SlicesId = Shader.PropertyToID("_Slices");
        private static readonly int PlaybackId = Shader.PropertyToID("_Playback");
        private static readonly int OptionsId = Shader.PropertyToID("_Options");

        // Referenced so player builds include the shader.
        [SerializeField] private Shader _shader;

        private readonly PrefsString _setName = new("TimeSlice Set", string.Empty);
        private readonly PrefsInt _slices = new("TimeSlice Slices", 8);
        private readonly PrefsFloat _angle = new("TimeSlice Angle", 0f);
        private readonly PrefsFloat _feather = new("TimeSlice Feather", 0f);
        private readonly PrefsInt _pattern = new("TimeSlice Pattern", 0);
        private readonly PrefsFloat _spread = new("TimeSlice Spread", 0.5f);
        private readonly PrefsBool _reverseOffsets = new("TimeSlice Reverse Offsets", false);
        private readonly PrefsInt _seed = new("TimeSlice Seed", 1);
        private readonly PrefsFloat _playBeats = new("TimeSlice Play Beats", 16f);
        private readonly PrefsFloat _rangeStart = new("TimeSlice Range Start", 0f);
        private readonly PrefsFloat _rangeEnd = new("TimeSlice Range End", 1f);
        private readonly PrefsBool _blendFrames = new("TimeSlice Blend Frames", true);
        private readonly PrefsBool _cover = new("TimeSlice Cover", true);
        private readonly PrefsBool _sliceStep = new("TimeSlice Slice Step", false);
        private readonly PrefsInt _sliceStepMax = new("TimeSlice Slice Step Max", 16);

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private Mesh _quad;
        private TimeSliceFrames _frames;
        private CancellationTokenSource _loading;
        private string _requestedSet;
        private float _loadProgress;
        private string _error;
        private double _playhead;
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
                Debug.LogError($"{nameof(TimeSliceLayer)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _quad = CreateUnitQuad();
            _lastBeat = CurrentBeat();
            RegisterMidi();
        }

        private void Update()
        {
            var set = SelectedSet();
            if (set != _requestedSet) RequestLoad(set);

            var beat = CurrentBeat();
            var beatDelta = beat - _lastBeat;
            _lastBeat = beat;

            // One pass over the range takes Play Beats; the shader plays forward and back over a period of 2.
            float playBeats = _playBeats.Get();
            if (playBeats > 0f) _playhead = (_playhead + beatDelta / playBeats) % 2.0;

            if (_frames == null || !_material) return;

            _material.SetTexture(FramesId, _frames.Texture);
            _material.SetVector(FrameInfoId,
                new Vector4(_frames.Count, (float)_frames.Width / _frames.Height, _cover.Get() ? 1f : 0f, 0f));
            _material.SetVector(SlicesId, new Vector4(CurrentSlices(beat), _angle.Get() * Mathf.Deg2Rad,
                _feather.Get(), Mathf.Clamp(_pattern.Get(), 0, Patterns.Count - 1)));
            _material.SetVector(PlaybackId,
                new Vector4(_rangeStart.Get(), _rangeEnd.Get(), (float)_playhead, _spread.Get()));
            _material.SetVector(OptionsId, new Vector4(_blendFrames.Get() ? 1f : 0f, _seed.Get(),
                _reverseOffsets.Get() ? 1f : 0f, 0f));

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
            _loading?.Cancel();
            _loading?.Dispose();
            _frames?.Dispose();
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

        private string SelectedSet()
        {
            var set = _setName.Get();
            if (!string.IsNullOrEmpty(set)) return set;

            var sets = TimeSliceFrames.ListSets();
            return sets.Count > 0 ? sets[0] : null;
        }

        private void RequestLoad(string set)
        {
            _requestedSet = set;
            _loading?.Cancel();
            _loading?.Dispose();
            _loading = null;
            if (string.IsNullOrEmpty(set))
            {
                _error = "No frame sets. See Labs/TimeSlice/README.md.";
                return;
            }

            _loading = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            _ = LoadAsync(set, _loading.Token);
        }

        private async Awaitable LoadAsync(string set, CancellationToken cancellationToken)
        {
            _error = null;
            _loadProgress = 0f;
            try
            {
                var frames = await TimeSliceFrames.LoadAsync(set, progress => _loadProgress = progress,
                    cancellationToken);
                _frames?.Dispose();
                _frames = frames;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _error = exception.Message;
                Debug.LogError($"{nameof(TimeSliceLayer)} could not load {set}: {exception.Message}", this);
            }
        }

        // Slice Step doubles the slices every bar (2, 4, 8 …) up to the maximum, then starts again.
        private float CurrentSlices(double beat)
        {
            if (!_sliceStep.Get()) return Mathf.Clamp(_slices.Get(), 1, MaxSlices);

            int steps = Mathf.Max(1, Mathf.FloorToInt(Mathf.Log(Mathf.Clamp(_sliceStepMax.Get(), 2, MaxSlices), 2f)));
            int bar = (int)Math.Floor(beat / BeatsPerBar);
            return 1 << (bar % steps + 1);
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private static Mesh CreateUnitQuad()
        {
            var mesh = new Mesh
            {
                name = "TimeSlice Quad",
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
