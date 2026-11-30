using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Bindings;
using Krab.Common.Midi.Views;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.ImageLayer.Unity.Library;
using Krab.ImageLayer.Unity.Loading;
using Krab.ImageLayer.Unity.Rendering;
using Krab.TypeLayout.Unity.Fonts;
using Krab.TypeLayout.Unity.Rendering;
using PrefsGUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Labs.Storefront
{
    /// <summary>
    /// An endless online-shop product grid that scrolls up with the beat. Three overlay cameras are drawn in order:
    /// card backgrounds (back canvas), product photos (image canvas), then text and motions (this canvas).
    /// </summary>
    [RequireComponent(typeof(Camera), typeof(TypeLayoutCanvas), typeof(TypeLayoutFont))]
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Storefront")]
    public sealed partial class StorefrontLayer : MonoBehaviour, IUiTarget
    {
        private static readonly int[] ColumnOptions = { 2, 3, 4, 6 };

        [SerializeField] private TypeLayoutCanvas _backCanvas;
        [SerializeField] private ImageLayerCanvas _images;

        private readonly PrefsString _libraryName = new("Storefront Library", "Sequences");
        private readonly PrefsInt _columnIndex = new("Storefront Columns", 2);
        private readonly PrefsInt _theme = new("Storefront Theme", 0);
        private readonly PrefsFloat _beatsPerRow = new("Storefront Beats Per Row", 2f);
        private readonly PrefsInt _motionEvery = new("Storefront Motion Every", 5);
        private readonly PrefsFloat _clipFramesPerBeat = new("Storefront Clip Frames Per Beat", 4f);

        private readonly List<StorefrontProduct> _allProducts = new();
        private readonly List<StorefrontProduct> _products = new();
        private readonly List<CardEvent> _events = new();
        private readonly List<long> _visibleSlots = new();
        private readonly System.Random _random = new();

        private TypeLayoutCanvas _canvas;
        private TypeLayoutFont _font;
        private Camera _camera;
        private ImageLibrary _library;
        private IBPMManager _bpmManager;
        private string _status = "Loading…";
        private double _lastBeat;
        private double _scroll;
        private double _jumpRemaining;
        private int _categoryIndex = -1;
        private int _shuffleSeed = 1;
        private int _cartCount;
        private float _zoom;
        private long _zoomSlot = -1;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _canvas = GetComponent<TypeLayoutCanvas>();
            _font = GetComponent<TypeLayoutFont>();
        }

        private async void Start()
        {
            _canvas.Initialize(_camera);
            if (_backCanvas) _backCanvas.Initialize(_backCanvas.GetComponent<Camera>());
            _lastBeat = Beat();
            RegisterMidi();
            try
            {
                _library = await ImageLibraryLoader.LoadAsync(_libraryName.Get(), ImageLoadOptions.Default,
                    progress => _status = $"Loading {progress:P0}", destroyCancellationToken);
                var issues = _library.Issues.Count;
                _status = $"{_library.Sets.Count} sets, {_library.TextureBytes / (1024 * 1024)} MB, " +
                          $"{_library.LoadSeconds:0.0} s" + (issues > 0 ? $", {issues} issues" : "");
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception, this);
            }

            Rebuild();
        }

        private void Update()
        {
            var beat = Beat();
            var beatDelta = beat - _lastBeat;
            _lastBeat = beat;
            Advance(beatDelta);
            _events.RemoveAll(cardEvent => beat > cardEvent.StartBeat + cardEvent.Beats);

            if (_products.Count == 0 || _font.Face == null) return;

            var layout = new GridLayout(_camera.pixelWidth, _camera.pixelHeight, Columns());
            DrawFeed(layout, beat);
        }

        private void OnDestroy()
        {
            UnregisterMidi();
            _library?.Dispose();
        }

        public TypeLayoutCanvas BackCanvas
        {
            get => _backCanvas;
            set => _backCanvas = value;
        }

        public ImageLayerCanvas Images
        {
            get => _images;
            set => _images = value;
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager, [Nullable] IMidiBindingProvider midi,
            [Nullable] IMidiBindingUi midiUi)
        {
            _bpmManager = bpmManager;
            _midiBindings = midi?.Bindings;
            _midiUi = midiUi;
        }

        public void Rebuild()
        {
            _allProducts.Clear();
            _allProducts.AddRange(StorefrontCatalog.Build(_library, _motionEvery.Get(), 12));
            ApplyFilter();
        }

        public void Shuffle()
        {
            _shuffleSeed++;
            ApplyFilter();
        }

        /// <summary>Steps through All → each category → All.</summary>
        public void NextCategory()
        {
            var categories = Categories();
            _categoryIndex = _categoryIndex + 1 >= categories.Count ? -1 : _categoryIndex + 1;
            ApplyFilter();
        }

        public void NextColumns() => _columnIndex.Set((_columnIndex.Get() + 1) % ColumnOptions.Length);

        public void NextTheme() => _theme.Set((_theme.Get() + 1) % StorefrontTheme.Count);

        public void JumpRow() => _jumpRemaining += 1.0;

        public void AddToCart() => AddEvent(CardEventKind.Cart, -1, 2f, 1);

        public void SoldOut() => AddEvent(CardEventKind.SoldOut, -1, 8f, 1);

        public void TriggerMotion(int kind) => AddEvent(CardEventKind.Motion, kind, 4f, 3);

        private void Advance(double beatDelta)
        {
            var rate = _paused.Value ? 0.0 : 1.0 / Mathf.Max(_beatsPerRow.Get(), 0.125f);
            if (_fast.Value) rate *= 3.0;
            if (_reverse.Value) rate = -rate;
            _scroll += beatDelta * rate;

            // A jump eases one whole row forward.
            var jump = _jumpRemaining * Mathf.Clamp01(Time.deltaTime * 12f);
            _jumpRemaining -= jump;
            _scroll += jump;

            var zoomTarget = _zoomHeld.Value ? 1f : 0f;
            _zoom = Mathf.MoveTowards(_zoom, zoomTarget, Time.deltaTime * 4f);
            if (_zoom <= 0f) _zoomSlot = -1;
            else if (_zoomSlot < 0) _zoomSlot = RandomVisibleSlot();
        }

        private void AddEvent(CardEventKind kind, int motion, float beats, int cards)
        {
            for (var i = 0; i < cards; i++)
            {
                var slot = RandomVisibleSlot();
                if (slot < 0) return;

                _events.Add(new CardEvent(kind, slot, motion, Beat(), beats));
                if (kind == CardEventKind.Cart) _cartCount++;
            }
        }

        private long RandomVisibleSlot() =>
            _visibleSlots.Count == 0 ? -1 : _visibleSlots[_random.Next(_visibleSlots.Count)];

        private void ApplyFilter()
        {
            var categories = Categories();
            if (_categoryIndex >= categories.Count) _categoryIndex = -1;
            var category = _categoryIndex < 0 ? null : categories[_categoryIndex];

            _products.Clear();
            _products.AddRange(_allProducts.Where(product => category == null || product.Category == category));
            StorefrontCatalog.Shuffle(_products, _shuffleSeed);
        }

        private List<string> Categories() =>
            _allProducts.Where(product => product.Motion < 0).Select(product => product.Category).Distinct()
                .ToList();

        private string CategoryLabel()
        {
            var categories = Categories();
            return _categoryIndex < 0 || _categoryIndex >= categories.Count ? "ALL" : categories[_categoryIndex];
        }

        private int Columns() => ColumnOptions[Mathf.Clamp(_columnIndex.Get(), 0, ColumnOptions.Length - 1)];

        private StorefrontProduct ProductAt(long slot)
        {
            var index = (int)(((slot % _products.Count) + _products.Count) % _products.Count);
            return _products[index];
        }

        private double Beat() => _bpmManager?.Beat ?? Time.timeAsDouble * 2.0;

        private enum CardEventKind
        {
            Cart,
            SoldOut,
            Motion
        }

        private readonly struct CardEvent
        {
            public CardEvent(CardEventKind kind, long slot, int motion, double startBeat, float beats)
            {
                Kind = kind;
                Slot = slot;
                Motion = motion;
                StartBeat = startBeat;
                Beats = beats;
            }

            public CardEventKind Kind { get; }
            public long Slot { get; }
            public int Motion { get; }
            public double StartBeat { get; }
            public float Beats { get; }

            /// <summary>0..1 through the event.</summary>
            public float Progress(double beat) => Mathf.Clamp01((float)((beat - StartBeat) / Beats));
        }
    }
}
