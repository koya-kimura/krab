using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Shows.ShirtMeetsLausbub.World.Arrangement;
using Krab.Shows.ShirtMeetsLausbub.World.Cameras;
using Krab.Shows.ShirtMeetsLausbub.World.Cutout;
using Krab.Shows.ShirtMeetsLausbub.World.Skyline;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Shows.ShirtMeetsLausbub.World.Atmosphere
{
    /// <summary>
    /// Moving beams standing behind the world's subjects: small dark heads in a row near the bottom of the picture,
    /// far off (the same place on the screen whatever the shot), each throwing a narrow hard beam up through the
    /// haze. Tilt takes a beam from straight up (0) to straight at the camera (90) or back into the world (below 0),
    /// lean swings it left and right in the picture; both and the brightness move by effects. The beams are lights
    /// after the spots in <see cref="WorldSpotlights"/>, which hangs them each frame: they light the world a little,
    /// their beams go through the haze, and turned to the camera they are cut at its screen plane and show as small
    /// circles on the Light Circles layer, as the spots do.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [RequireComponent(typeof(WorldSpotlights))]
    [DisallowMultipleComponent]
    public sealed partial class WorldMovingBeams : MonoBehaviour
    {
        private const string PieceShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/SkylinePiece";
        private const int MaxBeams = 8;
        // The beam's strength on the world and through the haze, against the settings.
        private const float BeamScale = 0.2f;
        // Sizes in heads (unit): the head's pivot above the base, and its lens ahead of the pivot.
        private const float PivotUp = 0.7f;
        private const float LensAhead = 0.36f;
        // How dark the clay is: they sit back in the world, not to be noticed.
        private const float Dark = 0.16f;
        // The world's ground (outside the lake).
        private const float Ground = 0f;

        private static readonly int PiecesId = Shader.PropertyToID("_Pieces");
        private static readonly int PieceTurnsId = Shader.PropertyToID("_PieceTurns");
        private static readonly int PieceTurnedId = Shader.PropertyToID("_PieceTurned");
        private static readonly int ClayColorId = Shader.PropertyToID("_Color");
        private static readonly int ShadeId = Shader.PropertyToID("_Shade");

        // Referenced so player builds include it.
        [SerializeField] private Shader _pieceShader;

        private readonly Vector3[] _bases = new Vector3[MaxBeams];
        private readonly Vector3[] _pivots = new Vector3[MaxBeams];
        private readonly Quaternion[] _yokes = new Quaternion[MaxBeams];
        private readonly Quaternion[] _heads = new Quaternion[MaxBeams];
        private readonly Color[] _lenses = new Color[MaxBeams];
        private readonly List<SkylinePiece> _pieces = new();
        private readonly List<Vector4> _turns = new();

        private Camera _camera;
        private SkylineCity _city;
        private WorldLayerEffects _effects;
        private WorldCameraRig _rig;
        private Material _material;
        private MaterialPropertyBlock _properties;
        private GraphicsBuffer _pieceBuffer;
        private GraphicsBuffer _turnBuffer;
        private float _unit;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _city = GetComponent<SkylineCity>();
        }

        private void Start()
        {
            _properties = new MaterialPropertyBlock();
            var shader = _pieceShader ? _pieceShader : Shader.Find(PieceShaderName);
            if (shader)
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else
                Debug.LogError($"{nameof(WorldMovingBeams)} could not find the shader {PieceShaderName}.", this);

            RegisterMidi();
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            _pieceBuffer?.Release();
            _turnBuffer?.Release();
            Destroy(_material);
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] WorldLayerEffects effects,
            [Nullable] WorldCameraRig rig)
        {
            _effects = effects;
            _rig = rig;
            _midi.Bind(midi);
        }

        public Shader PieceShader
        {
            get => _pieceShader;
            set => _pieceShader = value;
        }

        /// <summary>How many beams there are this frame: none while off, on a shot from above or Around.</summary>
        public int Count => IsOn && !(_rig && _rig.HidesHungLights) ? Mathf.Clamp(_count.Get(), 1, MaxBeams) : 0;

        /// <summary>
        /// Stands the beams in a row and aims them for this frame, putting them in the lights' slots from start
        /// (after the spots). Called by <see cref="WorldSpotlights"/> once the camera has moved.
        /// </summary>
        public void Hang(WorldSpotlights lights, int start, int count, double beat)
        {
            var view = _camera.transform;
            var step = (long)System.Math.Floor(beat);
            var half = Mathf.Clamp(_angle.Get(), 0.5f, 20f) * 0.5f * Mathf.Deg2Rad;
            var reach = Mathf.Max(1f, _reach.Get());
            var strength = _strength.Get() * BeamScale;
            var beam = _beam.Get() * BeamScale;
            var inverse = Quaternion.Inverse(view.rotation);
            for (var i = 0; i < count; i++)
            {
                var across = count > 1 ? (i / (count - 1f) * 2f - 1f) * Mathf.Clamp01(_width.Get()) : 0f;
                var stand = BasePoint(across);
                var pivot = stand + view.up * (_unit * PivotUp);
                var tilt = _tilt.Get() + _tiltEffect.Value(beat, i, count, 5);
                var lean = _lean.Get() + _fan.Get() * across + _leanEffect.Value(beat, i, count, 6);
                var local = Aim(inverse * (pivot - view.position), tilt, lean);
                var direction = view.rotation * local;

                // The yoke turns about the stand to the beam's side (half a turn either way: it looks the same), the
                // head pitches in it.
                var yaw = Mathf.Atan2(local.x, -local.z) * Mathf.Rad2Deg;
                if (yaw > 90f) yaw -= 180f;
                if (yaw < -90f) yaw += 180f;
                var yoke = view.rotation * Quaternion.AngleAxis(yaw, Vector3.up);
                var right = yoke * Vector3.right;
                var head = Quaternion.LookRotation(direction, Vector3.Cross(direction, right));
                var lens = pivot + direction * (_unit * LensAhead);

                var hue = ColorOf(i, step);
                var level = Mathf.Clamp01(_dimmerEffect.Level(beat, i, count, 7));
                _bases[i] = stand;
                _pivots[i] = pivot;
                _yokes[i] = yoke;
                _heads[i] = head;
                _lenses[i] = hue * (0.15f + 0.85f * level);
                lights.SetLight(start + i, lens, direction, right, true, half, reach, hue, level, strength, beam,
                    reach);
            }
        }

        // Straight up the picture leaned left or right (lean, degrees), then to the camera (tilt 0 to 90, all the way
        // at 90, from the pivot in the camera's frame) or back into the world (below 0). In the camera's frame.
        private static Vector3 Aim(Vector3 pivot, float tilt, float lean)
        {
            var up = Quaternion.AngleAxis(-lean, Vector3.forward) * Vector3.up;
            if (tilt <= 0f) return Quaternion.AngleAxis(-tilt, Vector3.right) * up;

            return Vector3.Slerp(up, -pivot.normalized, Mathf.Clamp01(tilt / 90f));
        }

        // Where a beam stands (across -1 left to 1 right of the picture), in the world: the same place on the screen
        // whatever the lens, at the depth set and its height up from the picture's bottom, but never under the ground
        // (height 0) while the camera is above it: there it stands on the ground. Sets the head's size.
        private Vector3 BasePoint(float across)
        {
            var view = _camera.transform;
            var depth = Mathf.Max(1f, _depth.Get());
            var halfHeight = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
            var halfWidth = halfHeight * _camera.aspect;
            _unit = Mathf.Clamp(_lampSize.Get(), 0.005f, 0.2f) * halfHeight * 2f;
            var y = -halfHeight + Mathf.Clamp01(_height.Get()) * halfHeight * 2f;
            var point = view.position + view.rotation * new Vector3(across * halfWidth, y, depth);
            if (view.position.y > Ground) point.y = Mathf.Max(point.y, Ground);
            return point;
        }

        // The paint's palette in use, a color for each beam in turn from one past the spots' first (moved on by the
        // beat if chosen); white without it.
        private Color ColorOf(int i, long beatStep)
        {
            if (!_effects) return Color.white;

            var colors = _effects.PaletteColors(_effects.SelectedPalette);
            if (colors.Length == 0) return Color.white;

            var shift = _colorOrder.Get() == 1 ? (int)(beatStep % colors.Length) : 0;
            return colors[(i + 1 + shift) % colors.Length];
        }

        /// <summary>
        /// Draws the heads as the city's clay pieces, small and dark where they stand in the world (things in front
        /// hide them): a low base, a yoke and a short head with its lens lit in its color.
        /// </summary>
        public void DrawFixtures(int count)
        {
            if (!_showFixtures.Get() || !_material || _properties == null) return;

            _pieces.Clear();
            _turns.Clear();
            var view = _camera.transform;
            for (var i = 0; i < count; i++)
            {
                var stand = view.rotation;
                AddAt(_bases[i], stand, new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.24f, 0.7f));
                foreach (var side in new[] { -1f, 1f })
                    AddAt(_bases[i], _yokes[i], new Vector3(side * 0.36f, 0.5f, 0f), new Vector3(0.07f, 0.56f, 0.2f));
                AddAt(_bases[i], _yokes[i], new Vector3(0f, 0.27f, 0f), new Vector3(0.78f, 0.06f, 0.24f));
                AddAt(_pivots[i], _heads[i], Vector3.zero, new Vector3(0.5f, 0.5f, 0.62f));
                AddAt(_pivots[i], _heads[i], new Vector3(0f, 0f, 0.32f), new Vector3(0.36f, 0.36f, 0.03f),
                    PieceShape.Plate, _lenses[i]);
            }

            ArrangementBuffers.Upload(ref _pieceBuffer, _pieces, SkylinePiece.Stride);
            ArrangementBuffers.Upload(ref _turnBuffer, _turns, sizeof(float) * 4);
            if (_city)
            {
                _city.ApplyLook(_material);
                var gray = _material.GetColor(ClayColorId).grayscale;
                _material.SetColor(ClayColorId, new Color(gray, gray, gray));
            }
            else
            {
                _material.SetColor(ClayColorId, Color.gray);
                _material.SetVector(ShadeId, Vector4.zero);
            }

            _properties.SetBuffer(PiecesId, _pieceBuffer);
            _properties.SetBuffer(PieceTurnsId, _turnBuffer);
            _properties.SetFloat(PieceTurnedId, 1f);
            var bounds = new Bounds(view.position, Vector3.one * (Mathf.Max(1f, _depth.Get()) * 4f + 10f));
            Graphics.RenderPrimitives(ArrangementBuffers.Params(_material, _properties, _camera, gameObject.layer,
                bounds), MeshTopology.Triangles, SkylinePiece.VerticesPerPiece, _pieces.Count);

            // A part at local (in heads) in the turned frame about origin.
            void AddAt(Vector3 origin, Quaternion turn, Vector3 local, Vector3 size, PieceShape shape = PieceShape.Box,
                Color? lamp = null)
            {
                var center = origin + turn * (local * _unit);
                var scaled = size * _unit;
                var piece = SkylinePiece.Clay(new Vector2(center.x, center.z), center.y - scaled.y * 0.5f, 0f, scaled,
                    shape, lamp.HasValue ? 1f : Dark);
                _pieces.Add(lamp.HasValue ? piece.WithLamp(lamp.Value) : piece);
                _turns.Add(ArrangementBuffers.Quaternion(turn));
            }
        }
    }
}
