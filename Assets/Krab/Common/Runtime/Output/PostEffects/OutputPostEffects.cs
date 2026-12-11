using System.Collections.Generic;
using Krab.Common.Views;
using UnityEngine;
using UnityEngine.Rendering;

namespace Krab.Common.Output.PostEffects
{
    /// <summary>
    /// Post effects on the final output: after every camera of the frame (the output camera and its stacked layers)
    /// has drawn, the output camera's texture is graded in place, so Syphon / Spout and the previews show it graded.
    /// In order: lens (chromatic aberration, softness), halation, tone (lift / gamma / gain, the black's and white's
    /// places, an S-curve), color cast (split toning, a color matrix), saturation keeping red, grain, vignette, and
    /// last the projector's correction (brightness, contrast, gamma, black floor, max brightness, color temperature,
    /// gains, saturation). Off, it costs nothing.
    /// </summary>
    [SettingsCategory("Common/Output", 31)]
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class OutputPostEffects : MonoBehaviour, ISettingsTarget
    {
        private const int CopyPass = 0;
        private const int SoftPass = 1;
        private const int HalationPass = 2;
        private const int DownPass = 3;
        private const int UpPass = 4;
        private const int FinalPass = 5;
        private const float TemperatureGain = 0.2f;

        private static readonly int SourceId = Shader.PropertyToID("_PostSource");
        private static readonly int SoftId = Shader.PropertyToID("_PostSoft");
        private static readonly int HaloId = Shader.PropertyToID("_PostHalo");
        private static readonly int TargetId = Shader.PropertyToID("_PostTarget");
        private static readonly int SourceSizeId = Shader.PropertyToID("_PostSourceSize");
        private static readonly int FlagsId = Shader.PropertyToID("_PostFlags");
        private static readonly int LensId = Shader.PropertyToID("_PostLens");
        private static readonly int HalationId = Shader.PropertyToID("_PostHalation");
        private static readonly int HaloTintId = Shader.PropertyToID("_PostHaloTint");
        private static readonly int ToneId = Shader.PropertyToID("_PostTone");
        private static readonly int BlackId = Shader.PropertyToID("_PostBlack");
        private static readonly int WhiteId = Shader.PropertyToID("_PostWhite");
        private static readonly int ShadowTintId = Shader.PropertyToID("_PostShadowTint");
        private static readonly int HighTintId = Shader.PropertyToID("_PostHighTint");
        private static readonly int[] MatrixIds =
        {
            Shader.PropertyToID("_PostMatrix0"), Shader.PropertyToID("_PostMatrix1"), Shader.PropertyToID("_PostMatrix2")
        };
        private static readonly int SaturationId = Shader.PropertyToID("_PostSaturation");
        private static readonly int GrainId = Shader.PropertyToID("_PostGrain");
        private static readonly int VignetteId = Shader.PropertyToID("_PostVignette");
        private static readonly int ProjectorId = Shader.PropertyToID("_PostProjector");
        private static readonly int Projector2Id = Shader.PropertyToID("_PostProjector2");
        private static readonly int ProjectorGainId = Shader.PropertyToID("_PostProjectorGain");
        private static readonly int CopyId = Shader.PropertyToID("_PostCopy");

        [SerializeField] private Shader _shader;

        private readonly List<int> _blurIds = new();
        private Camera _camera;
        private Material _material;
        private CommandBuffer _commands;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            if (!_shader) _shader = Shader.Find("Hidden/Krab/Common/OutputPostEffects");
            if (!_shader)
            {
                Debug.LogError($"{nameof(OutputPostEffects)} requires its shader.", this);
                enabled = false;
                return;
            }

            _material = new Material(_shader) { hideFlags = HideFlags.HideAndDontSave };
            _commands = new CommandBuffer { name = "Output Post Effects" };
            for (var i = 0; i < MaxBlurLevels * 2; i++) _blurIds.Add(Shader.PropertyToID("_PostBlur" + i));
            RenderPipelineManager.endContextRendering += OnEndContextRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endContextRendering -= OnEndContextRendering;
            _commands?.Release();
            _commands = null;
            if (_material) Destroy(_material);
            _material = null;
            _blurIds.Clear();
        }

