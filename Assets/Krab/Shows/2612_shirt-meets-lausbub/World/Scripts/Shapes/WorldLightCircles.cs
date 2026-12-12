using System.Reflection;
using Krab.Common.Midi.Bindings;
using Krab.Common.Views;
using Krab.ShapeSynth.Unity.Rendering;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using PrefsGUI;
using Unite.Canvas;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Shapes
{
    /// <summary>
    /// The spotlights turned to the audience, as flat circles (or the lights' other shapes) on a layer of their own
    /// under the text: where a head's light crosses the screen plane in front of the camera, as wide as its cone is
    /// there, in its color and brightness (WorldSpotlights works them out). They come up from the bottom of the
    /// picture as the head turns toward the camera. The light on the performer in the room, drawn in the picture.
    /// Below the full opacity they are added onto the picture (light on light, no hard overlaps); at full opacity
    /// they cover it.
    /// </summary>
    [RequireComponent(typeof(TargetCameraCanvas))]
    public sealed partial class WorldLightCircles : MonoBehaviour, ISettingsTarget
    {
        private const string Key = "World Light Circles ";
        private const string MidiPrefix = "World.LightCircles.";

        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        [SerializeField, Tooltip("The spotlights whose heads turn to the audience.")]
        private WorldSpotlights _lights;
        [SerializeField, Tooltip("This layer's camera: its size is the canvas's.")]
        private Camera _camera;
        [SerializeField, Tooltip("True when the canvas counts y down from the top.")]
        private bool _invertY = true;

        // The circles' most opacity (times each light's brightness); below 1 they are added, at 1 they cover.
        // Shown apart from the rig (the heads drawn or not), while the lights are on.
        private readonly PrefsBool _on = new(Key + "On", true);
        private readonly PrefsFloat _opacity = new(Key + "Max Opacity", 0.6f);
        private readonly WorldMidiActions _midi = new();
        private TargetCameraCanvas _canvas;
        private Material _material;
        private bool _materialMissing;
        private bool? _added;

        private void Awake()
        {
            _canvas = GetComponent<TargetCameraCanvas>();
            if (_lights && _camera)
            {
                CreateSoft();
                return;
            }

            Debug.LogError($"{nameof(WorldLightCircles)} requires the spotlights and its layer's camera.", this);
            enabled = false;
        }

        // The hidden camera draws only in frames the circles are drawn in (Draw turns it on).
        private void Update()
        {
            if (_canvasCamera) _canvasCamera.enabled = false;
        }

        private void Start()
        {
            _midi.AddToggle(MidiPrefix + "On", () => _on.Get(), value => _on.Set(value));
        }

        private void OnEnable()
        {
            if (_lights) _lights.Aimed += Draw;
        }

        private void OnDisable()
        {
            if (_lights) _lights.Aimed -= Draw;
        }

        private void OnDestroy()
        {
            _midi.Clear();
            DestroySoft();
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }

        public string SettingsTitle => "World Light Circles";

        /// <summary>The keys of the show console's lights panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("客席を向いた灯（円）", new[]
            {
                Key + "On|円", Key + "Max Opacity|最大の濃さ（1 未満で加算）", Key + "Softness|縁のぼかし（px）"
            })
        };

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "客席を向いた灯の円", MidiPrefix + "On", "Light Circles On / Off"),
                ui.Slider(_opacity, "最大の濃さ（1 未満で加算、1 で上に塗る）", 0f, 1f),
                ui.Slider(_softness, "縁のぼかし（px、1080 の高さで）", 0f, 12f));
        }

        // From the spotlights' frame, after the camera moved and before the canvas captures it.
        private void Draw()
        {
            // Their own switch, apart from the rig; none while the lights are off.
            if (!_on.Get() || !WorldLightsSwitch.IsOn || !_lights || !_canvas) return;

            var opacity = Mathf.Clamp01(_opacity.Get());
            if (!AnyShown(opacity)) return;

            var width = _camera.pixelWidth;
            var height = _camera.pixelHeight;
            var added = opacity < 0.999f;
            _canvas.EnsureInitialized();
            Blend(added);
            PrepareSoft(width, height);
            for (var i = 0; i < _lights.LightCount; i++)
            {
                var alpha = _lights.LightLevel(i) * opacity;
                if (!Shown(i, alpha)) continue;

                var center = _lights.CircleCenter(i);
                var x = center.x * width;
                var y = (_invertY ? 1f - center.y : center.y) * height;
                var size = _lights.CircleSize(i) * height;
                var color = _lights.LightColor(i);
                color.a = alpha;

                DrawShape(i, x, y, size * 0.5f, color);
            }

            LaySoft(added);
        }

        // Whether any light shows a circle this frame; without one the hidden camera and the blur are skipped.
        private bool AnyShown(float opacity)
        {
            for (var i = 0; i < _lights.LightCount; i++)
            {
                if (Shown(i, _lights.LightLevel(i) * opacity)) return true;
            }

            return false;
        }

        private bool Shown(int light, float alpha) => _lights.CircleShare(light) > 0f && alpha > 0.005f;

        // Adds the circles onto the picture, or covers it with them (p5.Unite's own blending): the canvas's
        // drawing material is not exposed, so it is found by name; without it the circles stay covering.
        private void Blend(bool added)
        {
            if (_added == added) return;

            if (!_material)
            {
                // Looked up once: without it the circles stay covering, rather than warning every frame.
                if (_materialMissing) return;

                _material = CanvasMaterial(_canvas);
                _materialMissing = !_material;
                if (_materialMissing) return;
            }

            SetBlend(_material, added);
            _added = added;
        }

        // p5.Unite's colors are premultiplied: One One adds color × alpha, One OneMinusSrcAlpha covers.
        private static void SetBlend(Material material, bool added)
        {
            material.SetFloat(SrcBlendId, (float)BlendMode.One);
            material.SetFloat(DstBlendId, (float)(added ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        }

        private static Material CanvasMaterial(UCanvas canvas)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var context = typeof(UCanvas).GetField("_drawingContext", flags)?.GetValue(canvas);
            var material = context?.GetType().GetField("_material", flags)?.GetValue(context) as Material;
            if (!material)
                Debug.LogWarning($"{nameof(WorldLightCircles)} could not reach the canvas's material to add.", canvas);
            return material;
        }
    }
}
