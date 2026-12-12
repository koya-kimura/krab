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
        // The tempo the shapes turn at without a BPM manager.
        private const float FallbackBpm = 120f;
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/WorldSpotBeams";
        private const int MaxLights = 8;
        // The spots and the moving beams after them (WORLD_SPOT_MAX in WorldSpot.hlsl).
        private const int MaxAll = 16;
        private const int BeamVertices = 32 * 3;
        // The spots' beam setting to the beam's strength.
        private const float SpotBeamScale = 0.05f;
        // Meters around the camera the beams may reach, for culling.
        private const float BeamBounds = 600f;
        // The lens the spots' circles are worked out with (Walk's, zoom aside), whatever the shot's lens: the circles
        // turned to the audience are the same shapes on every shot with lights, cut or blended. Only the world's
        // light and beams follow the shot's own lens.
        private const float CircleFieldOfView = 55f;

        private static readonly int CountId = Shader.PropertyToID("_WorldSpotCount");
        private static readonly int PositionsId = Shader.PropertyToID("_WorldLightPositions");
        private static readonly int DirectionsId = Shader.PropertyToID("_WorldLightDirections");
        private static readonly int ColorsId = Shader.PropertyToID("_WorldLightColors");
        private static readonly int ScreenId = Shader.PropertyToID("_WorldSpotScreen");
        private static readonly int BeamColorsId = Shader.PropertyToID("_WorldSpotBeamColors");
        private static readonly int ShapeId = Shader.PropertyToID("_WorldSpotShape");
        private static readonly int ShapeParamsId = Shader.PropertyToID("_WorldSpotShapeParams");
        private static readonly int RightsId = Shader.PropertyToID("_WorldLightRights");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly Vector4[] _positions = new Vector4[MaxAll];
        private readonly Vector4[] _directions = new Vector4[MaxAll];
        private readonly Vector4[] _colors = new Vector4[MaxAll];
        private readonly Vector4[] _beamColors = new Vector4[MaxAll];
        private readonly Vector4[] _rights = new Vector4[MaxAll];
        private readonly Color[] _hues = new Color[MaxAll];
        private readonly float[] _levels = new float[MaxAll];
        private readonly Vector3[] _restRights = new Vector3[MaxAll];
        private readonly float[] _circleShares = new float[MaxAll];
        private readonly Vector2[] _circleCenters = new Vector2[MaxAll];
        private readonly float[] _circleSizes = new float[MaxAll];
        private readonly Vector3[] _circleRights = new Vector3[MaxAll];
        private readonly Vector3[] _circleUps = new Vector3[MaxAll];
        private readonly Vector3[] _pivots = new Vector3[MaxLights];
        private readonly Quaternion[] _heads = new Quaternion[MaxLights];
        private readonly Quaternion[] _yokes = new Quaternion[MaxLights];

        private Camera _camera;
        private Material _material;
        private IBPMManager _bpmManager;
        private WorldLayerEffects _effects;
        private WorldCameraRig _rig;
        private SkylineCity _city;
        private WorldMovingBeams _beams;
        private int _spotCount;
        private float _spin;
        private float _screenDistance;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _city = GetComponent<SkylineCity>();
            _beams = GetComponent<WorldMovingBeams>();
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

        /// <summary>
        /// How much of the other light (sky, fog, ambient, sun) is taken away: set apart from whether the lights are
        /// on (turning them off leaves it dark), but none on the shots that hide the hung lights.
        /// </summary>
        public float Dim => _rig && _rig.HidesHungLights ? 0f : Mathf.Clamp01(_dim.Get());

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

        /// <summary>Whether the rig (bar and heads) is drawn: only while the lights are on; the circles show with it.</summary>
        public bool ShowsRig => _showRig.Get() && WorldLightsSwitch.IsOn;

        /// <summary>
        /// How many lights there are this frame: the spots, then the moving beams (WorldMovingBeams); 0 while both are
        /// off.
        /// </summary>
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

        /// <summary>The shape the light is cut to: the spots' shape, round for a moving beam.</summary>
        public LightShape ShapeOf(int index) => _rights[index].w > 0.5f ? LightShape.Round : Shape;

        /// <summary>Across the head (its right), square to where it points: the shapes' horizontal.</summary>
        public Vector3 LightRight(int index) => _rights[index];

        /// <summary>The head's right before the shape's turn (<see cref="ShapeTurn"/>) about where it points.</summary>
        public Vector3 LightRestRight(int index) => _restRights[index];

        /// <summary>How far the shape has turned about the light's direction (degrees), the same for every spot.</summary>
        public float ShapeTurn => _spin;

        /// <summary>The light's color before its strength and brightness.</summary>
        public Color LightColor(int index) => _hues[index];

        /// <summary>How lit the light is now by its brightness effect, 0 (out) to 1.</summary>
        public float LightLevel(int index) => _levels[index];

        /// <summary>
        /// How far the light's circle on the screen plane has come into the picture from its bottom edge (a moving
        /// beam's from its top), 0 (not yet: the light is the world's) to 1 (whole, or past it; off a side or the
        /// other edge it stays 1); the world's share of the light is the rest.
        /// </summary>
        public float CircleShare(int index) => _circleShares[index];

        /// <summary>Where the light's axis crosses the screen plane, in the picture (viewport, 0–1, y up).</summary>
        public Vector2 CircleCenter(int index) => _circleCenters[index];

        /// <summary>The light's cone across at the screen plane, against the picture's height.</summary>
        public float CircleSize(int index) => _circleSizes[index];

        /// <summary>Across the head its circle is drawn for, before the shape's turn, in the camera's frame.</summary>
        public Vector3 CircleRight(int index) => _circleRights[index];

        /// <summary>Up the head its circle is drawn for, in the camera's frame.</summary>
        public Vector3 CircleUp(int index) => _circleUps[index];

        /// <summary>Across the bar, -1 (left) to 1 (right) of the picture, for spot index of the spots' count.</summary>
        public float LightAcross(int index) =>
            _spotCount > 1 ? (index / (_spotCount - 1f) * 2f - 1f) * Mathf.Clamp01(_barWidth.Get()) : 0f;

        // After the brain has moved the camera, so the bar hangs where the picture is this frame.
        private void OnCameraUpdated(CinemachineBrain brain)
        {
            if (!brain || brain.gameObject != gameObject) return;

            var spots = Shown ? Mathf.Clamp(_count.Get(), 1, MaxLights) : 0;
            var beams = _beams ? Mathf.Min(_beams.Count, MaxAll - spots) : 0;
            var count = spots + beams;
            Shader.SetGlobalFloat(CountId, count);
            Shader.SetGlobalFloat(ShapeId, (float)Shape);
            Shader.SetGlobalVector(ShapeParamsId, new Vector4(ShapeAspect, Slits, Dots, 0f));
            LightCount = count;
            _spotCount = spots;
            _rigDrawn = false;
            if (count == 0) return;

            var beat = WorldClock.Beat(_bpmManager);
            SetScreen();
            if (spots > 0) Hang(spots, beat);
            if (beams > 0) _beams.Hang(this, spots, beams, beat);
            Shader.SetGlobalVectorArray(PositionsId, _positions);
            Shader.SetGlobalVectorArray(DirectionsId, _directions);
            Shader.SetGlobalVectorArray(ColorsId, _colors);
            Shader.SetGlobalVectorArray(BeamColorsId, _beamColors);
            Shader.SetGlobalVectorArray(RightsId, _rights);
            DrawBeams(count);
            if (spots > 0 && _showRig.Get()) DrawRig(spots);
            if (beams > 0 && _showRig.Get()) _beams.DrawFixtures(beams);
            Aimed?.Invoke();
        }

        // Hangs the heads along the bar at the top of the picture, turns them by the tilt, pan and their effects, and
        // lights them by the brightness effect; where their light crosses the screen plane, their circles. The circles
        // are those of the same heads hung for CircleFieldOfView, so they do not change with the shot's lens.
        private void Hang(int count, double beat)
        {
            var step = (long)System.Math.Floor(beat);
            var outer = Mathf.Clamp(_angle.Get(), 1f, 80f) * 0.5f * Mathf.Deg2Rad;
            var strength = _strength.Get();
            var beam = _beam.Get() * SpotBeamScale;
            var reach = Mathf.Max(1f, _reach.Get());
            var view = _camera.transform;
            var fieldOfView = _camera.fieldOfView;
            var spin = Spin();

            for (var i = 0; i < count; i++)
            {
                var across = LightAcross(i);
                var tilt = _tilt.Get() + _tiltEffect.Value(beat, i, count, 1);
                var pan = _pan.Get() + _fan.Get() * across + _panEffect.Value(beat, i, count, 2);
                var pivot = BarPoint(across, fieldOfView, out var unit);
                var head = Head(view, pivot, tilt, pan, out var yoke);
                var direction = head * Vector3.forward;
                var lens = pivot + direction * (unit * LensAhead);
                var circlePivot = BarPoint(across, CircleFieldOfView, out var circleUnit);
                var circleHead = Head(view, circlePivot, tilt, pan, out _);
                var circleDirection = circleHead * Vector3.forward;
                var circleLens = circlePivot + circleDirection * (circleUnit * LensAhead);

                _pivots[i] = pivot;
                _heads[i] = head;
                _yokes[i] = yoke;
                var level = Mathf.Clamp01(_dimmerEffect.Level(beat, i, count, 3));
                var rest = head * Vector3.right;
                var right = Quaternion.AngleAxis(spin, direction) * rest;
                SetLight(i, lens, direction, right, false, outer, reach, ColorOf(i, step), level, strength, beam,
                    reach * 0.6f, circleLens, circleDirection, circleHead * Vector3.right, CircleFieldOfView);
                _restRights[i] = rest;
            }
        }

        // The shapes' turn about the beams in degrees, the same for every head: gone on by the frame's time at the
        // tempo now (a bar is 4 beats), so it turns evenly, and changing the speed never jumps it. The clock's beat
        // is not used: it is pulled onto taps and bars, which made the turn surge and stall.
        private float Spin()
        {
            // Not turning: back to the start angle, so a turn left over never tilts the shape.
            if (Mathf.Approximately(_goboSpin.Get(), 0f)) _spin = 0f;
            var bpm = _bpmManager?.CurrentBpm ?? FallbackBpm;
            var beats = Time.deltaTime * bpm / 60.0;
            _spin = (float)((_spin + beats / 4.0 * _goboSpin.Get() * 360.0) % 360.0);
            return _goboAngle.Get() + _spin;
        }

        // A head hung at pivot, turned by the tilt and pan as Aim turns them; yoke: the turn by the pan alone. In the
        // camera's frame the head points down, toward the camera as the pitch grows (its top turning with it), then
        // the pan turns it about the screen's vertical.
        private static Quaternion Head(Transform view, Vector3 pivot, float tilt, float pan, out Quaternion yoke)
        {
            Aim(Quaternion.Inverse(view.rotation) * (pivot - view.position), tilt, ref pan, out var pitch);
            var down = new Vector3(0f, -Mathf.Cos(pitch), -Mathf.Sin(pitch));
            var top = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
            yoke = view.rotation * Quaternion.AngleAxis(pan, Vector3.up);
            return yoke * Quaternion.LookRotation(down, top);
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

        // A point on the bar (across -1 left to 1 right of the picture) where a head's pivot hangs, in the world: the
        // same place on the screen whatever the lens (fieldOfView, degrees), at the depth set. unit: the head's size in
        // meters there.
        private Vector3 BarPoint(float across, float fieldOfView, out float unit)
        {
            var view = _camera.transform;
            var depth = Mathf.Max(0.5f, _depth.Get());
            var halfHeight = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
            var halfWidth = halfHeight * _camera.aspect;
            unit = Mathf.Clamp(_lampSize.Get(), 0.01f, 0.5f) * halfHeight * 2f;
            var y = halfHeight - unit * BarDrop;
            return view.position + view.rotation * new Vector3(across * halfWidth, y, depth);
        }

        // Every light's beam through the haze (its color and length in _WorldSpotBeamColors).
        private void DrawBeams(int count)
        {
            if (!_material) return;

            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(_camera.transform.position, Vector3.one * BeamBounds)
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
            Dappled,
            Lotus
        }
    }
}
