using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor.Cutout
{
    // Feedback (残像) of the subject layer: the subjects are stamped over what was kept, which stays as it is (keep 1)
    // or fades, and may be zoomed, turned and moved a little each frame. Stamped every frame, or with the subjects'
    // held frames only when they are renewed, so the subjects leave whole copies of themselves behind. Cleared by hand
    // or every few beats.
    public sealed partial class ArborLayerEffects
    {
        private static readonly int FeedbackId = Shader.PropertyToID("_Feedback");
        private static readonly int FeedbackDriftId = Shader.PropertyToID("_FeedbackDrift");

        private readonly PrefsBool _feedback = new(Key + "Feedback", false);
        private readonly PrefsFloat _feedbackKeep = new(Key + "Feedback Keep", 1f);
        private readonly PrefsFloat _feedbackZoom = new(Key + "Feedback Zoom", 1f);
        private readonly PrefsInt _feedbackClearBeats = new(Key + "Feedback Clear Beats", 0);
        private readonly PrefsFloat _feedbackTurn = new(Key + "Feedback Turn", 0f);
        private readonly PrefsFloat _feedbackDriftX = new(Key + "Feedback Drift X", 0f);
        private readonly PrefsFloat _feedbackDriftY = new(Key + "Feedback Drift Y", 0f);

        private int _feedbackClears;
        private long _feedbackClearStep = long.MinValue;

        /// <summary>True when the subjects leave trails.</summary>
        public bool FeedbackOn => _feedback.Get();

        /// <summary>Goes up each time the trails are cleared, so the pass starts them again.</summary>
        public int FeedbackClears => _feedbackClears;

        private void ApplyFeedback()
        {
            _material.SetVector(FeedbackId, new Vector4(Mathf.Clamp01(_feedbackKeep.Get()), Mathf.Max(0.01f, _feedbackZoom.Get()),
                _feedbackTurn.Get() * Mathf.Deg2Rad, 0f));
            _material.SetVector(FeedbackDriftId, new Vector4(_feedbackDriftX.Get(), _feedbackDriftY.Get(), 0f, 0f));
        }

        private void ClearFeedback() => _feedbackClears++;

        // Every few beats (0: never), the trails start again.
        private void UpdateFeedbackClear()
        {
            var beats = _feedbackClearBeats.Get();
            if (!_feedback.Get() || beats <= 0)
            {
                _feedbackClearStep = long.MinValue;
                return;
            }

            var beat = _bpmManager?.Beat ?? Time.timeAsDouble * FallbackBeatsPerSecond;
            var step = (long)System.Math.Floor(beat / beats);
            if (_feedbackClearStep != long.MinValue && step != _feedbackClearStep) ClearFeedback();
            _feedbackClearStep = step;
        }

        private VisualElement CreateFeedbackSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Section("残像（被写体の層をスタンプのように残す。被写体をコマ落としすると、更新のたびに1つずつ残る）"),
                ui.Slider(_feedbackKeep, "残り（1でずっと残る）", 0.5f, 1f),
                ui.Slider(_feedbackClearBeats, "拍で消す（0で消さない）", 0, 16),
                ui.Slider(_feedbackZoom, "ズーム（1フレームごと）", 0.9f, 1.1f),
                ui.Slider(_feedbackTurn, "回転（度／フレーム）", -5f, 5f),
                ui.Slider(_feedbackDriftX, "横へ（px／フレーム）", -30f, 30f),
                ui.Slider(_feedbackDriftY, "縦へ（px／フレーム）", -30f, 30f),
                ui.Button("消す", ClearFeedback, MidiPrefix + "Look Feedback Clear", "Look Feedback Clear"));
        }
    }
}
