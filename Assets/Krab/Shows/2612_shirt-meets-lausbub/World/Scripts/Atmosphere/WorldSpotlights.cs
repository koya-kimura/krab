using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using Unity.Cinemachine;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    /// <summary>
    /// Stage spotlights like a live show's: up to eight cones hung on a bar above the stage, aimed at it, sweeping and
    /// flashing with the beat. The stage is the arrangement's middle (held in front of the camera, or left in the
    /// world during a subject shot), else a point ahead of the camera. Every world shader adds their light
    /// (WorldSpot.hlsl); their beams are drawn through the haze, and <see cref="Dim"/> darkens the rest of the light
    /// (sky, fog, ambient, sun) for them, read by <see cref="WorldAtmosphere"/>.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class WorldSpotlights : MonoBehaviour
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldSpotBeams";
        private const int MaxLights = 8;
        private const int BeamVertices = 32 * 3;
        // How quickly a light turns to a new aim (per second), so random aims glide rather than jump.
        private const float AimSharpness = 6f;

        private static readonly int CountId = Shader.PropertyToID("_WorldSpotCount");
        private static readonly int PositionsId = Shader.PropertyToID("_WorldSpotPositions");
        private static readonly int DirectionsId = Shader.PropertyToID("_WorldSpotDirections");
        private static readonly int ColorsId = Shader.PropertyToID("_WorldSpotColors");
        private static readonly int BeamId = Shader.PropertyToID("_WorldSpotBeam");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _positions = new Vector4[MaxLights];
        private readonly Vector4[] _directions = new Vector4[MaxLights];
        private readonly Vector4[] _colors = new Vector4[MaxLights];
        private readonly Color[] _hues = new Color[MaxLights];
        private readonly float[] _levels = new float[MaxLights];
        private readonly Vector3[] _aims = new Vector3[MaxLights];
        private readonly Vector3[] _randomAims = new Vector3[MaxLights];
        private readonly bool[] _randomOn = new bool[MaxLights];
        private readonly System.Random _random = new();

        private Camera _camera;
        private WorldArrangement _arrangement;
        private Material _material;
        private IBPMManager _bpmManager;
        private long _beatStep = long.MinValue;
        private bool _aimed;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _arrangement = GetComponent<WorldArrangement>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (shader)
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(WorldSpotlights)} could not find the shader {ShaderName}.", this);

            RegisterMidi();
        }

        private void OnEnable()
        {
            CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
        }

        private void OnDisable()
        {
            CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
            Shader.SetGlobalFloat(CountId, 0f);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            Destroy(_material);
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi)
        {
            _bpmManager = bpmManager;
            _midi.Bind(midi);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        /// <summary>How much of the other light (sky, fog, ambient, sun) is taken away while the spots are on.</summary>
        public float Dim => IsOn ? Mathf.Clamp01(_dim.Get()) : 0f;

        /// <summary>
        /// Raised each frame the lights are on, once they hang where they are this frame (after the camera moved):
        /// read <see cref="LightCount"/> and the lights then.
        /// </summary>
        public event System.Action Aimed;

        /// <summary>The camera the lights are seen from.</summary>
        public Camera ViewCamera => _camera;

        /// <summary>How many lights hang this frame; 0 while they are off.</summary>
        public int LightCount { get; private set; }

        public Vector3 LightPosition(int index) => _positions[index];

        /// <summary>The light's color before its strength and flash.</summary>
        public Color LightColor(int index) => _hues[index];

        /// <summary>How lit the light is now by its flash, 0 (out) to 1.</summary>
        public float LightLevel(int index) => _levels[index];

        // After the brain has moved the camera, so the lights hang where the held arrangement is this frame.
        private void OnCameraUpdated(CinemachineBrain brain)
        {
            if (!brain || brain.gameObject != gameObject) return;

            var count = IsOn ? Mathf.Clamp(_count.Get(), 1, MaxLights) : 0;
            Shader.SetGlobalFloat(CountId, count);
            LightCount = count;
            if (count == 0)
            {
                _aimed = false;
                return;
            }

            var view = _camera.transform;
            var stage = _arrangement && _arrangement.TryGetStage(view, out var held)
                ? held
                : new Pose(view.position + view.forward * Mathf.Max(1f, _distance.Get()), view.rotation);
            Aim(stage, count, WorldClock.Beat(_bpmManager));

            Shader.SetGlobalVectorArray(PositionsId, _positions);
            Shader.SetGlobalVectorArray(DirectionsId, _directions);
            Shader.SetGlobalVectorArray(ColorsId, _colors);
            DrawBeams(count, stage);
            Aimed?.Invoke();
        }

        // Hangs the lights on a bar above the stage, aims them by the move and lights them by the flash.
        private void Aim(Pose stage, int count, double beat)
        {
            var step = (long)System.Math.Floor(beat);
            if (step != _beatStep)
            {
                _beatStep = step;
                NewRandomStep(count);
            }

            var width = _width.Get();
            var height = _height.Get();
            var sweep = _sweep.Get();
            var phase = (float)(beat * _speed.Get() / 4.0) * Mathf.PI * 2f;
            var outer = Mathf.Clamp(_angle.Get(), 1f, 80f) * 0.5f * Mathf.Deg2Rad;
            var cosOuter = Mathf.Cos(outer);
            var cosInner = Mathf.Cos(outer * 0.6f);
            var blend = _aimed ? 1f - Mathf.Exp(-AimSharpness * Time.deltaTime) : 1f;
            var strength = _strength.Get();

            for (var i = 0; i < count; i++)
            {
                var across = count > 1 ? i / (count - 1f) * 2f - 1f : 0f;
                var hang = new Vector3(across * width, height, -height * 0.25f);
                var target = Move(i, count, across, phase) * sweep;
                _aims[i] = Vector3.Lerp(_aims[i], target, blend);

                var position = stage.position + stage.rotation * hang;
                var aimAt = stage.position + stage.rotation * _aims[i];
                var direction = (aimAt - position).normalized;
                var reach = (aimAt - position).magnitude * 2f + 20f;
                _positions[i] = new Vector4(position.x, position.y, position.z, reach);
                _directions[i] = new Vector4(direction.x, direction.y, direction.z, cosOuter);
                _hues[i] = ColorOf(i, count);
                _levels[i] = Mathf.Clamp01(Flash(i, count, beat));
                var color = _hues[i] * (strength * _levels[i]);
                _colors[i] = new Vector4(color.r, color.g, color.b, cosInner);
            }

            _aimed = true;
        }

        private void DrawBeams(int count, Pose stage)
        {
            var beam = _beam.Get();
            if (!_material || beam <= 0f) return;

            var length = _height.Get() * 2.5f + 20f;
            _material.SetVector(BeamId, new Vector4(beam * 0.05f, length, 0f, 0f));
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(stage.position, Vector3.one * (length * 2f + _width.Get() * 2f))
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, BeamVertices, count);
        }

        // A fresh random aim and on/off for each light, once a beat.
        private void NewRandomStep(int count)
        {
            for (var i = 0; i < count; i++)
            {
                _randomAims[i] = new Vector3(Next() * 1.2f, Next() * 0.2f, Next() * 0.6f);
                _randomOn[i] = _random.NextDouble() < 0.5;
            }

            float Next() => (float)_random.NextDouble() * 2f - 1f;
        }
    }
}
