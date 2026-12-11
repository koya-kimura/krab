using Krab.Common.Midi.Bindings;
using Krab.Common.Timing;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using Unity.Cinemachine;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    /// <summary>
    /// Spotlights hung on a bar across the top of the picture: the bar stays where it is on the screen whatever the
    /// shot, and each head turns about the screen's horizontal axis. Pointing down or ahead it lights the world as a
    /// spotlight (every world shader adds its light, WorldSpot.hlsl, and its beam is drawn through the haze). Turned
    /// toward the camera (at 90, straight at it) its light is cut at the screen plane in front of the camera, and
    /// where it crosses that plane a circle of the cone's size shows on the layer above (WorldLightCircles), coming up
    /// from the bottom of the picture, as if it lit the performer in the room; the world's share of it fades as the
    /// circle comes on. Tilt, pan and brightness each move by an effect (a wave, its phase spread
    /// over the bar). <see cref="Dim"/> darkens the rest of the light for them, read by <see cref="WorldAtmosphere"/>.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class WorldSpotlights : MonoBehaviour, IWorldCutoutSubjects
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldSpotBeams";
        private const int MaxLights = 8;
        private const int BeamVertices = 32 * 3;
        // Light is cut over this many meters at the screen plane.
        private const float ScreenSoftness = 0.25f;

        private static readonly int CountId = Shader.PropertyToID("_WorldSpotCount");
        private static readonly int PositionsId = Shader.PropertyToID("_WorldSpotPositions");
        private static readonly int DirectionsId = Shader.PropertyToID("_WorldSpotDirections");
        private static readonly int ColorsId = Shader.PropertyToID("_WorldSpotColors");
        private static readonly int ScreenId = Shader.PropertyToID("_WorldSpotScreen");
        private static readonly int BeamId = Shader.PropertyToID("_WorldSpotBeam");
        private static readonly int ShapeId = Shader.PropertyToID("_WorldSpotShape");
        private static readonly int ShapeParamsId = Shader.PropertyToID("_WorldSpotShapeParams");
        private static readonly int RightsId = Shader.PropertyToID("_WorldSpotRights");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _positions = new Vector4[MaxLights];
        private readonly Vector4[] _directions = new Vector4[MaxLights];
        private readonly Vector4[] _colors = new Vector4[MaxLights];
        private readonly Vector4[] _rights = new Vector4[MaxLights];
        private readonly Color[] _hues = new Color[MaxLights];
        private readonly float[] _levels = new float[MaxLights];
        private readonly float[] _circleShares = new float[MaxLights];
        private readonly Vector2[] _circleCenters = new Vector2[MaxLights];
        private readonly float[] _circleSizes = new float[MaxLights];
        private readonly Vector3[] _pivots = new Vector3[MaxLights];
        private readonly Quaternion[] _heads = new Quaternion[MaxLights];
        private readonly Quaternion[] _yokes = new Quaternion[MaxLights];

        private Camera _camera;
        private Material _material;
        private IBPMManager _bpmManager;
        private WorldLayerEffects _effects;
        private WorldCameraRig _rig;
        private SkylineCity _city;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _city = GetComponent<SkylineCity>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (shader)
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(WorldSpotlights)} could not find the shader {ShaderName}.", this);

            CreateRig();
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
            DestroyRig();
            Destroy(_material);
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] WorldLayerEffects effects, [Nullable] WorldCameraRig rig)
        {
            _bpmManager = bpmManager;
            _effects = effects;
            _rig = rig;
            _midi.Bind(midi);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        /// <summary>How much of the other light (sky, fog, ambient, sun) is taken away while the spots are on.</summary>
        public float Dim => Shown ? Mathf.Clamp01(_dim.Get()) : 0f;

        // On, and not on a shot from above or Around, where hanging lights look wrong: there they are gone,
        // darkening too.
        private bool Shown => IsOn && !(_rig && _rig.HidesHungLights);

        /// <summary>
        /// Raised each frame the lights are on, once they hang where they are this frame (after the camera moved):
        /// read <see cref="LightCount"/> and the lights then.
        /// </summary>
        public event System.Action Aimed;

        /// <summary>The camera the lights are seen from.</summary>
        public Camera ViewCamera => _camera;

        /// <summary>How many lights hang this frame; 0 while they are off.</summary>
        public int LightCount { get; private set; }

        /// <summary>Where the light leaves the head's lens (world space).</summary>
        public Vector3 LightPosition(int index) => _positions[index];

        /// <summary>Where the light points (normalized).</summary>
        public Vector3 LightDirection(int index) => _directions[index];

        /// <summary>The shape the lights are cut to (their cones, beams and circles), the same for every light.</summary>
        public LightShape Shape => (LightShape)Mathf.Clamp(_shape.Get(), 0, ShapeNames.Length - 1);

        /// <summary>A wide or tall shape's long side over its short one.</summary>
        public float ShapeAspect => Mathf.Max(1f, _shapeAspect.Get());

        /// <summary>How many slits run across the light.</summary>
        public int Slits => Mathf.Max(1, _slits.Get());

        /// <summary>How many dots run across the light.</summary>
        public int Dots => Mathf.Max(1, _dots.Get());

        /// <summary>Across the head (its right), square to where it points: the shapes' horizontal.</summary>
        public Vector3 LightRight(int index) => _rights[index];

        /// <summary>The light's color before its strength and brightness.</summary>
        public Color LightColor(int index) => _hues[index];

        /// <summary>How lit the light is now by its brightness effect, 0 (out) to 1.</summary>
        public float LightLevel(int index) => _levels[index];

        /// <summary>
        /// How far the light's circle on the screen plane has come up into the picture from its bottom edge, 0 (not
        /// yet: the light is the world's) to 1 (whole, or past it; off a side or the top it stays 1); the world's
        /// share of the light is the rest.
        /// </summary>
        public float CircleShare(int index) => _circleShares[index];

        /// <summary>Where the light's axis crosses the screen plane, in the picture (viewport, 0–1, y up).</summary>
        public Vector2 CircleCenter(int index) => _circleCenters[index];

        /// <summary>The light's cone across at the screen plane, against the picture's height.</summary>
        public float CircleSize(int index) => _circleSizes[index];

        /// <summary>Across the bar, -1 (left) to 1 (right) of the picture, for light index of the count.</summary>
        public float LightAcross(int index) =>
            LightCount > 1 ? (index / (LightCount - 1f) * 2f - 1f) * Mathf.Clamp01(_barWidth.Get()) : 0f;

        // After the brain has moved the camera, so the bar hangs where the picture is this frame.
        private void OnCameraUpdated(CinemachineBrain brain)
        {
            if (!brain || brain.gameObject != gameObject) return;

            var count = Shown ? Mathf.Clamp(_count.Get(), 1, MaxLights) : 0;
            Shader.SetGlobalFloat(CountId, count);
            Shader.SetGlobalFloat(ShapeId, (float)Shape);
            Shader.SetGlobalVector(ShapeParamsId, new Vector4(ShapeAspect, Slits, Dots, 0f));
            LightCount = count;
            _rigDrawn = false;
            if (count == 0) return;

            Hang(count, WorldClock.Beat(_bpmManager));
            Shader.SetGlobalVectorArray(PositionsId, _positions);
            Shader.SetGlobalVectorArray(DirectionsId, _directions);
            Shader.SetGlobalVectorArray(ColorsId, _colors);
            Shader.SetGlobalVectorArray(RightsId, _rights);
            DrawBeams(count);
            if (_showRig.Get()) DrawRig(count);
            Aimed?.Invoke();
        }

        // Hangs the heads along the bar at the top of the picture, turns them by the tilt, pan and their effects, and
        // lights them by the brightness effect; where their light crosses the screen plane, their circles.
        private void Hang(int count, double beat)
        {
            var step = (long)System.Math.Floor(beat);
            var outer = Mathf.Clamp(_angle.Get(), 1f, 80f) * 0.5f * Mathf.Deg2Rad;
            var cosOuter = Mathf.Cos(outer);
            var cosInner = Mathf.Cos(outer * 0.6f);
            var strength = _strength.Get();
            var reach = Mathf.Max(1f, _reach.Get());
            var view = _camera.transform;
            var screen = ScreenDistance();
            var forward = view.forward;
            Shader.SetGlobalVector(ScreenId,
                new Vector4(forward.x, forward.y, forward.z, -(Vector3.Dot(forward, view.position) + screen)));

            for (var i = 0; i < count; i++)
            {
                var across = LightAcross(i);
                var pivot = BarPoint(across, out var unit);
                var tilt = _tilt.Get() + _tiltEffect.Value(beat, i, count, 1);
                var pan = _pan.Get() + _fan.Get() * across + _panEffect.Value(beat, i, count, 2);
                Aim(Quaternion.Inverse(view.rotation) * (pivot - view.position), tilt, ref pan, out var pitch);
                // In the camera's frame: down, toward the camera as the pitch grows (the head's top turning with
                // it), then the pan about the screen's vertical.
                var down = new Vector3(0f, -Mathf.Cos(pitch), -Mathf.Sin(pitch));
                var top = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
                var yoke = view.rotation * Quaternion.AngleAxis(pan, Vector3.up);
                var head = yoke * Quaternion.LookRotation(down, top);
                var direction = head * Vector3.forward;
                var lens = pivot + direction * (unit * LensAhead);

                _pivots[i] = pivot;
                _heads[i] = head;
                _yokes[i] = yoke;
                _positions[i] = new Vector4(lens.x, lens.y, lens.z, reach);
                _directions[i] = new Vector4(direction.x, direction.y, direction.z, cosOuter);
                var right = head * Vector3.right;
                _rights[i] = new Vector4(right.x, right.y, right.z, 0f);
                _circleShares[i] = Circle(i, lens, direction, screen, outer);

                _hues[i] = ColorOf(i, step);
                _levels[i] = Mathf.Clamp01(_dimmerEffect.Level(beat, i, count, 3));
                var color = _hues[i] * (strength * _levels[i] * (1f - _circleShares[i]));
                _colors[i] = new Vector4(color.r, color.g, color.b, cosInner);
            }
        }

        // Turns a tilt into the head's pitch from straight down, toward the camera: 0 down, 90 straight at the camera
        // from where the head hangs (pivot, in the camera's frame), between in step; the pan gains the turn that takes.
        // Below 0 the head pitches away into the world by the tilt itself.
        private static void Aim(Vector3 pivot, float tilt, ref float pan, out float pitch)
        {
            if (tilt <= 0f)
            {
                pitch = tilt * Mathf.Deg2Rad;
                return;
            }

            var toCamera = -pivot.normalized;
            var share = tilt / 90f;
            pitch = Mathf.Acos(Mathf.Clamp(-toCamera.y, -1f, 1f)) * share;
            pan += Mathf.Atan2(-toCamera.x, -toCamera.z) * Mathf.Rad2Deg * share;
        }

        // Where the light's axis crosses the screen plane and how wide its cone is there, in the picture; returns how
        // far that circle has come up past the picture's bottom edge (0 when the light does not reach the plane).
        // Only the bottom: a circle off a side or the top is still the light turned to the audience, none of it the
        // world's.
        private float Circle(int i, Vector3 lens, Vector3 direction, float screen, float halfAngle)
        {
            var view = _camera.transform;
            var inverse = Quaternion.Inverse(view.rotation);
            var from = inverse * (lens - view.position);
            var along = inverse * direction;
            if (along.z > -1e-4f || from.z <= screen) return 0f;

            var distance = (from.z - screen) / -along.z;
            var hit = from + along * distance;
            var halfHeight = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * screen;
            var halfWidth = halfHeight * _camera.aspect;
            var center = new Vector2(0.5f + hit.x / (2f * halfWidth), 0.5f + hit.y / (2f * halfHeight));
            var size = distance * Mathf.Tan(halfAngle) / halfHeight;
            _circleCenters[i] = center;
            _circleSizes[i] = size;

            var radius = Mathf.Max(size * 0.5f, 1e-4f);
            return Mathf.Clamp01((center.y + radius) / (2f * radius));
        }

        private float ScreenDistance() => Mathf.Clamp(_screen.Get(), 0.3f, Mathf.Max(0.3f, _depth.Get() - 0.3f));

        // A point on the bar (across -1 left to 1 right of the picture) where a head's pivot hangs, in the world: the
        // same place on the screen whatever the lens, at the depth set. unit: the head's size in meters there.
        private Vector3 BarPoint(float across, out float unit)
        {
            var view = _camera.transform;
            var depth = Mathf.Max(0.5f, _depth.Get());
            var halfHeight = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
            var halfWidth = halfHeight * _camera.aspect;
            unit = Mathf.Clamp(_lampSize.Get(), 0.01f, 0.5f) * halfHeight * 2f;
            var y = halfHeight - unit * BarDrop;
            return view.position + view.rotation * new Vector3(across * halfWidth, y, depth);
        }

        private void DrawBeams(int count)
        {
            var beam = _beam.Get();
            if (!_material || beam <= 0f) return;

            var length = Mathf.Max(1f, _reach.Get()) * 0.6f;
            _material.SetVector(BeamId, new Vector4(beam * 0.05f, length, 0f, 0f));
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(_camera.transform.position, Vector3.one * (length * 2f + 10f))
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, BeamVertices, count);
        }

        /// <summary>The shapes a light is cut to, in WorldSpot.hlsl's order (_WorldSpotShape).</summary>
        public enum LightShape
        {
            Round,
            Square,
            Wide,
            Tall,
            Dots,
            Ring,
            Slits,
            Dappled
        }
    }
}
