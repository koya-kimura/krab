using System.Collections.Generic;
using System.Linq;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using Krab.Console.Prefs;
using PrefsGUI;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEngine.Splines;

namespace Krab.Shows.ShirtMeetsLausbub.World.Sento
{
    /// <summary>
    /// The bathhouse of <see cref="SentoLayout"/>, drawn in the same clay as the Skyline city (procedural draws: the
    /// boxes, the buckets as Skyline pieces, and the fogged mirrors), filmed with the Arbor
    /// cameras. Also lays the walking loop for the dolly shots.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class SentoBath : MonoBehaviour, IConsoleSettings, IArborStage, IWorldCutoutSubjects
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylineBuilding";
        private const string PieceShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece";
        private const string MirrorShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SentoMirror";
        private const int VerticesPerBox = 36;
        private const int VerticesPerMirror = 6;
        private const float BoundsHeight = 40f;
        private const float CornerCut = 1f;

        private const string PieceIdPassName = "SkylinePieceId";

        private static readonly int BoxesId = Shader.PropertyToID("_Boxes");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int PiecesId = Shader.PropertyToID("_Pieces");
        private static readonly int MirrorsId = Shader.PropertyToID("_Mirrors");
        private static readonly int MirrorParamsId = Shader.PropertyToID("_MirrorParams");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeId = Shader.PropertyToID("_Shade");
        private static readonly int CutoutIdBaseId = Shader.PropertyToID("_CutoutIdBase");

        // Referenced so player builds include them.
        [SerializeField] private Shader _shader;
        [SerializeField] private Shader _pieceShader;
        [SerializeField] private Shader _mirrorShader;
        [SerializeField] private SplineContainer _path;

        private readonly PrefsColor _color = new("Sento Color", new Color(0.88f, 0.86f, 0.83f));
        private readonly PrefsFloat _faceContrast = new("Sento Face Contrast", 1f);
        private readonly PrefsFloat _mirrorFog = new("Sento Mirror Fog", 1f);
        private readonly PrefsFloat _dropletSize = new("Sento Mirror Droplet Size", 0.003f);

        private Camera _camera;
        private Material _material;
        private Material _pieceMaterial;
        private Material _mirrorMaterial;
        private GraphicsBuffer _boxBuffer;
        private GraphicsBuffer _visibleBuffer;
        private GraphicsBuffer _pieceBuffer;
        private GraphicsBuffer _mirrorBuffer;
        private int _boxCount;
        private int _pieceCount;
        private MaterialPropertyBlock _idProperties;
        private int _mirrorCount;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            _material = CreateMaterial(_shader, ShaderName);
            _pieceMaterial = CreateMaterial(_pieceShader, PieceShaderName);
            _mirrorMaterial = CreateMaterial(_mirrorShader, MirrorShaderName);
            if (!_material || !_pieceMaterial || !_mirrorMaterial)
            {
                enabled = false;
                return;
            }

