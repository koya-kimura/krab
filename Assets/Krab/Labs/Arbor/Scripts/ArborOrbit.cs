using Krab.Common.Timing;
using Krab.Common.Views;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;
using UnityEngine;
using UnitySimpleContainer;

namespace Krab.Labs.Arbor
{
    /// <summary>
    /// Circles this camera around the tree at a pace set in beats, framing it by its fully grown size.
    /// A stand-in for a Cinemachine rig until camera work is designed.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [UiTarget("Labs", "Arbor Camera")]
    public sealed class ArborOrbit : MonoBehaviour, IUiTarget
    {
        private const float FallbackBeatsPerSecond = 2f;
        private const float FollowSharpness = 2f;

        [SerializeField] private ArborTree _tree;

        private readonly PrefsFloat _degreesPerBeat = new("Arbor Camera Degrees Per Beat", 2f);
        private readonly PrefsFloat _distance = new("Arbor Camera Distance", 1.1f);
        private readonly PrefsFloat _height = new("Arbor Camera Height", 0.35f);
        private readonly PrefsFloat _lookHeight = new("Arbor Camera Look Height", 0.5f);
        private readonly PrefsFloat _bob = new("Arbor Camera Bob", 0.1f);
        private readonly PrefsFloat _bobBeats = new("Arbor Camera Bob Beats", 32f);

        private IBPMManager _bpmManager;
        private double _lastBeat;
        private float _azimuthDegrees;
        private Vector3 _center;
        private float _size;
        private bool _framed;

        private void Start()
        {
            if (!_tree) Debug.LogError($"{nameof(ArborOrbit)} requires an {nameof(ArborTree)}.", this);

            _lastBeat = CurrentBeat();
        }

        private void LateUpdate()
        {
            if (!_tree) return;

            var beat = CurrentBeat();
            _azimuthDegrees = (_azimuthDegrees + (float)(beat - _lastBeat) * _degreesPerBeat.Get()) % 360f;
            _lastBeat = beat;

            // Eased toward the new tree's size so a regrow does not jump the camera.
            var bounds = _tree.Bounds;
            var size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            var follow = _framed ? 1f - Mathf.Exp(-FollowSharpness * Time.deltaTime) : 1f;
            _center = Vector3.Lerp(_center, bounds.center, follow);
            _size = Mathf.Lerp(_size, size, follow);
            _framed = true;

            var bottom = _center.y - _size * 0.5f;
            var bobBeats = Mathf.Max(1f, _bobBeats.Get());
            var bob = Mathf.Sin((float)(beat / bobBeats) * Mathf.PI * 2f) * _bob.Get();
            var rotation = Quaternion.Euler(0f, _azimuthDegrees, 0f);
            var position = new Vector3(_center.x, bottom + _size * (_height.Get() + bob), _center.z) +
                           rotation * Vector3.back * (_size * _distance.Get());
            var target = new Vector3(_center.x, bottom + _size * _lookHeight.Get(), _center.z);

            transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        }

        public ArborTree Tree
        {
            get => _tree;
            set => _tree = value;
        }

        public Element CreateElement()
        {
            return UI.Column(
                _degreesPerBeat.CreateSlider("Degrees Per Beat", -20f, 20f),
                _distance.CreateSlider("Distance (x tree size)", 0.2f, 4f),
                _height.CreateSlider("Height (x tree size)", -0.2f, 1.5f),
                _lookHeight.CreateSlider("Look Height (x tree size)", 0f, 1f),
                _bob.CreateSlider("Bob", 0f, 0.5f),
                _bobBeats.CreateSlider("Bob Beats", 1f, 128f));
        }

        [Inject]
        public void Construct([Nullable] IBPMManager bpmManager)
        {
            _bpmManager = bpmManager;
        }

        private double CurrentBeat() => _bpmManager?.Beat ?? Time.time * FallbackBeatsPerSecond;
    }
}
