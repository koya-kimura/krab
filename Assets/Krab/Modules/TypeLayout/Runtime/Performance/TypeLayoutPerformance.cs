using System;
using System.Collections.Generic;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Core.Text;
using Krab.TypeLayout.Performance.Patterns;
using Krab.TypeLayout.Unity.Fonts;
using Krab.TypeLayout.Unity.Rendering;
using PrefsGUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.TypeLayout.Performance
{
    /// <summary>
    /// Overlay text for performances: script-written patterns drawn on the output camera, switched and tuned from
    /// the settings UI and moving with the BPM clock.
    /// </summary>
    [RequireComponent(typeof(TypeLayoutCanvas), typeof(TypeLayoutFont))]
    [SettingsCategory("TypeLayout/Performance", 0)]
    public sealed partial class TypeLayoutPerformance : MonoBehaviour, ISettingsTarget
    {
        // Used only when no tempo clock is injected, so patterns still move in a bare Scene.
        private const float FallbackBpm = 120;
        /// <summary>The logo's smallest and largest size against the capitals' height.</summary>
        public const float MinLogoSize = 1f;
        public const float MaxLogoSize = 6f;

        /// <summary>The PrefsGUI key of <see cref="LogoMode"/>, for a show's own panel.</summary>
        public const string LogoModeKey = "TypeLayout Logo Mode";

        /// <summary>The PrefsGUI key of the logo's size against the capitals' height (1 to 6, 3.5 by default: the middle).</summary>
        public const string LogoSizeKey = "TypeLayout Logo Size";

        private static readonly Color SafeAreaGuideColor = new(0.2f, 0.9f, 1f, 0.5f);

        /// <summary>The logo modes in order, as the settings show them.</summary>
        public static readonly string[] LogoModeNames = { "文字", "ロゴ", "混ぜる" };

        [SerializeField] private Camera _outputCamera;

        private readonly PrefsBool _showGuides = new("TypeLayout Guides", false);
        private readonly PrefsColor _color = new("TypeLayout Color", Color.white);
        private readonly PrefsFloat _margin = new("TypeLayout Margin", 40);
        private readonly PrefsInt _logoMode = new(LogoModeKey, 0);
        private readonly PrefsFloat _logoSize = new(LogoSizeKey, 3.5f);

        // Empty keeps the file name set on TypeLayoutFont in the Inspector.
        private readonly PrefsString _fontName = new("TypeLayout Font", string.Empty);

        private readonly List<TypePattern> _patterns = new()
        {
            new FrameLoopPattern(),
            new CornersPattern(),
            new TickerPattern(),
            new ColumnsPattern(),
            new CrossPattern(),
            new WavePattern(),
            new OrbitPattern(),
            new LetterGridPattern(),
            new SpiralPattern(),
            new DiagonalPattern(),
            new ZigzagPattern(),
            new BigLetterPattern(),
            new RadialPattern(),
            new DialPattern(),
            new ScatterPattern(),
            new TunnelPattern(),
            new FlickerPattern()
        };

        private readonly TypeWords _words = new();
        private readonly TypeLayoutImageRenderer _images = new();

        private TypeLayoutCanvas _canvas;
        private TypeLayoutFont _font;
        private TypeLayoutDrawer _drawer;
        private IBPMManager _bpmManager;
        private string _attemptedFontName;

        private void Start()
        {
            if (!TryInitialize()) enabled = false;
        }

        private void Update()
        {
            // A script reload during Play clears the drawer without calling Start again.
            if (_drawer == null && !TryInitialize()) return;
            if (ApplyFontSelection()) _drawer = new TypeLayoutDrawer(_canvas, _font.Face, _images);

            var frame = new LayoutFrame(_outputCamera.pixelWidth, _outputCamera.pixelHeight);
            var margin = Mathf.Clamp(_margin.Get(), 0, (float)(frame.ReferenceHeight / 2 - 1));
            var safeArea = frame.SafeArea(margin);
            var bpm = _bpmManager?.CurrentBpm ?? FallbackBpm;
            var beats = _bpmManager?.Beat ?? Time.timeAsDouble * FallbackBpm / 60;
            _drawer.ShowGuides = _showGuides.Get();
            _drawer.Camera = _outputCamera;
            _drawer.Logo = Logo;
            _drawer.Metrics.Scale = LogoSize;
            if (_drawer.ShowGuides) UniteGuideRenderer.DrawRect(_canvas, safeArea, SafeAreaGuideColor);

            _words.BeginFrame(beats, bpm, DateTime.Now);
            var context = new PatternContext(frame, safeArea, beats, bpm, _drawer, _color.Get(), _words);
            var logoMode = Logo ? LogoMode : LogoMode.Text;
            var withLogo = logoMode == LogoMode.Text
                ? context
                : new PatternContext(frame, safeArea, beats, bpm, _drawer, _color.Get(), _words, logoMode);
            foreach (var pattern in _patterns)
            {
                // Each pattern from the panel's size: some scale it, some keep it inside their rows or cells.
                _drawer.Metrics.Scale = pattern.LogoScale(LogoSize);
                pattern.Draw(pattern.TakesLogo ? withLogo : context);
            }
        }

        private void OnDestroy()
        {
            _images.Dispose();
        }

        public IReadOnlyList<TypePattern> Patterns => _patterns;

        /// <summary>
        /// The picture the patterns lay out in place of words (white on clear, tinted by the text's color), given by
        /// the show; without it they lay out words whatever <see cref="LogoMode"/> says.
        /// </summary>
        public Texture Logo { get; set; }

        /// <summary>What the patterns lay out: words, a logo for each word, or every other word a logo. Saved.</summary>
        public LogoMode LogoMode
        {
            get => (LogoMode)Mathf.Clamp(_logoMode.Get(), 0, LogoModeNames.Length - 1);
            set => _logoMode.Set((int)value);
        }

        /// <summary>The logo's side against the capitals' height (MinLogoSize to MaxLogoSize). Saved.</summary>
        public float LogoSize
        {
            get => Mathf.Clamp(_logoSize.Get(), MinLogoSize, MaxLogoSize);
            set => _logoSize.Set(Mathf.Clamp(value, MinLogoSize, MaxLogoSize));
        }

        /// <summary>The camera the text is drawn on; its pixels are the patterns' output pixels.</summary>
        public Camera OutputCamera => _outputCamera;

        /// <summary>
        /// Adds a pattern written outside this module (a show's own), drawn after the others with the same context.
        /// Its settings page lists it only when the settings are built after this.
        /// </summary>
        public void AddPattern(TypePattern pattern)
        {
            if (pattern == null) throw new ArgumentNullException(nameof(pattern));
            if (!_patterns.Contains(pattern)) _patterns.Add(pattern);
        }

        /// <summary>The words the patterns show ({main}, {sub} and the list).</summary>
        public TypeWords Words => _words;

        [Inject]
        public void Construct(IBPMManager bpmManager)
        {
            _bpmManager = bpmManager;
        }

        private bool TryInitialize()
        {
            _font = GetComponent<TypeLayoutFont>();
            _attemptedFontName = null;
            ApplyFontSelection();
            if (!_outputCamera || _font.Face == null)
            {
                Debug.LogError($"{nameof(TypeLayoutPerformance)} requires an output {nameof(Camera)} and a loaded font.",
                    this);
                return false;
            }

            _canvas = GetComponent<TypeLayoutCanvas>();
            _canvas.Initialize(_outputCamera);
            _drawer = new TypeLayoutDrawer(_canvas, _font.Face, _images);
            return true;
        }

        // Tries each newly chosen font once, so a missing file keeps the current font without retrying every frame.
        private bool ApplyFontSelection()
        {
            var fontName = _fontName.Get();
            if (string.IsNullOrEmpty(fontName) || fontName == _attemptedFontName) return false;

            _attemptedFontName = fontName;
            var previous = _font.Face;
            return _font.Select(fontName) && _font.Face != previous;
        }

        private string CurrentFontName()
        {
            var fontName = _fontName.Get();
            if (!string.IsNullOrEmpty(fontName)) return fontName;

            return _font ? _font.LoadedFileName ?? string.Empty : string.Empty;
        }

        private void SetAllPatternsOff()
        {
            foreach (var pattern in _patterns)
                pattern.Enabled = false;
        }

        private int CountEnabled()
        {
            var count = 0;
            foreach (var pattern in _patterns)
            {
                if (pattern.Enabled) count++;
            }

            return count;
        }
    }
}