            var pieces = new List<SkylinePiece>();
            var places = new List<SentoLayout.MirrorPlace>();
            List<SkylineLayout.Box> boxes = SentoLayout.Build(pieces, places);
            _boxCount = boxes.Count;
            _boxBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _boxCount, SkylineLayout.Box.Stride);
            _boxBuffer.SetData(boxes);
            // The building shader reads boxes through a list of those in view (for the city); here, all of them.
            _visibleBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _boxCount, sizeof(uint));
            _visibleBuffer.SetData(Enumerable.Range(0, _boxCount).Select(i => (uint)i).ToArray());
            _pieceCount = pieces.Count;
            _pieceBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(_pieceCount, 1),
                SkylinePiece.Stride);
            _pieceBuffer.SetData(pieces);

            _mirrorCount = places.Count;
            _mirrorBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(_mirrorCount, 1),
                SentoLayout.MirrorPlace.Stride);
            _mirrorBuffer.SetData(places);

            if (_path) BuildLoop(_path.Spline);
        }

        private void Update()
        {
            if (_boxBuffer == null) return;

            ApplyLook(_material);
            _material.SetBuffer(BoxesId, _boxBuffer);
            _material.SetBuffer(VisibleId, _visibleBuffer);
            Graphics.RenderPrimitives(Params(_material), MeshTopology.Triangles, VerticesPerBox, _boxCount);

            if (_pieceCount > 0)
            {
                ApplyLook(_pieceMaterial);
                _pieceMaterial.SetBuffer(PiecesId, _pieceBuffer);
                Graphics.RenderPrimitives(Params(_pieceMaterial), MeshTopology.Triangles,
                    SkylinePiece.VerticesPerPiece, _pieceCount);
            }

            if (_mirrorCount > 0)
            {
                ApplyLook(_mirrorMaterial);
                _mirrorMaterial.SetBuffer(MirrorsId, _mirrorBuffer);
                _mirrorMaterial.SetVector(MirrorParamsId,
                    new Vector4(_mirrorFog.Get(), _dropletSize.Get(), 0f, 0f));
                Graphics.RenderPrimitives(Params(_mirrorMaterial), MeshTopology.Triangles, VerticesPerMirror,
                    _mirrorCount);
            }
        }

        private void OnDestroy()
        {
            _boxBuffer?.Release();
            _visibleBuffer?.Release();
            _pieceBuffer?.Release();
            _mirrorBuffer?.Release();
            Destroy(_material);
            Destroy(_pieceMaterial);
            Destroy(_mirrorMaterial);
        }

        public float AreaRadius => 9f;

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public Shader PieceShader
        {
            get => _pieceShader;
            set => _pieceShader = value;
        }

        public Shader MirrorShader
        {
            get => _mirrorShader;
            set => _mirrorShader = value;
        }

        public SplineContainer Path
        {
            get => _path;
            set => _path = value;
        }

        /// <summary>The buckets and stools (WorldCutoutIds.Bath + index); the walls, floor and baths are not cut.</summary>
        public void DrawIds(RasterCommandBuffer commands)
        {
            var count = Mathf.Min(_pieceCount, WorldCutoutIds.Capacity(WorldCutoutIds.Bath, WorldCutoutIds.Scenery));
            if (!_pieceMaterial || _pieceBuffer == null || count == 0) return;

            _idProperties ??= new MaterialPropertyBlock();
            _idProperties.SetBuffer(PiecesId, _pieceBuffer);
            _idProperties.SetFloat(CutoutIdBaseId, WorldCutoutIds.Bath);
            commands.DrawProcedural(Matrix4x4.identity, _pieceMaterial, _pieceMaterial.FindPass(PieceIdPassName),
                MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, count, _idProperties);
        }

        public string SettingsTitle => "Sento Bath";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Label(() => $"{_boxCount} boxes, {_pieceCount} buckets, {_mirrorCount} mirrors"),
                ui.Color(_color, "Color"),
                ui.Slider(_faceContrast, "Face Contrast", 0f, 1f),
                ui.Slider(_mirrorFog, "Mirror Fog", 0f, 1f),
                ui.Slider(_dropletSize, "Droplet Size", 0f, 0.008f));
        }

        private Material CreateMaterial(Shader assigned, string shaderName)
        {
            var shader = assigned ? assigned : Shader.Find(shaderName);
            if (shader) return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            Debug.LogError($"{nameof(SentoBath)} could not find the shader {shaderName}.", this);
            return null;
        }

        private void ApplyLook(Material material)
        {
            material.SetColor(ColorId, _color.Get());
            // No darkening toward the ground: that is for streets between tall buildings.
            material.SetVector(ShadeId, new Vector4(0f, _faceContrast.Get(), 0f, 0f));
        }

        private RenderParams Params(Material material)
        {
            return new RenderParams(material)
            {
                camera = _camera,
                layer = gameObject.layer,
                // Down to the sea floor, up to the chimney's top, out to the yard.
                worldBounds = new Bounds(new Vector3(0f, BoundsHeight * 0.5f - 6f, 0f),
                    new Vector3(SentoLayout.Reach * 2f, BoundsHeight, SentoLayout.Reach * 2f))
            };
        }

        // The loop's corners cut so the dolly turns smoothly.
        private static void BuildLoop(Spline spline)
        {
            var corners = SentoLayout.Loop();
            spline.Clear();
            for (var i = 0; i < corners.Length; i++)
            {
                var previous = corners[(i + corners.Length - 1) % corners.Length];
                var corner = corners[i];
                var next = corners[(i + 1) % corners.Length];
                var cutIn = corner + (previous - corner).normalized * CornerCut;
                var cutOut = corner + (next - corner).normalized * CornerCut;
                spline.Add(new BezierKnot(new float3(cutIn.x, 0f, cutIn.y)), TangentMode.AutoSmooth);
                spline.Add(new BezierKnot(new float3(cutOut.x, 0f, cutOut.y)), TangentMode.AutoSmooth);
            }

            spline.Closed = true;
        }
    }
}
