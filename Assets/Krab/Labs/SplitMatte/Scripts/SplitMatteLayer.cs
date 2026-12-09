using System.IO;
using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Labs.SplitMatte
{
    /// <summary>
    /// Splits the screen into a solid color and a photo, and draws the photo's masked subject on the solid side
    /// too, so the subject reads as one piece across the split. Draws one full-screen quad on this camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [SettingsCategory("Labs")]
    public sealed class SplitMatteLayer : MonoBehaviour, ISettingsTarget
    {
        private const string ShaderName = "Hidden/Krab/Labs/SplitMatte";
        private const string FolderName = "Labs/SplitMatte";

        private static readonly int PhotoId = Shader.PropertyToID("_Photo");
        private static readonly int MaskId = Shader.PropertyToID("_Mask");
        private static readonly int SolidColorId = Shader.PropertyToID("_SolidColor");
        private static readonly int PhotoAspectId = Shader.PropertyToID("_PhotoAspect");
        private static readonly int PhotoViewId = Shader.PropertyToID("_PhotoView");
        private static readonly int SplitId = Shader.PropertyToID("_Split");
        private static readonly int SubjectId = Shader.PropertyToID("_Subject");
        private static readonly int WindowsId = Shader.PropertyToID("_Windows");
        private static readonly int WindowParamsId = Shader.PropertyToID("_WindowParams");

        // Referenced so player builds include the shader.
        [SerializeField] private Shader _shader;
        [Tooltip("Looked up in StreamingAssets/Private/Labs/SplitMatte, then StreamingAssets/Krab/Labs/SplitMatte.")]
        [SerializeField] private string _photoFile = "photo.jpg";
        [Tooltip("Same framing as the photo; only its alpha is used. Any resolution with the same aspect works.")]
        [SerializeField] private string _maskFile = "mask.png";

        private readonly PrefsColor _solidColor = new("SplitMatte Solid Color", new Color(1f, 0.8f, 0.2f));
        private readonly PrefsFloat _splitPosition = new("SplitMatte Split Position", 0.5f);
        private readonly PrefsFloat _splitAngle = new("SplitMatte Split Angle", 0f);
        private readonly PrefsFloat _feather = new("SplitMatte Feather", 0f);
        private readonly PrefsBool _swapSides = new("SplitMatte Swap Sides", false);
        private readonly PrefsFloat _zoom = new("SplitMatte Photo Zoom", 1f);
        private readonly PrefsFloat _panX = new("SplitMatte Photo Pan X", 0f);
        private readonly PrefsFloat _panY = new("SplitMatte Photo Pan Y", 0f);
        private readonly PrefsBool _subjectOnSolid = new("SplitMatte Subject On Solid Side", true);
        private readonly PrefsBool _silhouetteOnPhoto = new("SplitMatte Silhouette On Photo Side", false);
        private readonly PrefsFloat _sweepAmount = new("SplitMatte Sweep Amount", 0f);
        private readonly PrefsFloat _sweepBeats = new("SplitMatte Sweep Beats", 8f);
        private readonly SplitMatteWindows _windows = new();
        private readonly Vector4[] _windowData = new Vector4[SplitMatteWindows.MaxCount];

        private Camera _camera;
        private Material _material;
        private Mesh _quad;
        private Texture2D _photo;
        private Texture2D _mask;
        private IBPMManager _bpmManager;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(SplitMatteLayer)} could not find the shader {ShaderName}.", this);
                return;
            }

            _photo = LoadTexture(_photoFile);
            _mask = LoadTexture(_maskFile);
            if (!_photo)
            {
                Debug.LogError($"{nameof(SplitMatteLayer)} could not load the photo {_photoFile}.", this);
                return;
            }

            if (!_mask) Debug.LogWarning($"{nameof(SplitMatteLayer)} could not load the mask {_maskFile}.", this);

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _quad = CreateUnitQuad();
        }

        private void Update()
        {
            if (!_material) return;

            _material.SetTexture(PhotoId, _photo);
            _material.SetTexture(MaskId, _mask ? _mask : Texture2D.blackTexture);
            _material.SetColor(SolidColorId, _solidColor.Get());
            _material.SetVector(PhotoAspectId, new Vector4((float)_photo.width / _photo.height, 0f, 0f, 0f));
            _material.SetVector(PhotoViewId, new Vector4(_panX.Get(), _panY.Get(), _zoom.Get(), 0f));
            _material.SetVector(SplitId, new Vector4(SplitPosition(), _splitAngle.Get() * Mathf.Deg2Rad,
                _feather.Get(), _swapSides.Get() ? 1f : 0f));
            _material.SetVector(SubjectId, new Vector4(_subjectOnSolid.Get() ? 1f : 0f,
                _silhouetteOnPhoto.Get() ? 1f : 0f, 0f, 0f));

            int windowCount = _windows.Fill(_windowData, _camera.pixelWidth, _camera.pixelHeight,
                _splitPosition.Get(), CurrentBeat());
            _material.SetVectorArray(WindowsId, _windowData);
            _material.SetVector(WindowParamsId, new Vector4(windowCount, _windows.Shape, 0f, 0f));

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
            Destroy(_material);
            Destroy(_quad);
            Destroy(_photo);
            Destroy(_mask);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public string SettingsTitle => "Split Matte";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label($"Images: StreamingAssets/Private/{FolderName}/ ({_photoFile}, {_maskFile})"),
                ui.Color(_solidColor, "Solid Color"),
                ui.Slider(_splitPosition, "Split Position", 0f, 1f),
                ui.Slider(_splitAngle, "Split Angle", -90f, 90f),
                ui.Slider(_feather, "Feather (px)", 0f, 200f),
                ui.Toggle(_swapSides, "Swap Sides"),
                ui.Slider(_sweepAmount, "Sweep Amount", 0f, 0.5f),
                ui.Slider(_sweepBeats, "Sweep Beats", 1f, 32f),
                ui.Slider(_zoom, "Photo Zoom", 1f, 4f),
                ui.Slider(_panX, "Photo Pan X", -0.5f, 0.5f),
                ui.Slider(_panY, "Photo Pan Y", -0.5f, 0.5f),
                ui.Toggle(_subjectOnSolid, "Subject On Solid Side"),
                ui.Toggle(_silhouetteOnPhoto, "Silhouette On Photo Side"),
                _windows.CreateSettings(ui));
        }

        [Inject]
        public void Construct(IBPMManager bpmManager)
        {
            _bpmManager = bpmManager;
        }

        // Swings the split back and forth once per Sweep Beats, locked to the beat when a BPM manager is present.
        private float SplitPosition()
        {
            float amount = _sweepAmount.Get();
            if (amount <= 0f) return _splitPosition.Get();

            double phase = CurrentBeat() / Mathf.Max(_sweepBeats.Get(), 0.25f);
            return _splitPosition.Get() + amount * Mathf.Sin((float)(phase * 2.0 * Mathf.PI));
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time;

        private static Texture2D LoadTexture(string fileName)
        {
            foreach (var root in new[] { "Private", "Krab" })
            {
                var path = Path.Combine(Application.streamingAssetsPath, root, FolderName, fileName);
                if (!File.Exists(path)) continue;

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                {
                    name = fileName,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear
                };
                if (texture.LoadImage(File.ReadAllBytes(path), true)) return texture;

                Destroy(texture);
            }

            return null;
        }

        private static Mesh CreateUnitQuad()
        {
            var corners = new[] { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(0f, 1f), new Vector3(1f, 1f) };
            var mesh = new Mesh
            {
                name = "SplitMatte Quad",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = corners,
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };

            // Positions are placed in the shader; the bounds only need to keep the quad from being culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }
    }
}
