using System;
using System.Collections.Generic;
using Krab.Common.Timing;
using Krab.Common.Views;
using Krab.Console.Prefs;
using Krab.TypeLayout.Core.Geometry;
using Krab.TypeLayout.Performance.Patterns;
using Krab.TypeLayout.Unity.Fonts;
using Krab.TypeLayout.Unity.Rendering;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.TypeLayout.Performance
{
    /// <summary>
    /// Overlay text for performances: script-written patterns drawn on the output camera, switched and tuned from
    /// the settings UI and moving with the BPM clock.
    /// </summary>
    [RequireComponent(typeof(TypeLayoutCanvas), typeof(TypeLayoutFont))]
    [UiTarget("TypeLayout/Performance", "Type Layout", 0)]
    public sealed partial class TypeLayoutPerformance : MonoBehaviour, IUiTarget, IConsoleSettings
    {
        // Used only when no tempo clock is injected, so patterns still move in a bare Scene.
        private const float FallbackBpm = 120;

        private static readonly Color SafeAreaGuideColor = new(0.2f, 0.9f, 1f, 0.5f);

        [SerializeField] private Camera _outputCamera;

        private readonly PrefsBool _showGuides = new("TypeLayout Guides", false);
        private readonly PrefsColor _color = new("TypeLayout Color", Color.white);
        private readonly PrefsFloat _margin = new("TypeLayout Margin", 40);

        // Empty keeps the file name set on TypeLayoutFont in the Inspector.
        private readonly PrefsString _fontName = new("TypeLayout Font", string.Empty);

        private readonly TypePattern[] _patterns =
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
            if (ApplyFontSelection()) _drawer = new TypeLayoutDrawer(_canvas, _font.Face);

            var frame = new LayoutFrame(_outputCamera.pixelWidth, _outputCamera.pixelHeight);
            var margin = Mathf.Clamp(_margin.Get(), 0, (float)(frame.ReferenceHeight / 2 - 1));
            var safeArea = frame.SafeArea(margin);
            var bpm = _bpmManager?.CurrentBpm ?? FallbackBpm;
            var beats = _bpmManager?.Beat ?? Time.timeAsDouble * FallbackBpm / 60;
            _drawer.ShowGuides = _showGuides.Get();
            if (_drawer.ShowGuides) UniteGuideRenderer.DrawRect(_canvas, safeArea, SafeAreaGuideColor);

            _words.BeginFrame(beats, bpm, DateTime.Now);
            var context = new PatternContext(frame, safeArea, beats, bpm, _drawer, _color.Get(), _words);
            foreach (var pattern in _patterns)
                pattern.Draw(context);
        }

        public IReadOnlyList<TypePattern> Patterns => _patterns;

        public Element CreateElement()
        {
            return UI.Tabs(
                ("Patterns", CreatePatternsTab),
                ("Words", _words.CreateElement),
                ("Display", CreateDisplayTab));
        }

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
            _drawer = new TypeLayoutDrawer(_canvas, _font.Face);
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

        private Element CreatePatternsTab()
        {
            var elements = new List<Element>
            {
                UI.Row(
                    UI.Button("All Off", SetAllPatternsOff),
                    UI.Label(() => $"{CountEnabled()} / {_patterns.Length} on")),
                UI.Space()
            };
            foreach (var pattern in _patterns)
                elements.Add(pattern.CreateElement());

            return UI.Column(elements);
        }

        private Element CreateDisplayTab()
        {
            var fonts = new List<string>(TypeLayoutFont.ListFonts());
            var current = CurrentFontName();
            if (current.Length > 0 && !fonts.Contains(current)) fonts.Insert(0, current);

            return UI.Column(
                UI.Dropdown("Font", CurrentFontName, value => _fontName.Set(value), fonts),
                _color.CreateElement("Color"),
                _margin.CreateSlider("Safe Area Margin", 0f, 300f),
                _showGuides.CreateElement("Guides"),
                UI.Label("Guides: cyan = safe area, yellow = paths, magenta = glyph anchors."));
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
