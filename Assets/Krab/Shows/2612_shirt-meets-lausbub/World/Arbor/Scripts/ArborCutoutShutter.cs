using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Timing;
using Krab.Console.Prefs;
using PrefsGUI;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Takes pictures of the forest and cuts the animals out of them, like cutting figures out of photographs: at
    /// each shot it keeps the Arbor camera's frame (before depth of field and the screen effects, so with the fog, the
    /// sky and the light) together with which animal every pixel shows, then cuts the biggest animals that are wholly
    /// in the frame along their visible outline and hands them to an <see cref="ArborCutoutCollage"/>.
    /// Shoots on the Shutter pad and, if set, every few beats.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ArborCutoutShutter : MonoBehaviour, IConsoleSettings
    {
        private const string CutShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutCut";
        private const string MidiPrefix = "World.Arbor.";
        private const float FallbackBeatsPerSecond = 2f;
        private const int ArmedFrameLimit = 10;
        private const int RecentLimit = 8;
        private const int IdCount = 65536;
        private const int ScanStep = 2;

        private static readonly int IdsId = Shader.PropertyToID("_Ids");
        private static readonly int RectId = Shader.PropertyToID("_Rect");
        private static readonly int IdId = Shader.PropertyToID("_Id");

        [SerializeField] private ArborFauna _fauna;
        [SerializeField] private ArborCutoutCollage _collage;

        // Referenced so player builds include it.
        [SerializeField] private Shader _cutShader;

        private readonly PrefsInt _autoBeats = new("Arbor Cutout Auto Beats", 4);
        private readonly PrefsInt _perShot = new("Arbor Cutout Per Shot", 2);
        private readonly PrefsInt _treesPerShot = new("Arbor Cutout Trees Per Shot", 1);
        private readonly PrefsInt _minPixels = new("Arbor Cutout Min Pixels", 1200);
        private readonly PrefsInt _margin = new("Arbor Cutout Margin", 4);
        private readonly PrefsBool _studio = new("Arbor Cutout Studio", true);
        private readonly PrefsInt _burstFrames = new("Arbor Cutout Burst Frames", 6);
        private readonly PrefsInt _burstInterval = new("Arbor Cutout Burst Interval", 6);
        private readonly PrefsInt _maxResolution = new("Arbor Cutout Max Resolution", 768);
        private readonly PrefsBool _allowEdge = new("Arbor Cutout Allow Edge", true);

        // Which kinds of subject are cut, in WorldCutoutKind order (Animal first).
        private readonly (WorldCutoutKind Kind, string Label, PrefsBool On)[] _kinds =
        {
            (WorldCutoutKind.Animal, "Animals", new PrefsBool("Arbor Cutout Animals", true)),
            (WorldCutoutKind.SeaLife, "Sea Life", new PrefsBool("Arbor Cutout Sea Life", true)),
            (WorldCutoutKind.Vehicle, "Cars", new PrefsBool("Arbor Cutout Cars", true)),
            (WorldCutoutKind.BathPiece, "Buckets", new PrefsBool("Arbor Cutout Buckets", true)),
            (WorldCutoutKind.Building, "Buildings", new PrefsBool("Arbor Cutout Buildings", true)),
            (WorldCutoutKind.Tree, "Trees", new PrefsBool("Arbor Cutout Trees", true))
        };

        private readonly List<string> _midiActionIds = new();
        private readonly Queue<int> _recent = new();
        private readonly ArborCutoutPass _pass = new();
        private List<IWorldCutoutSubjects> _subjects;
        private readonly int[] _pixels = new int[IdCount];
        private ushort[] _scan;
        private readonly RectInt[] _bounds = new RectInt[IdCount];
        private readonly List<ArborCutoutFlipbook> _burst = new();

        private Camera _camera;
        private Material _cutMaterial;
        private RTHandle _frame;
        private RTHandle _ids;
        private State _state;
        private int _armedFrames;
        private int _burstFrame;
        private int _nextArmFrame;
        private long _lastAutoShot = long.MinValue;
        private string _lastResult = "—";
        private IBPMManager _bpmManager;
        private MidiBindingManager _midiBindings;

        private enum State
        {
            Idle,
            Armed,
            Reading,
            Waiting
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _cutShader ? _cutShader : Shader.Find(CutShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborCutoutShutter)} could not find the shader {CutShaderName}.", this);
                enabled = false;
                return;
            }

            _cutMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RegisterMidi();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void Update()
        {
            var autoBeats = _autoBeats.Get();
            if (autoBeats > 0)
            {
                var shot = (long)Math.Floor(CurrentBeat() / autoBeats);
                if (shot != _lastAutoShot)
                {
                    if (_lastAutoShot != long.MinValue) Shoot();
                    _lastAutoShot = shot;
                }
            }

            // Behind an opaque backdrop the forest is drawn only for the shot itself; the herds and the wind still
            // move every frame, so the next picture is where it should be.
            _camera.enabled = !_studio.Get() || !_collage || !_collage.CoversScreen || _state == State.Armed;

            if (_state == State.Waiting && Time.frameCount >= _nextArmFrame) Arm();

            if (_state != State.Armed) return;

            // The pass ran in last frame's rendering, so the readback queues after it.
            if (_pass.Recorded)
            {
                _state = State.Reading;
                AsyncGPUReadback.Request(_ids.rt, 0, OnIdsRead);
            }
            else if (++_armedFrames > ArmedFrameLimit)
            {
                FinishBurst();
            }
        }

        private void OnDestroy()
        {
            if (_camera) _camera.enabled = true;
            foreach (var book in _burst)
            {
                book.Hold();
                book.Let();
            }

            _burst.Clear();
            UnregisterMidi();
            Destroy(_cutMaterial);
            _frame?.Release();
            _ids?.Release();
        }

        public ArborFauna Fauna
        {
            get => _fauna;
            set => _fauna = value;
        }

        public ArborCutoutCollage Collage
        {
            get => _collage;
            set => _collage = value;
        }

        public Shader CutShader
        {
            get => _cutShader;
            set => _cutShader = value;
        }

        public string SettingsTitle => "Arbor Cutout Shutter";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"Last shot: {_lastResult}"),
                ui.Button("Shoot", Shoot, MidiPrefix + "Shutter", "Shutter"),
                ui.Slider(_autoBeats, "Auto (every N beats, 0 = off)", 0, 32),
                ui.Slider(_perShot, "Small per Shot (animals, fish, cars, buckets)", 0, 6),
                ui.Slider(_treesPerShot, "Scenery per Shot (trees, buildings; may be cut by the frame)", 0, 6),
                ui.Slider(_burstFrames, "Burst Frames (1 = still, more = stop motion)", 1, 24),
                ui.Slider(_burstInterval, "Burst Interval (frames between)", 1, 30),
                ui.Slider(_minPixels, "Min Size (pixels shown)", 100, 10000),
                ui.Slider(_margin, "Margin (px)", 0, 32),
                ui.Slider(_maxResolution, "Max Resolution (px)", 128, 2048),
                ui.Toggle(_studio, "Studio (draw the forest only for shots while the backdrop covers it)"),
                ui.Section("Subjects"),
                ui.Toggle(_allowEdge, "Allow Edge (small subjects may be cut by the frame too)"),
                ui.Row(_kinds.Select(entry => ui.Toggle(entry.On, entry.Label)).ToArray()));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
        }

        /// <summary>
        /// Starts a burst at the next frame: the first shot picks the subjects, the following ones follow the same
        /// subjects. Ignored while a burst is still going.
        /// </summary>
        public void Shoot()
        {
            if (!_cutMaterial || _state != State.Idle) return;

            if (_collage) _collage.Flash();
            _burstFrame = 0;
            Arm();
        }

        private void Arm()
        {
            _state = State.Armed;
            _armedFrames = 0;
        }

        // Every subject that got at least one frame goes to the collage's slots.
        private void FinishBurst()
        {
            _state = State.Idle;
            var stored = 0;
            foreach (var book in _burst)
            {
                if (book.Frames.Count == 0 || !_collage) continue;

                _collage.Store(book);
                stored++;
            }

            _lastResult = stored == 0 ? "nothing big enough in view" : $"{stored} cut out, {_burstFrame} frames";
            _burst.Clear();
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _state != State.Armed || _pass.Recorded) return;

            var width = camera.pixelWidth;
            var height = camera.pixelHeight;
            EnsureTargets(width, height);
            _subjects ??= WorldCutoutSubjects.Find(gameObject, _fauna, _fauna ? _fauna.Forest : null);
            _pass.Setup(_subjects, _frame, _ids);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        // The frame keeps the camera's HDR color; the ids are 16-bit so any herd size fits.
        private void EnsureTargets(int width, int height)
        {
            if (_frame != null && _frame.rt.width == width && _frame.rt.height == height) return;

            _frame?.Release();
            _ids?.Release();
            _frame = RTHandles.Alloc(width, height, colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
                filterMode: FilterMode.Bilinear, name: "Arbor Cutout Frame");
            _ids = RTHandles.Alloc(width, height, colorFormat: GraphicsFormat.R16_UNorm, filterMode: FilterMode.Point,
                name: "Arbor Cutout Ids");
        }

        private void OnIdsRead(AsyncGPUReadbackRequest request)
        {
            _pass.Setup(null, null, null);
            if (!this) return;

            if (request.hasError || !_collage)
            {
                FinishBurst();
                return;
            }

            Measure(request.GetData<ushort>(), request.width, request.height);
            if (_burstFrame == 0) PickSubjects(request.width, request.height);

            CutBurstFrame(request.width, request.height);
            _burstFrame++;
            if (_burstFrame >= _burstFrames.Get() || _burst.Count == 0)
            {
                FinishBurst();
                return;
            }

            _state = State.Waiting;
            _nextArmFrame = Time.frameCount + Mathf.Max(1, _burstInterval.Get());
        }

        // Each subject's visible pixels and their bounds in the shot, from every other pixel each way: a quarter of
        // the work, read from a managed copy (the native indexer is slow in the Editor). Counts are scaled back up.
        private void Measure(NativeArray<ushort> ids, int width, int height)
        {
            if (_scan == null || _scan.Length != ids.Length) _scan = new ushort[ids.Length];
            ids.CopyTo(_scan);

            // Reused between shots: 64k ids is too many to allocate each time.
            var scan = _scan;
            var pixels = _pixels;
            var bounds = _bounds;
            System.Array.Clear(pixels, 0, IdCount);
            for (var y = 0; y < height; y += ScanStep)
            {
                var row = y * width;
                var yMax = Mathf.Min(height, y + ScanStep);
                for (var x = 0; x < width; x += ScanStep)
                {
                    int id = scan[row + x];
                    if (id == 0) continue;

                    var xMax = Mathf.Min(width, x + ScanStep);
                    if (pixels[id] == 0)
                    {
                        pixels[id] = ScanStep * ScanStep;
                        bounds[id] = new RectInt(x, y, xMax - x, yMax - y);
                        continue;
                    }

                    pixels[id] += ScanStep * ScanStep;
                    var b = bounds[id];
                    var minX = Mathf.Min(b.xMin, x);
                    var maxX = Mathf.Max(b.xMax, xMax);
                    bounds[id] = new RectInt(minX, b.yMin, maxX - minX, yMax - b.yMin);
                }
            }
        }

        // Only the kinds switched on. Scenery may run off the frame, cut straight like a photograph's edge; small
        // subjects too with Allow Edge, else they must be wholly in it.
        private bool Usable(int id, int width, int height)
        {
            if (_pixels[id] == 0 || !IsKindOn(WorldCutoutIds.KindOf(id))) return false;

            var b = _bounds[id];
            var whole = b.xMin > 0 && b.yMin > 0 && b.xMax < width && b.yMax < height;
            return whole || _allowEdge.Get() || WorldCutoutIds.IsScenery(id);
        }

        private bool IsKindOn(WorldCutoutKind kind)
        {
            foreach (var entry in _kinds)
            {
                if (entry.Kind == kind) return entry.On.Get();
            }

            return false;
        }

        // The biggest subjects of the first shot, but ones cut a moment ago wait their turn.
        private void PickSubjects(int width, int height)
        {
            var candidates = new List<int>();
            for (var id = 1; id < IdCount; id++)
            {
                if (_pixels[id] >= _minPixels.Get() && Usable(id, width, height)) candidates.Add(id);
            }

            candidates.Sort((a, b) =>
            {
                var recentA = _recent.Contains(a);
                var recentB = _recent.Contains(b);
                return recentA != recentB ? recentA.CompareTo(recentB) : _pixels[b].CompareTo(_pixels[a]);
            });

            var animals = 0;
            var trees = 0;
            foreach (var id in candidates)
            {
                var tree = WorldCutoutIds.IsScenery(id);
                if (tree ? trees >= _treesPerShot.Get() : animals >= _perShot.Get()) continue;

                if (tree) trees++;
                else animals++;

                _burst.Add(new ArborCutoutFlipbook(id));
                Remember(id);
            }
        }

        // A subject hidden or leaving the frame in this shot just skips the frame.
        private void CutBurstFrame(int width, int height)
        {
            foreach (var book in _burst)
            {
                if (!Usable(book.Subject, width, height)) continue;

                var texture = Cut(book.Subject, _bounds[book.Subject], width, height, out var shotHeight);
                book.Add(texture, shotHeight);
            }
        }

        private RenderTexture Cut(int id, RectInt bounds, int width, int height, out float shotHeight)
        {
            var margin = _margin.Get();
            var xMin = Mathf.Max(0, bounds.xMin - margin);
            var yMin = Mathf.Max(0, bounds.yMin - margin);
            var xMax = Mathf.Min(width, bounds.xMax + margin);
            var yMax = Mathf.Min(height, bounds.yMax + margin);
            var size = new Vector2(xMax - xMin, yMax - yMin);
            shotHeight = size.y / height;
            var scale = Mathf.Min(1f, _maxResolution.Get() / Mathf.Max(size.x, size.y));

            var texture = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(size.x * scale)),
                Mathf.Max(1, Mathf.RoundToInt(size.y * scale)), GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None)
            {
                name = $"Arbor Cutout {id}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.Create();

            _cutMaterial.SetTexture(IdsId, _ids.rt);
            _cutMaterial.SetVector(RectId,
                new Vector4(xMin / (float)width, yMin / (float)height, size.x / width, size.y / height));
            _cutMaterial.SetFloat(IdId, id);
            Graphics.Blit(_frame.rt, texture, _cutMaterial, 0);
            return texture;
        }

        private void Remember(int id)
        {
            _recent.Enqueue(id);
            while (_recent.Count > RecentLimit) _recent.Dequeue();
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            const string id = MidiPrefix + "Shutter";
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) Shoot();
            };
            _midiBindings.RegisterOneShot(id, pressed);
            _midiActionIds.Add(id);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }
    }
}
