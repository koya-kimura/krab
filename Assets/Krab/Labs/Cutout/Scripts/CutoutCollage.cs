using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Labs.Cutout
{
    /// <summary>
    /// Pastes the studio's live cut-outs onto a plain background as a collage. Each cut-out is one quad on this
    /// camera, drawn back to front; an optional paper outline and drop shadow are made from the cut-out's alpha.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [SettingsCategory("Labs")]
    public sealed class CutoutCollage : MonoBehaviour, ISettingsTarget
    {
        private const string ShaderName = "Hidden/Krab/Labs/CutoutCollage";

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SpriteId = Shader.PropertyToID("_Sprite");
        private static readonly int KindId = Shader.PropertyToID("_Kind");
        private static readonly int BackgroundColorId = Shader.PropertyToID("_BackgroundColor");
        private static readonly int OutlineId = Shader.PropertyToID("_Outline");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int ShadowId = Shader.PropertyToID("_Shadow");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");

        [SerializeField] private CutoutStudio _studio;
        // Referenced so player builds include the shader.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _background = new("Cutout Collage Background", true);
        private readonly PrefsColor _backgroundColor = new("Cutout Collage Background Color",
            new Color(0.89f, 0.91f, 0.91f));
        private readonly PrefsFloat _outline = new("Cutout Collage Outline", 0f);
        private readonly PrefsColor _outlineColor = new("Cutout Collage Outline Color", Color.white);
        private readonly PrefsFloat _shadowOffset = new("Cutout Collage Shadow Offset", 0f);
        private readonly PrefsFloat _shadowAngle = new("Cutout Collage Shadow Angle", 45f);
        private readonly PrefsFloat _shadowSoftness = new("Cutout Collage Shadow Softness", 8f);
        private readonly PrefsFloat _shadowOpacity = new("Cutout Collage Shadow Opacity", 0.25f);
        private readonly CutoutCollageLayout _layout = new();
        private readonly CutoutSprite[] _sprites = new CutoutSprite[CutoutCollageLayout.MaxCount];
        // One block per draw: draws are queued, so a shared block would leave every quad with the last texture.
        private readonly MaterialPropertyBlock[] _blocks = new MaterialPropertyBlock[CutoutCollageLayout.MaxCount];

        private Camera _camera;
        private Material _material;
        private MaterialPropertyBlock _backgroundBlock;
        private Mesh _quad;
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
                Debug.LogError($"{nameof(CutoutCollage)} could not find the shader {ShaderName}.", this);
                return;
            }

            if (!_studio) Debug.LogError($"{nameof(CutoutCollage)} requires a {nameof(CutoutStudio)}.", this);

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _quad = CreateUnitQuad();
            _backgroundBlock = new MaterialPropertyBlock();
            _backgroundBlock.SetFloat(KindId, 1f);
            for (int index = 0; index < _blocks.Length; index++) _blocks[index] = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (!_material) return;

            _material.SetColor(BackgroundColorId, _backgroundColor.Get());
            _material.SetVector(OutlineId, new Vector4(_outline.Get(), 0f, 0f, 0f));
            _material.SetColor(OutlineColorId, _outlineColor.Get());
            float angle = _shadowAngle.Get() * Mathf.Deg2Rad;
            _material.SetVector(ShadowId, new Vector4(Mathf.Cos(angle) * _shadowOffset.Get(),
                Mathf.Sin(angle) * _shadowOffset.Get(), _shadowSoftness.Get(), _shadowOpacity.Get()));
            _material.SetColor(ShadowColorId, Color.black);

            int priority = 0;
            if (_background.Get()) Draw(_backgroundBlock, priority++);

            if (!_studio) return;

            var textures = _studio.Textures;
            int count = _layout.Fill(_sprites, textures.Count, _camera.pixelWidth, _camera.pixelHeight,
                CurrentBeat());
            for (int index = 0; index < count; index++)
            {
                var sprite = _sprites[index];
                var texture = textures[sprite.Subject];
                if (!texture) continue;

                var block = _blocks[index];
                block.SetFloat(KindId, 0f);
                block.SetTexture(MainTexId, texture);
                // The sign of the size carries the mirror flip.
                block.SetVector(SpriteId, new Vector4(sprite.Center.x, sprite.Center.y,
                    sprite.Flip ? -sprite.Size : sprite.Size, sprite.Rotation));
                Draw(block, priority++);
            }
        }

        private void OnDestroy()
        {
            Destroy(_material);
            Destroy(_quad);
        }

        public CutoutStudio Studio
        {
            get => _studio;
            set => _studio = value;
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public string SettingsTitle => "Cutout Collage";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_background, "Background"),
                ui.Color(_backgroundColor, "Background Color"),
                _layout.CreateSettings(ui),
                ui.Fold("Edge",
                    ui.Slider(_outline, "Outline (px)", 0f, 24f),
                    ui.Color(_outlineColor, "Outline Color"),
                    ui.Slider(_shadowOffset, "Shadow Offset (px)", 0f, 60f),
                    ui.Slider(_shadowAngle, "Shadow Angle", -180f, 180f),
                    ui.Slider(_shadowSoftness, "Shadow Softness (px)", 0f, 40f),
                    ui.Slider(_shadowOpacity, "Shadow Opacity", 0f, 1f)));
        }

        [Inject]
        public void Construct(IBPMManager bpmManager)
        {
            _bpmManager = bpmManager;
        }

        // Transparent draws sort by priority first, which keeps the paste-up order.
        private void Draw(MaterialPropertyBlock block, int priority)
        {
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f),
                matProps = block,
                rendererPriority = priority
            };
            Graphics.RenderMesh(renderParams, _quad, 0, Matrix4x4.identity);
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * 2.0;

        private static Mesh CreateUnitQuad()
        {
            var mesh = new Mesh
            {
                name = "Cutout Collage Quad",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[]
                    { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(0f, 1f), new Vector3(1f, 1f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };

            // Positions are placed in the shader; the bounds only need to keep the quad from being culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }
    }
}
