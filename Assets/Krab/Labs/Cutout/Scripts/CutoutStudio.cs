using System.Collections.Generic;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Labs.Cutout
{
    /// <summary>
    /// Renders each <see cref="CutoutSubject"/> under this GameObject with its own camera into a transparent
    /// RenderTexture: lit and fogged meshes on alpha 0, which reads as a cut-out picture. The subjects stay in 3D and
    /// turn with the beat, so the cut-outs are made live. <see cref="Textures"/> follows the subjects' order.
    /// </summary>
    [DisallowMultipleComponent]
    [SettingsCategory("Labs")]
    public sealed class CutoutStudio : MonoBehaviour, ISettingsTarget
    {
        private const float FieldOfView = 25f;
        private const float FramePadding = 1.04f;
        private const int Msaa = 4;

        [Tooltip("The key light for the subjects. Its direction, color and shadow follow the settings.")]
        [SerializeField] private Light _keyLight;

        private readonly PrefsInt _resolution = new("Cutout Resolution", 512);
        private readonly PrefsFloat _spinPerBeat = new("Cutout Spin Degrees Per Beat", 6f);
        private readonly PrefsFloat _cameraPitch = new("Cutout Camera Pitch", 8f);
        private readonly PrefsFloat _lightYaw = new("Cutout Light Yaw", -35f);
        private readonly PrefsFloat _lightPitch = new("Cutout Light Pitch", 40f);
        private readonly PrefsFloat _lightIntensity = new("Cutout Light Intensity", 1.5f);
        private readonly PrefsColor _lightColor = new("Cutout Light Color", new Color(1f, 0.96f, 0.9f));
        private readonly PrefsFloat _shadowStrength = new("Cutout Shadow Strength", 0.6f);
        private readonly PrefsColor _ambientColor = new("Cutout Ambient Color", new Color(0.62f, 0.65f, 0.7f));
        private readonly PrefsBool _fog = new("Cutout Fog", true);
        private readonly PrefsColor _fogColor = new("Cutout Fog Color", new Color(0.89f, 0.91f, 0.91f));
        private readonly PrefsFloat _fogNear = new("Cutout Fog Near", 0f);
        private readonly PrefsFloat _fogFar = new("Cutout Fog Far", 6f);

        private readonly List<Capture> _captures = new();
        private readonly List<RenderTexture> _textures = new();

        private IBPMManager _bpmManager;
        private int _builtResolution;

        // Saved around each capture camera, so the per-subject fog does not leak into other cameras.
        private bool _savedFog;
        private FogMode _savedFogMode;
        private Color _savedFogColor;
        private float _savedFogStart;
        private float _savedFogEnd;

        private void Start()
        {
            foreach (var subject in GetComponentsInChildren<CutoutSubject>())
                _captures.Add(CreateCapture(subject));

            BuildTextures();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
        }

        private void Update()
        {
            if (Mathf.Clamp(_resolution.Get(), 64, 2048) != _builtResolution) BuildTextures();

            float turn = (float)(CurrentBeat() * _spinPerBeat.Get());
            var view = Quaternion.Euler(_cameraPitch.Get(), 0f, 0f);
            foreach (var capture in _captures)
            {
                capture.Subject.Turn(turn);
                PlaceCamera(capture, view);
            }

            ApplyLighting();
        }

        private void OnDestroy()
        {
            ReleaseTextures();
        }

        /// <summary>One transparent texture per subject, in the subjects' order. Replaced when the resolution changes.</summary>
        public IReadOnlyList<RenderTexture> Textures => _textures;

        public Light KeyLight
        {
            get => _keyLight;
            set => _keyLight = value;
        }

        public string SettingsTitle => "Cutout Studio";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_captures.Count} subjects · {_builtResolution}px"),
                ui.Slider(_resolution, "Resolution (px)", 128, 1024),
                ui.Slider(_spinPerBeat, "Spin (deg / beat)", -45f, 45f),
                ui.Slider(_cameraPitch, "Camera Pitch", -60f, 80f),
                ui.Fold("Light",
                    ui.Slider(_lightYaw, "Yaw", -180f, 180f),
                    ui.Slider(_lightPitch, "Pitch", -10f, 90f),
                    ui.Slider(_lightIntensity, "Intensity", 0f, 4f),
                    ui.Color(_lightColor, "Color"),
                    ui.Slider(_shadowStrength, "Shadow Strength", 0f, 1f),
                    ui.Color(_ambientColor, "Ambient Color")),
                ui.Fold("Fog",
                    ui.Label("Near / Far: radii from the subject's front. 2 is its back."),
                    ui.Toggle(_fog, "Fog"),
                    ui.Color(_fogColor, "Color"),
                    ui.Slider(_fogNear, "Near", -2f, 4f),
                    ui.Slider(_fogFar, "Far", 0f, 12f)));
        }

        [Inject]
        public void Construct(IBPMManager bpmManager)
        {
            _bpmManager = bpmManager;
        }

        private Capture CreateCapture(CutoutSubject subject)
        {
            var cameraObject = new GameObject($"Capture {subject.name}", typeof(Camera));
            cameraObject.transform.SetParent(transform, false);

            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = FieldOfView;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            // Before the output camera, so the textures are fresh when the collage samples them.
            camera.depth = -10f;

            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderType = CameraRenderType.Base;
            // Post-processing would overwrite the alpha that makes the cut-out.
            cameraData.renderPostProcessing = false;
            cameraData.antialiasing = AntialiasingMode.None;
            cameraData.renderShadows = true;

            float distance = subject.Radius * FramePadding / Mathf.Sin(FieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Capture(subject, camera, distance);
        }

        // Each camera looks at its subject's center from the same angle; the near and far planes hug the subject so
        // the other subjects never show up.
        private static void PlaceCamera(Capture capture, Quaternion view)
        {
            var center = capture.Subject.Center;
            var cameraTransform = capture.Camera.transform;
            cameraTransform.SetPositionAndRotation(center + view * (Vector3.back * capture.Distance), view);

            float radius = capture.Subject.Radius;
            capture.Camera.nearClipPlane = Mathf.Max(capture.Distance - radius * 1.2f, 0.01f);
            capture.Camera.farClipPlane = capture.Distance + radius * 1.2f;
        }

        private void ApplyLighting()
        {
            var ambient = _ambientColor.Get().linear;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(ambient);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ambientColor.Get();
            RenderSettings.ambientProbe = probe;

            if (!_keyLight) return;

            _keyLight.transform.rotation = Quaternion.Euler(_lightPitch.Get(), _lightYaw.Get(), 0f);
            _keyLight.intensity = _lightIntensity.Get();
            _keyLight.color = _lightColor.Get();
            _keyLight.shadowStrength = _shadowStrength.Get();
        }

        // Fog is global, so it is set for each capture camera from that subject's distance and put back afterwards.
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            var capture = Find(camera);
            if (capture == null) return;

            _savedFog = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogStart = RenderSettings.fogStartDistance;
            _savedFogEnd = RenderSettings.fogEndDistance;

            float front = capture.Distance - capture.Subject.Radius;
            float radius = capture.Subject.Radius;
            RenderSettings.fog = _fog.Get();
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = _fogColor.Get();
            RenderSettings.fogStartDistance = front + _fogNear.Get() * radius;
            RenderSettings.fogEndDistance = front + Mathf.Max(_fogFar.Get(), _fogNear.Get() + 0.01f) * radius;
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (Find(camera) == null) return;

            RenderSettings.fog = _savedFog;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogStartDistance = _savedFogStart;
            RenderSettings.fogEndDistance = _savedFogEnd;
        }

        private Capture Find(Camera camera)
        {
            foreach (var capture in _captures)
            {
                if (capture.Camera == camera) return capture;
            }

            return null;
        }

        private void BuildTextures()
        {
            ReleaseTextures();
            _builtResolution = Mathf.Clamp(_resolution.Get(), 64, 2048);

            foreach (var capture in _captures)
            {
                var descriptor = new RenderTextureDescriptor(_builtResolution, _builtResolution,
                    GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D24_UNorm_S8_UInt)
                {
                    msaaSamples = Msaa
                };
                var texture = new RenderTexture(descriptor)
                {
                    name = $"Cutout {capture.Subject.name}",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                texture.Create();
                capture.Camera.targetTexture = texture;
                _textures.Add(texture);
            }
        }

        private void ReleaseTextures()
        {
            foreach (var capture in _captures)
            {
                if (capture.Camera) capture.Camera.targetTexture = null;
            }

            foreach (var texture in _textures)
            {
                texture.Release();
                Destroy(texture);
            }

            _textures.Clear();
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * 2.0;

        private sealed class Capture
        {
            public Capture(CutoutSubject subject, Camera camera, float distance)
            {
                Subject = subject;
                Camera = camera;
                Distance = distance;
            }

            public CutoutSubject Subject { get; }
            public Camera Camera { get; }
            public float Distance { get; }
        }
    }
}
