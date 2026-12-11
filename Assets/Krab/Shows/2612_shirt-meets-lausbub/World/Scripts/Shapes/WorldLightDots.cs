using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Views;
using Krab.ShapeSynth.Unity.Rendering;
using Krab.Shows.ShirtMeetsLausbub.World.Atmosphere;
using PrefsGUI;
using Unite.Canvas;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Shapes
{
    /// <summary>
    /// A 2D circle (a parallelogram leaning the light's way, for square lights) on the shapes' layer where each spotlight hangs: smaller and darker the farther it is, in the
    /// light's hue, flashing with it. Only while the spotlights are on; the far ones are drawn first.
    /// </summary>
    [RequireComponent(typeof(TargetCameraCanvas))]
    public sealed class WorldLightDots : MonoBehaviour, ISettingsTarget
    {
        private const string Key = "World Light Dots ";
        private const string MidiPrefix = "World.LightDots.";
        private const float MinSize = 2f;

        [SerializeField, Tooltip("The spotlights the circles follow.")]
        private WorldSpotlights _lights;
        [SerializeField, Tooltip("The camera of the shapes' layer: its size is the canvas's.")]
        private Camera _camera;
        [SerializeField, Tooltip("Matches ShapeSynthController's Invert Target Y.")]
        private bool _invertY = true;

        private readonly PrefsBool _on = new(Key + "On", true);
        // The diameter in pixels of a light as far as the reference distance.
        private readonly PrefsFloat _size = new(Key + "Size", 120f);
        private readonly PrefsFloat _reference = new(Key + "Reference", 30f);
        // How much darker a light is at the far distance (0 none, 1 black).
        private readonly PrefsFloat _depth = new(Key + "Depth", 0.7f);
        private readonly PrefsFloat _far = new(Key + "Far", 150f);
        private readonly WorldMidiActions _midi = new();
        private readonly List<(float Distance, int Index)> _order = new();
        private TargetCameraCanvas _canvas;

        private void Awake()
        {
            _canvas = GetComponent<TargetCameraCanvas>();
            if (_lights && _camera) return;

            Debug.LogError($"{nameof(WorldLightDots)} requires the spotlights and the shapes' camera.", this);
            enabled = false;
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

        private void OnDestroy() => _midi.Clear();

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }

        public string SettingsTitle => "World Light Dots";

        /// <summary>The keys of the show console's lights panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("丸（照明の位置）", new[]
            {
                Key + "On|丸", Key + "Size|大きさ", Key + "Reference|基準の距離", Key + "Depth|遠くの暗さ",
                Key + "Far|遠く（m）"
            })
        };

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_on, "丸（照明の位置）", MidiPrefix + "On", "Light Dots On / Off"),
                ui.Slider(_size, "大きさ（px、基準の距離で）", 4f, 600f),
                ui.Slider(_reference, "基準の距離（m）", 1f, 150f),
                ui.Slider(_depth, "遠くの暗さ", 0f, 1f),
                ui.Slider(_far, "遠く（m）", 10f, 500f));
        }

        // A square leaning the way the light points on the screen, for the square lights.
        private void Parallelogram(Camera view, int index, Vector2 center, float size, float width, float height)
        {
            var from = view.WorldToViewportPoint(_lights.LightPosition(index));
            var to = view.WorldToViewportPoint(_lights.LightPosition(index) + _lights.LightDirection(index) * 5f);
            var toward = new Vector2((to.x - from.x) * width, (to.y - from.y) * height * (_invertY ? -1f : 1f));
            toward = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector2.down;
            var across = new Vector2(-toward.y, toward.x);
            var side = across * size;
            var lean = (toward * 0.9f + across * 0.5f) * (size * 0.8f);
            _canvas.BeginShape();
            Corner(-0.5f, -0.5f);
            Corner(0.5f, -0.5f);
            Corner(0.5f, 0.5f);
            Corner(-0.5f, 0.5f);
            _canvas.EndShape(ShapeCloseMode.Close);

            void Corner(float a, float b)
            {
                var point = center + side * a + lean * b;
                _canvas.Vertex(point.x, point.y);
            }
        }

        // From the spotlights' frame, after the camera moved and before the canvas captures it.
        private void Draw()
        {
            if (!_on.Get() || !_canvas) return;

            var view = _lights.ViewCamera;
            var width = _camera.pixelWidth;
            var height = _camera.pixelHeight;
            _order.Clear();
            for (var i = 0; i < _lights.LightCount; i++)
            {
                var distance = view.WorldToViewportPoint(_lights.LightPosition(i)).z;
                if (distance > view.nearClipPlane) _order.Add((distance, i));
            }

            if (_order.Count == 0) return;

            _order.Sort((a, b) => b.Distance.CompareTo(a.Distance));
            _canvas.EnsureInitialized();
            var reference = Mathf.Max(0.01f, _reference.Get());
            var far = Mathf.Max(reference + 0.01f, _far.Get());
            foreach (var (distance, index) in _order)
            {
                var level = _lights.LightLevel(index);
                if (level <= 0.01f) continue;

                var size = Mathf.Clamp(_size.Get() * reference / distance, MinSize, height);
                var point = view.WorldToViewportPoint(_lights.LightPosition(index));
                var x = point.x * width;
                var y = (_invertY ? 1f - point.y : point.y) * height;
                if (x < -size || x > width + size || y < -size || y > height + size) continue;

                Color.RGBToHSV(_lights.LightColor(index), out var hue, out var saturation, out _);
                var away = Mathf.Clamp01((distance - reference) / (far - reference));
                var value = 1f - Mathf.Clamp01(_depth.Get()) * away;
                var color = Color.HSVToRGB(hue, saturation, value);
                color.a = level;

                _canvas.Push();
                try
                {
                    _canvas.ResetMatrix();
                    _canvas.NoStroke();
                    _canvas.Fill(color);
                    if (_lights.IsSquare)
                        Parallelogram(view, index, new Vector2(x, y), size, width, height);
                    else
                    {
                        _canvas.EllipseMode = ShapeMode.Center;
                        _canvas.Circle(x, y, size);
                    }
                }
                finally
                {
                    _canvas.Pop();
                }
            }
        }
    }
}
