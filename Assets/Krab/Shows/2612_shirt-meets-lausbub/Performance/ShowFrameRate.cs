using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.Performance
{
    /// <summary>
    /// Fixes the show's frame rate (30 by default) with Application.targetFrameRate, VSync off, so the frame rate stays
    /// even whatever the world draws, and keeps running in the background (the output goes on while another app is in
    /// front). In place of Common's ApplicationFrameSettings, whose keys are shared with every other Scene: do not use
    /// both. Puts back the frame rate and VSync it found when destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShowFrameRate : MonoBehaviour, IConsoleSettings
    {
        private const int MinFrameRate = 15;
        private const int MaxFrameRate = 240;

        private static readonly int[] Presets = { 24, 30, 60 };

        private readonly PrefsBool _fixed = new("Show Frame Rate Fixed", true);
        private readonly PrefsInt _frameRate = new("Show Frame Rate", 30);

        private int _originalFrameRate;
        private int _originalVSyncCount;
        private bool _hasApplied;
        private bool _appliedFixed;
        private int _appliedFrameRate;

        private void Awake()
        {
            _originalFrameRate = Application.targetFrameRate;
            _originalVSyncCount = QualitySettings.vSyncCount;
            Application.runInBackground = true;
            ApplyIfChanged();
        }

        private void Update()
        {
            ApplyIfChanged();
        }

        private void OnDestroy()
        {
            Application.targetFrameRate = _originalFrameRate;
            QualitySettings.vSyncCount = _originalVSyncCount;
        }

        /// <summary>The fixed frame rate, or 0 when the frame rate is free.</summary>
        public int FixedFrameRate => _fixed.Get() ? Mathf.Clamp(_frameRate.Get(), MinFrameRate, MaxFrameRate) : 0;

        public string SettingsTitle => "Frame Rate";

        public VisualElement CreateSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Toggle(_fixed, "Fix FPS"),
                ui.Choice(_frameRate, "FPS", Presets),
                ui.Label(() => FixedFrameRate > 0
                    ? $"Fixed at {FixedFrameRate} fps (VSync off)"
                    : $"Free (VSync {_originalVSyncCount})"));
        }

        // VSync overrides targetFrameRate, so it is off while the frame rate is fixed. Also set again when something
        // else changed the frame rate.
        private void ApplyIfChanged()
        {
            var isFixed = _fixed.Get();
            var frameRate = FixedFrameRate;
            var kept = !isFixed || (Application.targetFrameRate == frameRate && QualitySettings.vSyncCount == 0);
            if (_hasApplied && kept && isFixed == _appliedFixed && frameRate == _appliedFrameRate) return;

            _hasApplied = true;
            _appliedFixed = isFixed;
            _appliedFrameRate = frameRate;
            QualitySettings.vSyncCount = isFixed ? 0 : _originalVSyncCount;
            Application.targetFrameRate = isFixed ? frameRate : -1;
        }
    }
}
