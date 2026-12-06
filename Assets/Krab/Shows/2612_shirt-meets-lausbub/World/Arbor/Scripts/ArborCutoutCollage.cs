using System.Collections.Generic;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Core;
using Krab.Common.Midi.Views;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnitySimpleContainer;
using Random = UnityEngine.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Pastes the animals cut by <see cref="ArborCutoutShutter"/> over the picture like scissored photographs: each
    /// with a paper edge and a soft shadow, a little turned, placed away from the others, popping in. The oldest fade
    /// out past the limit. Draws on its own overlay camera above Arbor, so the screen effects leave the paper sharp.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("World", "Arbor Cutout Collage")]
    public sealed class ArborCutoutCollage : MonoBehaviour, IUiTarget
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutCollage";
        private const string MidiPrefix = "World.Arbor.";
        private const float BoundsSize = 100000f;
        private const float FadeSeconds = 0.4f;
        private const int PlacementTries = 24;
        private const int MaxPieces = 40;
        private const int SlotCount = 8;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int KindId = Shader.PropertyToID("_Kind");
        private static readonly int SpriteId = Shader.PropertyToID("_Sprite");
        private static readonly int PoseId = Shader.PropertyToID("_Pose");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int OutlineId = Shader.PropertyToID("_Outline");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int ShadowId = Shader.PropertyToID("_Shadow");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly PrefsBool _on = new("Arbor Collage", true);
        private readonly PrefsInt _limit = new("Arbor Collage Limit", 10);
        private readonly PrefsFloat _zoom = new("Arbor Collage Zoom", 2.5f);
        private readonly PrefsFloat _zoomVariation = new("Arbor Collage Zoom Variation", 0.3f);
        private readonly PrefsFloat _maxSize = new("Arbor Collage Max Size", 0.5f);
        private readonly PrefsFloat _rotation = new("Arbor Collage Rotation", 6f);
        private readonly PrefsFloat _quarterTurns = new("Arbor Collage Quarter Turns", 0.3f);
        private readonly PrefsFloat _mirror = new("Arbor Collage Mirror", 0.3f);
        private readonly PrefsFloat _popSeconds = new("Arbor Collage Pop Seconds", 0.25f);
        private readonly PrefsFloat _outline = new("Arbor Collage Outline", 0f);
        private readonly PrefsColor _outlineColor = new("Arbor Collage Outline Color", new Color(0.97f, 0.96f, 0.93f));
        private readonly PrefsFloat _shadowOffset = new("Arbor Collage Shadow Offset", 10f);
        private readonly PrefsFloat _shadowSoftness = new("Arbor Collage Shadow Softness", 6f);
        private readonly PrefsFloat _shadowOpacity = new("Arbor Collage Shadow Opacity", 0.15f);
        private readonly PrefsColor _shadowColor = new("Arbor Collage Shadow Color", new Color(0.1f, 0.12f, 0.1f));
        private readonly PrefsFloat _backdrop = new("Arbor Collage Backdrop", 1f);
        private readonly PrefsColor _backdropColor = new("Arbor Collage Backdrop Color", new Color(0.88f, 0.9f, 0.9f));
        private readonly PrefsFloat _flash = new("Arbor Collage Flash", 0.3f);
        private readonly PrefsBool _autoPlace = new("Arbor Collage Auto Place", true);
        private readonly PrefsFloat _playbackFps = new("Arbor Collage Playback Fps", 8f);

        private readonly List<Piece> _pieces = new();
        private readonly ArborCutoutFlipbook[] _slots = new ArborCutoutFlipbook[SlotCount];
        private readonly List<string> _midiActionIds = new();

        private Camera _camera;
        private Material _material;
        private float _flashAmount;
        private int _nextSlot;
        private float _lastBackdrop = 1f;
        private MidiBindingManager _midiBindings;
        private IMidiBindingUi _midiUi;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void Start()
        {
            var shader = _shader ? _shader : Shader.Find(ShaderName);
            if (!shader)
            {
                Debug.LogError($"{nameof(ArborCutoutCollage)} could not find the shader {ShaderName}.", this);
                enabled = false;
                return;
            }

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RegisterMidi();
        }

        private void Update()
        {
            Retire();
            _flashAmount = Mathf.MoveTowards(_flashAmount, 0f, Time.deltaTime * 4f);
            if (!_on.Get()) return;

            var priority = 0;
            var backdrop = _backdropColor.Get();
            backdrop.a = _backdrop.Get();
            if (backdrop.a > 0f) DrawFill(backdrop, priority++);

            var screen = new Vector2(_camera.pixelWidth, _camera.pixelHeight);
            foreach (var piece in _pieces)
                DrawPiece(piece, screen, priority++);

            if (_flashAmount > 0f) DrawFill(new Color(1f, 1f, 1f, _flashAmount * _flash.Get()), priority);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            foreach (var piece in _pieces)
                piece.Book.Let();

            _pieces.Clear();
            for (var i = 0; i < SlotCount; i++)
            {
                _slots[i]?.Let();
                _slots[i] = null;
            }

            Destroy(_material);
        }

        public Shader Shader
        {
            get => _shader;
            set => _shader = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(() => $"{_pieces.Count} pieces"),
                UI.Row(_on.CreateElement("Collage"), MidiButton("Collage", "Collage On / Off")),
                UI.Row(UI.Button("Clear", Clear), MidiButton("Collage Clear", "Collage Clear")),
                UI.Label(() => $"Slots: {SlotText()}"),
                UI.Row(SlotButtons(0, SlotCount / 2)),
                UI.Row(SlotButtons(SlotCount / 2, SlotCount)),
                _autoPlace.CreateElement("Auto Place (paste every new cut-out too)"),
                _playbackFps.CreateSlider("Playback (fps, stop motion)", 1f, 30f),
                _limit.CreateSlider("Limit (oldest fade out)", 1, MaxPieces),
                _zoom.CreateSlider("Zoom (x as shot)", 0.5f, 8f),
                _zoomVariation.CreateSlider("Zoom Variation", 0f, 1f),
                _maxSize.CreateSlider("Max Size (screen height)", 0.1f, 1f),
                _rotation.CreateSlider("Rotation (±deg)", 0f, 45f),
                _quarterTurns.CreateSlider("Quarter Turns (chance of 90° / 180° / 270°)", 0f, 1f),
                _mirror.CreateSlider("Mirror (chance)", 0f, 1f),
                _popSeconds.CreateSlider("Pop (s)", 0f, 1f),
                UI.Fold("Paper",
                    _outline.CreateSlider("Edge (px)", 0f, 24f),
                    _outlineColor.CreateElement("Edge Color"),
                    _shadowOffset.CreateSlider("Shadow Offset (px)", 0f, 40f),
                    _shadowSoftness.CreateSlider("Shadow Softness (px)", 0f, 24f),
                    _shadowOpacity.CreateSlider("Shadow Opacity", 0f, 1f),
                    _shadowColor.CreateElement("Shadow Color")),
                UI.Fold("Behind",
                    UI.Row(_backdrop.CreateSlider("Backdrop (0 = forest, 1 = paper)", 0f, 1f),
                        MidiButton("Backdrop", "Backdrop Paper / Forest")),
                    _backdropColor.CreateElement("Backdrop Color"),
                    _flash.CreateSlider("Shutter Flash", 0f, 1f)));
        }

        [Inject]
        public void Construct([Nullable] IMidiBindingProvider midi, [Nullable] IMidiBindingUi midiUi)
        {
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        /// <summary>
        /// Keeps a new cut-out in the next slot (replacing the oldest), and pastes it too while Auto Place is on.
        /// </summary>
        public void Store(ArborCutoutFlipbook book)
        {
            book.Hold();
            _slots[_nextSlot]?.Let();
            _slots[_nextSlot] = book;
            _nextSlot = (_nextSlot + 1) % SlotCount;
            if (_autoPlace.Get()) Place(book);
        }

        /// <summary>Pastes the cut-out in a slot (0-based) at a new random spot. Empty slots do nothing.</summary>
        public void PlaceSlot(int slot)
        {
            if (slot >= 0 && slot < SlotCount && _slots[slot] != null) Place(_slots[slot]);
        }

        // Sized from the first frame's height in the shot.
        private void Place(ArborCutoutFlipbook book)
        {
            if (book.Frames.Count == 0) return;

            book.Hold();
            var zoom = _zoom.Get() * (1f + (Random.value * 2f - 1f) * _zoomVariation.Get());
            var height = Mathf.Min(book.Frames[0].ShotHeight * zoom, _maxSize.Get());
            _pieces.Add(new Piece(book, FindPlace(), Mathf.Max(0.02f, height), Turn(), Random.value < _mirror.Get(),
                Time.time));
        }

        private string SlotText()
        {
            var text = new System.Text.StringBuilder();
            for (var i = 0; i < SlotCount; i++)
            {
                var book = _slots[i];
                var kind = book == null ? "-" : book.Subject > 40000 ? "T" : "A";
                text.Append(kind).Append(book == null ? "" : book.Frames.Count.ToString()).Append(' ');
            }

            return text.ToString();
        }

        private Element[] SlotButtons(int from, int to)
        {
            var buttons = new List<Element>();
            for (var i = from; i < to; i++)
            {
                var slot = i;
                buttons.Add(UI.Button($"{slot + 1}", () => PlaceSlot(slot)));
                buttons.Add(MidiButton($"Slot {slot + 1}", $"Slot {slot + 1}"));
            }

            return buttons.ToArray();
        }

        // The pad flips between the paper backdrop and the forest behind, keeping the last paper strength.
        private void ToggleBackdrop()
        {
            var current = _backdrop.Get();
            if (current > 0f)
            {
                _lastBackdrop = current;
                _backdrop.Set(0f);
            }
            else
            {
                _backdrop.Set(_lastBackdrop > 0f ? _lastBackdrop : 1f);
            }
        }

        // A little crooked, and now and then lying on its side or upside down.
        private float Turn()
        {
            var quarters = Random.value < _quarterTurns.Get() ? Random.Range(1, 4) : 0;
            return (quarters * 90f + (Random.value * 2f - 1f) * _rotation.Get()) * Mathf.Deg2Rad;
        }

        /// <summary>True while the backdrop hides everything behind the collage.</summary>
        public bool CoversScreen => _on.Get() && _backdrop.Get() >= 0.999f;

        /// <summary>A short white flash, as the shutter fires.</summary>
        public void Flash()
        {
            _flashAmount = 1f;
        }

        public void Clear()
        {
            foreach (var piece in _pieces)
                piece.Leave(Time.time);
        }

        // Best-candidate placement: of a few random spots, the one farthest from the pieces already there.
        private Vector2 FindPlace()
        {
            var aspect = _camera ? _camera.aspect : 16f / 9f;
            var best = new Vector2(0.5f, 0.5f);
            var bestDistance = -1f;
            for (var i = 0; i < PlacementTries; i++)
            {
                var candidate = new Vector2(Random.Range(0.14f, 0.86f), Random.Range(0.2f, 0.8f));
                var distance = float.MaxValue;
                foreach (var piece in _pieces)
                {
                    if (piece.Leaving) continue;

                    var delta = candidate - piece.Place;
                    delta.x *= aspect;
                    distance = Mathf.Min(distance, delta.magnitude);
                }

                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        // Past the limit the oldest fade out; gone ones release their textures.
        private void Retire()
        {
            var staying = 0;
            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                if (_pieces[i].Leaving) continue;

                if (++staying > _limit.Get()) _pieces[i].Leave(Time.time);
            }

            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                if (!_pieces[i].Leaving || Time.time - _pieces[i].LeftAt < FadeSeconds) continue;

                _pieces[i].Book.Let();
                _pieces.RemoveAt(i);
            }
        }

        private void DrawPiece(Piece piece, Vector2 screen, int priority)
        {
            var age = Time.time - piece.Born;
            var pop = _popSeconds.Get() <= 0f ? 1f : EaseOutBack(Mathf.Clamp01(age / _popSeconds.Get()));
            var opacity = piece.Leaving ? 1f - Mathf.Clamp01((Time.time - piece.LeftAt) / FadeSeconds) : 1f;

            // Stop motion: frames loop, scaled by their own height in the shot and standing on the same bottom line.
            var frames = piece.Book.Frames;
            var index = Mathf.FloorToInt(age * Mathf.Max(0.1f, _playbackFps.Get())) % frames.Count;
            var frame = frames[index];
            var firstHeight = piece.Height * screen.y;
            var height = firstHeight * frame.ShotHeight / Mathf.Max(1e-4f, frames[0].ShotHeight);
            var width = height * frame.Texture.width / frame.Texture.height;
            var drop = (firstHeight - height) * 0.5f * pop;
            var center = new Vector2(piece.Place.x * screen.x - drop * Mathf.Sin(piece.Rotation),
                piece.Place.y * screen.y + drop * Mathf.Cos(piece.Rotation));
            var block = piece.Block;
            block.SetTexture(MainTexId, frame.Texture);
            block.SetFloat(KindId, 0f);
            block.SetVector(SpriteId, new Vector4(center.x, center.y, width, height));
            block.SetVector(PoseId, new Vector4(piece.Rotation, pop, opacity, piece.Mirrored ? 1f : 0f));
            block.SetVector(OutlineId, new Vector4(_outline.Get(), 0f, 0f, 0f));
            block.SetColor(OutlineColorId, _outlineColor.Get());
            block.SetVector(ShadowId, new Vector4(_shadowOffset.Get() * 0.6f, _shadowOffset.Get(), _shadowSoftness.Get(),
                _shadowOpacity.Get()));
            block.SetColor(ShadowColorId, _shadowColor.Get());
            Draw(block, priority);
        }

        private void DrawFill(Color color, int priority)
        {
            var block = new MaterialPropertyBlock();
            block.SetFloat(KindId, 1f);
            block.SetColor(FillColorId, color);
            Draw(block, priority);
        }

        // Transparent draws sort by priority first, which keeps the paste-up order.
        private void Draw(MaterialPropertyBlock block, int priority)
        {
            var renderParams = new RenderParams(_material)
            {
                camera = _camera,
                layer = gameObject.layer,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize),
                matProps = block,
                rendererPriority = priority
            };
            Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, 6);
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.7f;
            var u = t - 1f;
            return 1f + u * u * ((overshoot + 1f) * u + overshoot);
        }

        private Element MidiButton(string name, string displayName)
        {
            return _midiUi == null ? UI.Space() : _midiUi.CreateButton(MidiPrefix + name, displayName);
        }

        private void RegisterMidi()
        {
            if (_midiBindings == null) return;

            Register(MidiPrefix + "Collage", () => _on.Set(!_on.Get()));
            Register(MidiPrefix + "Collage Clear", Clear);
            Register(MidiPrefix + "Backdrop", ToggleBackdrop);
            for (var i = 0; i < SlotCount; i++)
            {
                var slot = i;
                Register(MidiPrefix + $"Slot {slot + 1}", () => PlaceSlot(slot));
            }
        }

        private void Register(string id, System.Action action)
        {
            var pressed = new Param<bool>(false);
            pressed.Changed += value =>
            {
                if (value) action();
            };
            _midiBindings.RegisterOneShot(id, pressed);
            _midiActionIds.Add(id);
        }

        private void UnregisterMidi()
        {
            if (_midiBindings == null) return;

            foreach (var id in _midiActionIds)
                _midiBindings.UnregisterAction(id);

            _midiActionIds.Clear();
        }

        private sealed class Piece
        {
            public Piece(ArborCutoutFlipbook book, Vector2 place, float height, float rotation, bool mirrored,
                float born)
            {
                Book = book;
                Place = place;
                Height = height;
                Rotation = rotation;
                Mirrored = mirrored;
                Born = born;
            }

            public ArborCutoutFlipbook Book { get; }

            /// <summary>Center on the screen, 0..1, Y down.</summary>
            public Vector2 Place { get; }

            /// <summary>The first frame's height, as a fraction of the screen height.</summary>
            public float Height { get; }

            public float Rotation { get; }

            public bool Mirrored { get; }

            public float Born { get; }

            public bool Leaving { get; private set; }

            public float LeftAt { get; private set; }

            public MaterialPropertyBlock Block { get; } = new();

            public void Leave(float time)
            {
                if (Leaving) return;

                Leaving = true;
                LeftAt = time;
            }
        }
    }
}
