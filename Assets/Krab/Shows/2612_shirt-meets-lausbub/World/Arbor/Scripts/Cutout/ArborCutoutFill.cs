using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Shows.ShirtMeetsLausbub.World.Arbor.Fauna;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cutout
{
    /// <summary>
    /// The world's subjects (animals, sea life, cars, buckets, buildings, trees), found by the ids they draw. Says which
    /// of them make the subject layer (by kind and a share of them); the rest is the background layer. Runs
    /// <see cref="ArborCutoutFillPass"/> on the world camera, after its screen effects, with
    /// <see cref="ArborLayerEffects"/>'s look (paint, lines, mosaic, stretch, held frames).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ArborCutoutFill : MonoBehaviour
    {
        [SerializeField] private ArborFauna _fauna;
        [SerializeField] private ArborLayerEffects _effects;

        private Camera _camera;
        private ArborCutoutFillPass _pass;
        private List<IWorldCutoutSubjects> _subjects;
        private int _pick;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (!_effects) _effects = GetComponent<ArborLayerEffects>();
        }

        private void Start()
        {
            _pass = new ArborCutoutFillPass();
            RegisterMidi();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void OnDestroy()
        {
            _midi.Clear();
            _pass?.Dispose();
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi)
        {
            _midi.Bind(midi);
        }

        /// <summary>Kinds in the subject layer (1 on, 0 off): animals, sea life, cars, buckets.</summary>
        public Vector4 Kinds => new(On(WorldCutoutKind.Animal), On(WorldCutoutKind.SeaLife), On(WorldCutoutKind.Vehicle),
            On(WorldCutoutKind.BathPiece));

        /// <summary>Kinds in the subject layer (1 on, 0 off): buildings, trees.</summary>
        public Vector4 ScenicKinds => new(On(WorldCutoutKind.Building), On(WorldCutoutKind.Tree), 0f, 0f);

        /// <summary>The share of the chosen kinds' subjects in the subject layer.</summary>
        public float Share => _share.Get();

        /// <summary>Which subjects the share picks; changed by the pad.</summary>
        public int Pick => _pick;

        public ArborFauna Fauna
        {
            get => _fauna;
            set => _fauna = value;
        }

        public ArborLayerEffects Effects
        {
            get => _effects;
            set => _effects = value;
        }

        private float On(WorldCutoutKind kind) => _kinds[(int)kind - 1].On.Get() ? 1f : 0f;

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _pass == null || !_effects || !_effects.isActiveAndEnabled || !_effects.Material)
                return;

            _subjects ??= WorldCutoutSubjects.Find(gameObject, _fauna, _fauna ? _fauna.Forest : null);
            _pass.Setup(_subjects, _effects.Material, _effects.Hold, _effects.FeedbackOn, _effects.FeedbackClears);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }
    }
}
