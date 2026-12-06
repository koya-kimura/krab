using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;
using UnityEngine.UI;
using UnitySimpleContainer;
using Text = UnityEngine.UI.Text;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// A quiet white readout in the top-right corner, drawn into the output: the camera's handle (number, shot, lens,
    /// focus, position, heading) over a minimap of the forest with the path, trees, animals and the camera.
    /// Lives on its own overlay camera above Arbor, so depth of field and the screen effects leave it sharp.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor HUD")]
    public sealed class ArborHud : MonoBehaviour, IUiTarget
    {
        private const string MidiPrefix = "World.Arbor.";
        private const int UiLayer = 5;
        private const int PathPointCount = 128;
        private const float SensorHeightMm = 24f;
        private const float AnimalReadInterval = 0.2f;
        private const int AgentFloats = 16;
        private const int FramesPerSecond = 30;
        private static readonly Vector2 ReferenceResolution = new(1920f, 1080f);

        [SerializeField] private ArborCameraRig _rig;
        [SerializeField] private ArborForest _forest;
        [SerializeField] private ArborFauna _fauna;
        [SerializeField] private ArborFocus _focus;

        private readonly PrefsBool _on = new("Arbor HUD", true);
        private readonly PrefsFloat _opacity = new("Arbor HUD Opacity", 0.85f);
        private readonly PrefsFloat _scale = new("Arbor HUD Scale", 1f);
        private readonly PrefsBool _follow = new("Arbor HUD Map Follow", false);
        private readonly PrefsFloat _followRange = new("Arbor HUD Map Range", 40f);
        private readonly PrefsBool _animals = new("Arbor HUD Map Animals", true);

        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Canvas _canvas;
        private RectTransform _panel;
        private Text _recordLine;
        private Text _handleLine;
        private Text _lensLine;
        private Text _positionLine;
        private Text _mapLabel;
        private ArborMinimapGraphic _map;
        private int _layoutVersion = -1;
        private float _nextAnimalRead;
        private bool _readingAnimals;
        private float _startTime;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            _startTime = Time.time;
            BuildCanvas();
            RegisterMidi();
        }

        private void Update()
        {
            _canvas.enabled = _on.Get();
            if (!_on.Get()) return;

            var color = new Color(1f, 1f, 1f, _opacity.Get());
            foreach (var text in new[] { _recordLine, _handleLine, _lensLine, _positionLine, _mapLabel })
                text.color = color;

            _map.color = color;
            _panel.localScale = Vector3.one * _scale.Get();

            UpdateHandle();
            UpdateMap();
        }

        private void OnDestroy()
        {
            UnregisterMidi();
        }

        public ArborCameraRig Rig
        {
            get => _rig;
            set => _rig = value;
        }

        public ArborForest Forest
        {
            get => _forest;
            set => _forest = value;
        }

        public ArborFauna Fauna
        {
            get => _fauna;
            set => _fauna = value;
        }

        public ArborFocus Focus
        {
            get => _focus;
            set => _focus = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Row(_on.CreateElement("HUD"), MidiButton("HUD", "HUD On / Off")),
                _opacity.CreateSlider("Opacity", 0f, 1f),
                _scale.CreateSlider("Scale", 0.5f, 2f),
                _follow.CreateElement("Map Follows Camera"),
                _followRange.CreateSlider("Map Range (following)", 10f, 150f),
                _animals.CreateElement("Map Animals"));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        // A screen-space canvas rendered by this camera only, sized against 1920 x 1080.
        private void BuildCanvas()
        {
            var canvasObject = new GameObject("Arbor HUD Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler)) { layer = UiLayer };
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _camera;
            _canvas.planeDistance = 1f;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;

            _panel = NewRect("Panel", canvasObject.transform, new Vector2(300f, 430f));
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.one;
            _panel.anchoredPosition = new Vector2(-44f, -40f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _recordLine = NewText("Record", font, 13, new Vector2(0f, 0f));
            _handleLine = NewText("Handle", font, 24, new Vector2(0f, -22f));
            _lensLine = NewText("Lens", font, 13, new Vector2(0f, -56f));
            _positionLine = NewText("Position", font, 13, new Vector2(0f, -76f));

            var rule = NewRect("Rule", _panel, new Vector2(300f, 1f)).gameObject.AddComponent<Image>();
            rule.rectTransform.anchoredPosition = new Vector2(0f, -104f);
            rule.color = new Color(1f, 1f, 1f, 0.4f);

            var mapRect = NewRect("Minimap", _panel, new Vector2(260f, 260f));
            mapRect.anchoredPosition = new Vector2(0f, -124f);
            _map = mapRect.gameObject.AddComponent<ArborMinimapGraphic>();
            _map.raycastTarget = false;

            _mapLabel = NewText("Map Label", font, 11, new Vector2(0f, -392f));
        }

        private RectTransform NewRect(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)) { layer = UiLayer }.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.sizeDelta = size;
            return rect;
        }

        private Text NewText(string name, Font font, int size, Vector2 position)
        {
            var rect = NewRect(name, _panel, new Vector2(300f, size + 8f));
            rect.anchoredPosition = position;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.UpperRight;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        // CAM number and shot name from the live Cinemachine camera; lens from the output camera; focus from the
        // depth of field volume.
        private void UpdateHandle()
        {
            var elapsed = Time.time - _startTime;
            var frames = Mathf.FloorToInt(elapsed * FramesPerSecond);
            var blink = Mathf.Repeat(elapsed, 1f) < 0.6f ? "●" : "○";
            _recordLine.text = $"{blink} REC   {frames / (FramesPerSecond * 3600):00}:" +
                               $"{frames / (FramesPerSecond * 60) % 60:00}:{frames / FramesPerSecond % 60:00}:" +
                               $"{frames % FramesPerSecond:00}";

            var brain = _rig ? _rig.Brain : null;
            var live = brain ? brain.ActiveVirtualCamera as CinemachineCamera : null;
            var number = live && _rig.Shots != null ? System.Array.IndexOf(_rig.Shots, live) + 1 : 0;
            var shot = live ? live.Name.ToUpperInvariant() : "—";
            _handleLine.text = $"CAM {number:00}  /  {shot}";

            var view = brain ? brain.OutputCamera : null;
            var focal = view ? SensorHeightMm * 0.5f / Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) : 0f;
            _lensLine.text = $"{focal:0}MM   {FocusText()}";

            if (!view) return;

            var position = view.transform.position;
            var heading = Mathf.Repeat(view.transform.eulerAngles.y, 360f);
            _positionLine.text = $"X {position.x:0.0}   Y {position.y:0.0}   Z {position.z:0.0}   HDG {heading:000}°";
        }

        private string FocusText()
        {
            var volume = _focus ? _focus.Volume : null;
            if (!volume || !volume.HasInstantiatedProfile()) return "FOCUS —";

            if (!volume.profile.TryGet(out DepthOfField depthOfField) || !depthOfField.active ||
                depthOfField.mode.value != DepthOfFieldMode.Bokeh)
                return "FOCUS ∞";

            var fNumber = depthOfField.aperture.value;
            return $"F{fNumber:0.0}   FOCUS {depthOfField.focusDistance.value:0.0}M";
        }

        private void UpdateMap()
        {
            if (!_forest) return;

            if (_layoutVersion != _forest.LayoutVersion) ReadLayout();

            var view = _rig && _rig.Brain ? _rig.Brain.OutputCamera : null;
            if (view)
            {
                var position = view.transform.position;
                _map.CameraPosition = new Vector2(position.x, position.z);
                _map.CameraHeading = view.transform.eulerAngles.y * Mathf.Deg2Rad;
                _map.CameraFieldOfView = Camera.VerticalToHorizontalFieldOfView(view.fieldOfView, view.aspect) *
                                         Mathf.Deg2Rad;
            }

            var follow = _follow.Get();
            _map.Center = follow ? _map.CameraPosition : Vector2.zero;
            _map.Range = follow ? _followRange.Get() : _forest.AreaRadius * 1.05f;
            _mapLabel.text = $"{(follow ? "LOCAL" : "FOREST")}   R {_map.Range:0}M   N ↑";

            ReadAnimals();
            _map.SetVerticesDirty();
        }

        private void ReadLayout()
        {
            var spline = _forest.Path ? _forest.Path.Spline : null;
            if (spline == null || spline.Count < 2 || _forest.TreeCount == 0) return;

            _layoutVersion = _forest.LayoutVersion;
            _map.Path.Clear();
            for (var i = 0; i < PathPointCount; i++)
            {
                var position = (Vector3)spline.EvaluatePosition(i / (float)PathPointCount);
                _map.Path.Add(new Vector2(position.x, position.z));
            }

            _map.Trees.Clear();
            foreach (var placement in _forest.Placements)
                _map.Trees.Add(new Vector3(placement.Position.x, placement.Position.z, 0.4f + 0.6f * placement.Scale));
        }

        // Animals live on the GPU; their positions are read back a few times a second without stalling.
        private void ReadAnimals()
        {
            if (!_animals.Get() || !_fauna || _fauna.AgentBuffer == null)
            {
                _map.Animals.Clear();
                return;
            }

            if (_readingAnimals || Time.time < _nextAnimalRead) return;

            _readingAnimals = true;
            _nextAnimalRead = Time.time + AnimalReadInterval;
            AsyncGPUReadback.Request(_fauna.AgentBuffer, request =>
            {
                _readingAnimals = false;
                if (request.hasError || !this) return;

                var data = request.GetData<float>();
                _map.Animals.Clear();
                for (var i = 0; i + AgentFloats <= data.Length; i += AgentFloats)
                    _map.Animals.Add(new Vector3(data[i], data[i + 2], Mathf.Clamp(data[i + 12], 0.5f, 2.5f)));
            });
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            const string id = MidiPrefix + "HUD";
            var pressed = new Param<bool>(false);

            // A press flips the setting, so the pad never disagrees with the checkbox.
            pressed.Changed += value =>
            {
                if (value) _on.Set(!_on.Get());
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
