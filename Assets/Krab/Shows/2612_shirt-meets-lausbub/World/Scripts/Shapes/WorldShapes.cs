using Krab.Common.Looping.Core;
using Krab.Common.Midi.Bindings;
using Krab.Common.Views;
using Krab.ShapeSynth.Performance;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Shapes
{
    /// <summary>
    /// ShapeSynth's shapes between the arrangement and the world: ShapeSynth draws on a camera of its own into a
    /// texture the size of the output, and the world's look pass lays that texture over the world, under the
    /// arrangement held in front. Four of the saved presets are played from the console and MIDI pads, and the
    /// first four of ShapeSynth's loopers record and repeat them.
    /// </summary>
    public sealed class WorldShapes : MonoBehaviour, ISettingsTarget
    {
        public const int SlotCount = 4;
        public const string MidiPrefix = "World.Shapes.";

        /// <summary>
        /// An unnamed layer for ShapeSynth's canvas: p5.Unite draws on its object's layer, and the camera sees only
        /// it (ShapeSynth's preset editor previews use 31).
        /// </summary>
        public const int Layer = 30;

        private const string Key = "World Shapes ";

        [SerializeField, Tooltip("Draws only ShapeSynth's canvas, into the texture this makes.")]
        private Camera _camera;
        [SerializeField, Tooltip("The output camera: the texture follows its size, and it renders after this one.")]
        private Camera _output;
        [SerializeField] private ShapeSynthPerformance _performance;
        [SerializeField] private string[] _presetIds = new string[SlotCount];
        [SerializeField] private string[] _names = new string[SlotCount];

        private readonly PrefsBool _visible = new(Key + "Visible", true);
        private readonly WorldMidiActions _midi = new();
        // The camera's target (with the depth URP wants) and a copy with color only, which the look pass can read.
        private RenderTexture _target;
        private RenderTexture _texture;

        private void Awake()
        {
            if (!_camera || !_output || !_performance)
            {
                Debug.LogError($"{nameof(WorldShapes)} requires its camera, the output camera and ShapeSynth.", this);
                enabled = false;
                return;
            }

            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            gameObject.layer = Layer;
            _camera.cullingMask = 1 << Layer;
            _camera.depth = _output.depth - 1f;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            EnsureTexture();
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        private void Start()
        {
            // The show's loops follow the tempo and snap to bars.
            for (var slot = 0; slot < SlotCount; slot++)
            {
                if (!_performance.IsLoopBpmSynced(slot)) _performance.SetLoopBpmSync(slot, true);
            }

            for (var slot = 0; slot < SlotCount; slot++)
            {
                var captured = slot;
                _midi.Add(MidiId(slot), () => Trigger(captured));
            }

            _midi.AddToggle(MidiPrefix + "Visible", () => _visible.Get(), value => _visible.Set(value));
        }

        private void LateUpdate()
        {
            if (!_camera) return;

            EnsureTexture();
            _camera.enabled = _visible.Get();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            _midi.Clear();
            ReleaseTextures();
        }

        // Rendered before the output camera (a lower depth), so the copy is this frame's.
        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera && _target && _texture) Graphics.CopyTexture(_target, _texture);
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }

        public string SettingsTitle => "World Shapes";

        /// <summary>The shapes for the look pass; null while they are off.</summary>
        public RenderTexture Texture => isActiveAndEnabled && _visible.Get() ? _texture : null;

        public bool Visible
        {
            get => _visible.Get();
            set => _visible.Set(value);
        }

        public ILooperBank Loopers => _performance ? _performance.Loopers : null;

        public string Name(int slot) => _names[slot];

        public static string MidiId(int slot) => MidiPrefix + (slot + 1);

        /// <summary>Plays one of the four shapes once (recorded by a looper that is recording).</summary>
        public void Trigger(int slot)
        {
            if (!_performance || slot < 0 || slot >= SlotCount || string.IsNullOrEmpty(_presetIds[slot])) return;

            _performance.TriggerUserPreset(_presetIds[slot]);
        }

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            var buttons = new VisualElement[SlotCount];
            for (var slot = 0; slot < SlotCount; slot++)
            {
                var captured = slot;
                buttons[slot] = ui.Button(_names[slot], () => Trigger(captured), MidiId(slot), "Shape " + _names[slot]);
            }

            return ui.Column(ui.Toggle(_visible, "図形を出す", MidiPrefix + "Visible", "Shapes Visible"), ui.Row(buttons));
        }

        // As large as the output (the look pass lays it over the frame one to one).
        private void EnsureTexture()
        {
            var width = Mathf.Max(1, _output.pixelWidth);
            var height = Mathf.Max(1, _output.pixelHeight);
            if (_texture && _texture.width == width && _texture.height == height) return;

            ReleaseTextures();
            // URP's render graph wants a depth buffer on a camera's target, and imports only color.
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "World Shapes Target" };
            _target.Create();
            _texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "World Shapes" };
            _texture.Create();
            _camera.targetTexture = _target;
        }

        private void ReleaseTextures()
        {
            if (_camera) _camera.targetTexture = null;
            foreach (var texture in new[] { _target, _texture })
            {
                if (!texture) continue;

                texture.Release();
                Destroy(texture);
            }

            _target = null;
            _texture = null;
        }
    }
}
