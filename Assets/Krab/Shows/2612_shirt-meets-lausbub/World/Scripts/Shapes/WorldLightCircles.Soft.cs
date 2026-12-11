using PrefsGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Krab.Shows.ShirtMeetsLausbub.World.Shapes
{
    // The circles' soft edges: the canvas draws into a texture of its own through a hidden camera (the layers' cameras
    // all draw straight into the output, so the layer has no picture of its own to blur), and that texture is laid onto
    // the layer through WorldLightCirclesSoft.shader, blurred a little.
    public sealed partial class WorldLightCircles
    {
        private const string SoftShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldLightCirclesSoft";
        // The softness is in pixels of a picture this tall; others scale with it.
        private const float SoftnessHeight = 1080f;

        private static readonly int CirclesTextureId = Shader.PropertyToID("_CirclesTexture");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int FlipYId = Shader.PropertyToID("_FlipY");

        [SerializeField, Tooltip("Referenced so player builds include it.")]
        private Shader _softShader;
        [SerializeField, Tooltip("True when the circles' texture reads upside down onto the layer.")]
        private bool _flipSoft;

        // The blur's radius, pixels of a 1080 picture.
        private readonly PrefsFloat _softness = new(Key + "Softness", 3f);
        private Camera _canvasCamera;
        private RenderTexture _texture;
        private Material _softMaterial;

        public Shader SoftShader
        {
            get => _softShader;
            set => _softShader = value;
        }

        // The hidden camera the canvas draws for, rendered before the layer's own; it sees only this layer, where only
        // the canvas draws for it.
        private void CreateSoft()
        {
            var shader = _softShader ? _softShader : Shader.Find(SoftShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(WorldLightCircles)} could not find the shader {SoftShaderName}.", this);
                return;
            }

            _softMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var holder = new GameObject("Light Circles Canvas") { hideFlags = HideFlags.DontSave };
            holder.transform.SetParent(_camera.transform, false);
            holder.layer = gameObject.layer;
            _canvasCamera = holder.AddComponent<Camera>();
            _canvasCamera.CopyFrom(_camera);
            _canvasCamera.clearFlags = CameraClearFlags.SolidColor;
            _canvasCamera.backgroundColor = Color.clear;
            _canvasCamera.cullingMask = 1 << gameObject.layer;
            _canvasCamera.depth = _camera.depth - 0.5f;
            _canvasCamera.allowMSAA = false;
            _canvasCamera.allowHDR = false;
            _canvasCamera.useOcclusionCulling = false;
            _canvasCamera.enabled = false;
            var data = holder.AddComponent<UniversalAdditionalCameraData>();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresColorTexture = false;
            data.requiresDepthTexture = false;
            _canvas.TargetCamera = _canvasCamera;
        }

        private void DestroySoft()
        {
            if (_canvasCamera) Destroy(_canvasCamera.gameObject);
            if (_texture) _texture.Release();
            Destroy(_texture);
            Destroy(_softMaterial);
        }

        // The texture as large as the layer's picture, for the hidden camera this frame.
        private void PrepareSoft(int width, int height)
        {
            if (!_canvasCamera) return;

            if (!_texture || _texture.width != width || _texture.height != height)
            {
                if (_texture)
                {
                    _canvasCamera.targetTexture = null;
                    _texture.Release();
                    Destroy(_texture);
                }

                _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf)
                    { name = "Light Circles", hideFlags = HideFlags.HideAndDontSave };
                _texture.Create();
            }

            _canvasCamera.targetTexture = _texture;
            _canvasCamera.enabled = true;
        }

        // Lays the circles' texture onto the layer, blurred, added or over as the circles are.
        private void LaySoft(bool added)
        {
            if (!_softMaterial || !_texture) return;

            _softMaterial.SetTexture(CirclesTextureId, _texture);
            _softMaterial.SetFloat(SoftnessId, Mathf.Max(0f, _softness.Get()) * _texture.height / SoftnessHeight);
            _softMaterial.SetFloat(FlipYId, _flipSoft ? 1f : 0f);
            _softMaterial.SetFloat(SrcBlendId, (float)BlendMode.One);
            _softMaterial.SetFloat(DstBlendId, (float)(added ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            var renderParams = new RenderParams(_softMaterial)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(_camera.transform.position, Vector3.one * 100000f)
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, 3);
        }
    }
}
