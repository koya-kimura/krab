using System;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Timing
{
    [SettingsCategory("Common/Timing", 0)]
    public sealed class BPMManager : MonoBehaviour, IBPMManager, ISettingsTarget
    {
        private const float _minBpm = 10f;
        private const float _maxBpm = 500f;

        private readonly PrefsFloat _bpm = new("BPM", 120);
        private float _currentBpm;

        private double _lastBeat;
        private float _pendingBpm;

        // While bringing the beat onto a tap: the speed (beats per second) until it reaches the target beat.
        private bool _aligning;
        private double _alignRate;
        private double _alignTarget;

        private void Awake()
        {
            _currentBpm = _bpm;
            _pendingBpm = _bpm;
        }

        private void Update()
        {
            if (!Mathf.Approximately(_bpm, _pendingBpm)) _pendingBpm = _bpm;

            if (_aligning)
            {
                Beat += Time.deltaTime * _alignRate;
                if (Beat >= _alignTarget) _aligning = false;
            }
            else
            {
                Beat += Time.deltaTime * (_currentBpm / 60.0);
            }

            if (Math.Floor(Beat) > Math.Floor(_lastBeat))
            {
                _currentBpm = _pendingBpm;
                OnBeat?.Invoke();
            }

            _lastBeat = Beat;
        }

        public event Action OnBeat;

        public double Beat { get; private set; }

        // Effective tempo; pending edits take effect at the next beat boundary.
        public float CurrentBpm => _currentBpm;

        public void SetBpm(float bpm)
        {
            if (bpm < _minBpm || _maxBpm < bpm) return;

            _bpm.Set(bpm);
            _pendingBpm = bpm;
        }

        public void AlignBpm(float bpm)
        {
            if (bpm < _minBpm || _maxBpm < bpm) return;

            _bpm.Set(bpm);
            _pendingBpm = bpm;
            _currentBpm = bpm;
            _alignRate = BeatAlignment.Rate(Beat, bpm, out _alignTarget);
            _aligning = true;
        }

        public string SettingsTitle => "BPM";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(ui.Slider(_bpm, "BPM", 40f, 240f));
        }
    }
}