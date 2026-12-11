using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Timing
{
    [SettingsCategory("Common/Timing", 10)]
    public sealed class TapTempoController : MonoBehaviour, ISettingsTarget
    {
        [SerializeField] private InputAction _tapTempoAction;

        private readonly PrefsInt _tapCount = new("TapCount", 4);

        private readonly TapTempoCounter _counter = new();
        private IBPMManager _bpmManager;

        private void Update()
        {
            _counter.Expire(Time.unscaledTimeAsDouble);
            if (_tapTempoAction != null && _tapTempoAction.WasPressedThisFrame()) Tap();
        }

        private void OnEnable()
        {
            _tapTempoAction?.Enable();
        }

        private void OnDisable()
        {
            _tapTempoAction?.Disable();
            _counter.Clear();
        }

        public string SettingsTitle => "Tap Tempo";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(ui.Slider(_tapCount, "Tap Count", 2, 16), ui.Button("Tap", Tap));
        }

        [Inject]
        public void Construct(IBPMManager manager)
        {
            _bpmManager = manager;
        }

        /// <summary>
        /// One tap; from the second within the timeout on, sets the BPM from the last taps and brings the beat's head
        /// onto the tap by the next beat. A second tap in the same instant (one press reaching here twice) is ignored.
        /// </summary>
        public void Tap()
        {
            if (_counter.Tap(Time.unscaledTimeAsDouble, _tapCount.Get(), out var bpm)) _bpmManager?.AlignBpm(bpm);
        }
    }
}