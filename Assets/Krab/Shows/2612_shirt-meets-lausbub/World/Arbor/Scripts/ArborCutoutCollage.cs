using System.Collections.Generic;
using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>
    /// Shows what <see cref="ArborCutoutShutter"/> cuts out, on its own overlay camera above the world (so the screen
    /// effects leave it sharp), in one of two ways:
    /// <list type="bullet">
    /// <item>Collage: pasted here and there like scissored photographs, with a paper edge and a soft shadow, a little
    /// turned, popping in; the oldest fade out past the limit.</item>
    /// <item>Feature: the shot's biggest cut-out alone, large and upright, standing at the bottom of the paper, with
    /// no edge or shadow, like a photograph's figure on a plain page.</item>
    /// </list>
    /// The paper (a plain color, by default the Fill's, so the hole in the world and the figure on the page match)
    /// covers the whole screen or one half of it, leaving the world in the other half.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ArborCutoutCollage : MonoBehaviour, IConsoleSettings
    {
        private const string ShaderName = "Hidden/Krab/Shows/ShirtMeetsLausbub/ArborCutoutCollage";
        private const float BoundsSize = 100000f;
        private const float FadeSeconds = 0.4f;
        private const int PlacementTries = 24;
        private const int SlotCount = 8;

        // The feature stands this far (screen height) above the paper's bottom and keeps this share of its width.
        private const float FeatureBottomMargin = 0.04f;
        private const float FeatureMaxWidth = 0.92f;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int KindId = Shader.PropertyToID("_Kind");
        private static readonly int FillRectId = Shader.PropertyToID("_FillRect");
        private static readonly int SpriteId = Shader.PropertyToID("_Sprite");
        private static readonly int PoseId = Shader.PropertyToID("_Pose");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int OutlineId = Shader.PropertyToID("_Outline");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int ShadowId = Shader.PropertyToID("_Shadow");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        private static readonly int LookId = Shader.PropertyToID("_Look");
        private static readonly int LookTintId = Shader.PropertyToID("_LookTint");

        // The paper's area, 0..1 with Y down: x, y, width, height (Full, Left, Right, Top, Bottom).
        private static readonly Rect[] PaperAreas =
        {
            new(0f, 0f, 1f, 1f), new(0f, 0f, 0.5f, 1f), new(0.5f, 0f, 0.5f, 1f), new(0f, 0f, 1f, 0.5f),
            new(0f, 0.5f, 1f, 0.5f)
        };

        // Where the feature stands across the paper: Center, Left, Right.
        private static readonly float[] FeaturePlaces = { 0.5f, 0.3f, 0.7f };

        [SerializeField] private ArborCutoutFill _fill;

        // Referenced so player builds include it.
        [SerializeField] private Shader _shader;

        private readonly List<Piece> _pieces = new();
        private readonly ArborCutoutFlipbook[] _slots = new ArborCutoutFlipbook[SlotCount];

        private Camera _camera;
        private Material _material;
        private float _flashAmount;
        private int _nextSlot;
        private int _featureFrame = -1;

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

            if (!_fill) _fill = FindFirstObjectByType<ArborCutoutFill>();
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RegisterMidi();
        }

        private void Update()
        {
            Retire();
            _flashAmount = Mathf.MoveTowards(_flashAmount, 0f, Time.deltaTime * 4f);
            if (!_on.Get()) return;

            var priority = 0;
            var paper = PaperColor;
            paper.a = _backdrop.Get();
            if (paper.a > 0f) DrawFill(paper, PaperArea, priority++);

            var screen = new Vector2(_camera.pixelWidth, _camera.pixelHeight);
            foreach (var piece in _pieces)
                DrawPiece(piece, screen, priority++);

            if (_flashAmount > 0f) DrawFill(new Color(1f, 1f, 1f, _flashAmount * _flash.Get()), PaperAreas[0], priority);
        }

        private void OnDestroy()
        {
            _midi.Clear();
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

        public ArborCutoutFill Fill
        {
            get => _fill;
            set => _fill = value;
        }

        /// <summary>True while the paper hides everything behind the collage (whole screen, fully opaque).</summary>
        public bool CoversScreen => _on.Get() && _backdrop.Get() >= 0.999f && PaperArea == PaperAreas[0];

        private Color PaperColor => _matchFill.Get() && _fill ? _fill.Color : _backdropColor.Get();

        private Rect PaperArea => PaperAreas[Mathf.Clamp(_paperArea.Get(), 0, PaperAreas.Length - 1)];

        /// <summary>
        /// Keeps a new cut-out in the next slot (replacing the oldest). With Feature on, the first of a shot becomes
        /// the feature; otherwise every one is pasted while Auto Place is on.
        /// </summary>
        public void Store(ArborCutoutFlipbook book)
        {
            book.Hold();
            _slots[_nextSlot]?.Let();
            _slots[_nextSlot] = book;
            _nextSlot = (_nextSlot + 1) % SlotCount;
            if (_feature.Get())
            {
                // A shot stores its cut-outs in one frame, biggest first.
                if (_featureFrame == Time.frameCount) return;

                _featureFrame = Time.frameCount;
                ShowFeature(book);
            }
            else if (_autoPlace.Get())
            {
                Place(book);
            }
        }

        /// <summary>Shows the cut-out in a slot (0-based): as the feature, or pasted at a new spot. Empty slots do nothing.</summary>
        public void PlaceSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount || _slots[slot] == null) return;

            if (_feature.Get())
                ShowFeature(_slots[slot]);
            else
                Place(_slots[slot]);
        }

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

        // Sized from the first frame's height in the shot.
        private void Place(ArborCutoutFlipbook book)
        {
            if (book.Frames.Count == 0) return;

            book.Hold();
            var zoom = _zoom.Get() * (1f + (Random.value * 2f - 1f) * _zoomVariation.Get());
            var height = Mathf.Min(book.Frames[0].ShotHeight * zoom, _maxSize.Get());
            _pieces.Add(new Piece(book, FindPlace(), Mathf.Max(0.02f, height), Turn(), Random.value < _mirror.Get(),
                false, Time.time));
        }

        // The new feature replaces the last one.
        private void ShowFeature(ArborCutoutFlipbook book)
        {
            if (book.Frames.Count == 0) return;

            foreach (var piece in _pieces)
            {
                if (piece.Featured) piece.Leave(Time.time);
            }

            book.Hold();
            _pieces.Add(new Piece(book, Vector2.zero, 0f, 0f, false, true, Time.time));
        }

        // A little crooked, and now and then lying on its side or upside down.
        private float Turn()
        {
            var quarters = Random.value < _quarterTurns.Get() ? Random.Range(1, 4) : 0;
            return (quarters * 90f + (Random.value * 2f - 1f) * _rotation.Get()) * Mathf.Deg2Rad;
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
                    if (piece.Leaving || piece.Featured) continue;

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

        // Past the limit the oldest fade out (the feature always stays); gone ones release their textures.
        private void Retire()
        {
            var staying = 0;
            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                if (_pieces[i].Leaving || _pieces[i].Featured) continue;

                if (++staying > _limit.Get()) _pieces[i].Leave(Time.time);
            }

            for (var i = _pieces.Count - 1; i >= 0; i--)
            {
                if (!_pieces[i].Leaving || Time.time - _pieces[i].LeftAt < FadeSeconds) continue;

                _pieces[i].Book.Let();
                _pieces.RemoveAt(i);
            }
        }

        // The feature follows the paper's area and the chosen place as they change: upright, standing on the paper's
        // bottom, as tall as Feature Size allows within its width. Behind the world (no paper), the whole screen.
        private void FeaturePose(Piece piece, Vector2 screen, out Vector2 place, out float height)
        {
            var area = _backdrop.Get() > 0f ? PaperArea : PaperAreas[0];
            var first = piece.Book.Frames[0].Texture;
            // Width per height, both as fractions of the screen.
            var aspect = (float)first.width / Mathf.Max(1, first.height) * screen.y / screen.x;
            height = Mathf.Min(area.height * _featureSize.Get(), area.width * FeatureMaxWidth / Mathf.Max(1e-4f, aspect));
            var across = FeaturePlaces[Mathf.Clamp(_featurePlace.Get(), 0, FeaturePlaces.Length - 1)];
            var halfWidth = height * aspect * 0.5f;
            var x = Mathf.Clamp(area.x + area.width * across, area.x + halfWidth, area.xMax - halfWidth);
            place = new Vector2(x, area.yMax - FeatureBottomMargin - height * 0.5f);
        }

        private void DrawPiece(Piece piece, Vector2 screen, int priority)
        {
            var age = Time.time - piece.Born;
            var popSeconds = _popSeconds.Get();
            var leaving = piece.Leaving ? 1f - Mathf.Clamp01((Time.time - piece.LeftAt) / FadeSeconds) : 1f;

            // The collage pops in; the feature just fades in, like a photograph.
            float pop, opacity;
            if (piece.Featured)
            {
                pop = 1f;
                opacity = leaving * (popSeconds <= 0f ? 1f : Mathf.Clamp01(age / popSeconds));
            }
            else
            {
                pop = popSeconds <= 0f ? 1f : EaseOutBack(Mathf.Clamp01(age / popSeconds));
                opacity = leaving;
            }

            var place = piece.Place;
            var pieceHeight = piece.Height;
            if (piece.Featured) FeaturePose(piece, screen, out place, out pieceHeight);

            // Stop motion: frames loop, scaled by their own height in the shot and standing on the same bottom line.
            var frames = piece.Book.Frames;
            var index = Mathf.FloorToInt(age * Mathf.Max(0.1f, _playbackFps.Get())) % frames.Count;
            var frame = frames[index];
            var firstHeight = pieceHeight * screen.y;
            var height = firstHeight * frame.ShotHeight / Mathf.Max(1e-4f, frames[0].ShotHeight);
            var width = height * frame.Texture.width / frame.Texture.height;
            var drop = (firstHeight - height) * 0.5f * pop;
            var center = new Vector2(place.x * screen.x - drop * Mathf.Sin(piece.Rotation),
                place.y * screen.y + drop * Mathf.Cos(piece.Rotation));
            var block = piece.Block;
            block.SetTexture(MainTexId, frame.Texture);
            block.SetFloat(KindId, 0f);
            block.SetVector(SpriteId, new Vector4(center.x, center.y, width, height));
            block.SetVector(PoseId, new Vector4(piece.Rotation, pop, opacity, piece.Mirrored ? 1f : 0f));
            block.SetVector(OutlineId, new Vector4(piece.Featured ? 0f : _outline.Get(), 0f, 0f, 0f));
            block.SetColor(OutlineColorId, _outlineColor.Get());
            block.SetVector(ShadowId, new Vector4(_shadowOffset.Get() * 0.6f, _shadowOffset.Get(), _shadowSoftness.Get(),
                piece.Featured ? 0f : _shadowOpacity.Get()));
            block.SetColor(ShadowColorId, _shadowColor.Get());
            block.SetVector(LookId, Look);
            block.SetColor(LookTintId, _tintColor.Get());
            Draw(block, priority);
        }

        // Fills are drawn one after another in a frame, so each gets its own block.
        private void DrawFill(Color color, Rect area, int priority)
        {
            var block = new MaterialPropertyBlock();
            block.SetFloat(KindId, 1f);
            block.SetVector(FillRectId, new Vector4(area.xMin, area.yMin, area.xMax, area.yMax));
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

        private sealed class Piece
        {
            public Piece(ArborCutoutFlipbook book, Vector2 place, float height, float rotation, bool mirrored,
                bool featured, float born)
            {
                Book = book;
                Place = place;
                Height = height;
                Rotation = rotation;
                Mirrored = mirrored;
                Featured = featured;
                Born = born;
            }

            public ArborCutoutFlipbook Book { get; }

            /// <summary>Center on the screen, 0..1, Y down (the feature works its own out each frame).</summary>
            public Vector2 Place { get; }

            /// <summary>The first frame's height, as a fraction of the screen height.</summary>
            public float Height { get; }

            public float Rotation { get; }

            public bool Mirrored { get; }

            public bool Featured { get; }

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