        /// <summary>The shader, set when the Scene is built so a player build includes it.</summary>
        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        // After the frame's cameras: graded only once the output camera (with its stack) has drawn into its texture.
        private void OnEndContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!_on.Get() || !_material || !cameras.Contains(_camera)) return;

            var target = _camera.targetTexture;
            if (!target) return;

            Apply();
            _commands.Clear();
            var size = new Vector4(target.width, target.height, 1f / target.width, 1f / target.height);
            var description = target.descriptor;
            description.depthBufferBits = 0;
            description.msaaSamples = 1;
            _commands.GetTemporaryRT(CopyId, description);
            Draw(target, CopyId, size, size, CopyPass);

            var soft = _lensOn.Get() && _soft.Get() > 0f;
            var halation = _halationOn.Get() && _halation.Get() > 0f;
            var softLevels = soft ? Blur(SoftId, 0, SoftPass, _softLevels.Get(), size) : 0;
            var halationLevels = halation ? Blur(HaloId, MaxBlurLevels, HalationPass, _halationLevels.Get(), size) : 0;
            _material.SetVector(FlagsId, new Vector4(target.sRGB ? 1f : 0f, soft ? 1f : 0f, halation ? 1f : 0f, 0f));

            Draw(CopyId, target, size, size, FinalPass);
            _commands.ReleaseTemporaryRT(CopyId);
            for (var i = 0; i < softLevels; i++) _commands.ReleaseTemporaryRT(_blurIds[i]);
            for (var i = 0; i < halationLevels; i++) _commands.ReleaseTemporaryRT(_blurIds[MaxBlurLevels + i]);
            Graphics.ExecuteCommandBuffer(_commands);
        }

        // Halved by the first pass (as displayed), down the levels and back up to half size, there bound to result.
        // Uses the blur textures from first on; returns how many, to release after the final pass.
        private int Blur(int result, int first, int firstPass, int levels, Vector4 full)
        {
            levels = Mathf.Clamp(levels, 1, MaxBlurLevels);
            var ids = _blurIds.GetRange(first, levels);
            var sizes = new Vector4[levels];
            for (var i = 0; i < levels; i++)
            {
                var width = Mathf.Max(1, (int)full.x >> (i + 1));
                var height = Mathf.Max(1, (int)full.y >> (i + 1));
                sizes[i] = new Vector4(width, height, 1f / width, 1f / height);
                _commands.GetTemporaryRT(ids[i], width, height, 0, FilterMode.Bilinear,
                    RenderTextureFormat.ARGBHalf);
            }

            Draw(CopyId, ids[0], full, sizes[0], firstPass);
            for (var i = 1; i < levels; i++) Draw(ids[i - 1], ids[i], sizes[i - 1], sizes[i], DownPass);
            for (var i = levels - 1; i > 0; i--) Draw(ids[i], ids[i - 1], sizes[i], sizes[i - 1], UpPass);
            _commands.SetGlobalTexture(result, ids[0]);
            return levels;
        }

        private void Draw(RenderTargetIdentifier source, RenderTargetIdentifier target, Vector4 sourceSize,
            Vector4 targetSize, int pass)
        {
            _commands.SetGlobalTexture(SourceId, source);
            _commands.SetGlobalVector(SourceSizeId, sourceSize);
            _commands.SetGlobalVector(TargetId, targetSize);
            _commands.SetRenderTarget(target, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            _commands.DrawProcedural(Matrix4x4.identity, _material, pass, MeshTopology.Triangles, 3);
        }

        // The values as the shader reads them; a group switched off is written as doing nothing.
        private void Apply()
        {
            var lens = _lensOn.Get();
            _material.SetVector(LensId, new Vector4(lens ? _aberration.Get() : 0f, lens ? _soft.Get() : 0f, 0f, 0f));
            _material.SetVector(HalationId, new Vector4(_halationThreshold.Get(), _halation.Get(), 0f, 0f));
            _material.SetColor(HaloTintId, _halationTint.Get());

            var tone = _toneOn.Get();
            _material.SetVector(ToneId, tone
                ? new Vector4(_lift.Get(), _gamma.Get(), _gain.Get(), _curve.Get())
                : new Vector4(0f, 1f, 1f, 0f));
            _material.SetVector(BlackId, tone ? Vector(_black) : Vector4.zero);
            _material.SetVector(WhiteId, tone ? Vector(_white) : Vector4.one);

            var cast = _castOn.Get();
            var shadow = cast ? Vector(_shadowTint) : Vector4.zero;
            shadow.w = _tintPower.Get();
            _material.SetVector(ShadowTintId, shadow);
            _material.SetVector(HighTintId, cast ? Vector(_highTint) : Vector4.zero);
            for (var row = 0; row < 3; row++)
            {
                var values = cast ? Vector(_matrix, row * 3) : Vector4.zero;
                if (!cast) values[row] = 1f;
                _material.SetVector(MatrixIds[row], values);
            }

            var saturation = _saturationOn.Get();
            _material.SetVector(SaturationId, saturation
                ? new Vector4(_saturation.Get(), _keepRed.Get() ? 1f : 0f, Mathf.Repeat(_redHue.Get() / 360f, 1f),
                    _redWidth.Get() / 360f)
                : new Vector4(1f, 0f, 0f, 0f));

            _material.SetVector(GrainId, new Vector4(_grainOn.Get() ? _grain.Get() : 0f, _grainSize.Get(),
                Time.frameCount % 977 * 0.6180339f, 0f));
            var vignette = _vignetteOn.Get();
            _material.SetVector(VignetteId, new Vector4(vignette ? _vignette.Get() : 0f, _vignettePower.Get(),
                vignette ? _vignetteAngle.Get() : 0f, _vignetteMode.Get() == 1 ? 1f : 0f));

            var projector = _projectorOn.Get();
            _material.SetVector(ProjectorId, projector
                ? new Vector4(_brightness.Get(), _contrast.Get(), _projectorGamma.Get(), _blackFloor.Get())
                : new Vector4(0f, 1f, 1f, 0f));
            _material.SetVector(Projector2Id, projector
                ? new Vector4(_maxBrightness.Get(), _projectorSaturation.Get(), 0f, 0f)
                : new Vector4(1f, 1f, 0f, 0f));
            var temperature = projector ? _temperature.Get() * TemperatureGain : 0f;
            var gain = projector ? Vector(_projectorGain) : Vector4.one;
            _material.SetVector(ProjectorGainId,
                new Vector4(gain.x * (1f + temperature), gain.y, gain.z * (1f - temperature), 0f));
        }

        private static Vector4 Vector(PrefsGUI.PrefsFloat[] values, int start = 0) =>
            new(values[start].Get(), values[start + 1].Get(), values[start + 2].Get(), 0f);
    }
}
