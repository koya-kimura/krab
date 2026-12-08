using Krab.Console.Prefs;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arbor
{
    /// <summary>Which layer the held frames keep.</summary>
    public enum ArborHoldTarget
    {
        None,
        All,
        Background,
        Subjects
    }

    /// <summary>This frame's held frames: which layer, and whether the kept frame is renewed now.</summary>
    public readonly struct ArborFrameHold
    {
        public ArborFrameHold(ArborHoldTarget target, bool refresh)
        {
            Target = target;
            Refresh = refresh;
        }

        public ArborHoldTarget Target { get; }

        public bool Refresh { get; }
    }

    // Held frames (コマ落とし): the show keeps its fixed frame rate, and the picture (or one layer of it) is renewed
    // fewer times a second, or once a beat. 12 from 30 renews every 3, then 2 frames.
    public sealed partial class ArborLayerEffects
    {
        private const float FallbackBeatsPerSecond = 2f;
        private const float FallbackFrameRate = 30f;

        // Rates (frames a second; negative: renewals a beat). The first is every frame.
        private static readonly float[] Rates = { 0f, 15f, 12f, 10f, 7.5f, -4f, -2f, -1f };
        private static readonly string[] RateNames = { "毎フレーム", "15", "12", "10", "7.5", "1/4拍", "1/2拍", "1拍" };
        private static readonly string[] TargetNames = { "全体", "背景", "被写体" };

        private readonly PrefsInt _rate = new("Arbor Look Frames Rate", 0);
        private readonly PrefsInt _target = new("Arbor Look Frames Target", 0);

        private long _step = long.MinValue;

        /// <summary>This frame's held frames, for the pass.</summary>
        public ArborFrameHold Hold { get; private set; }

        private float Rate => Rates[Mathf.Clamp(_rate.Get(), 0, Rates.Length - 1)];

        private string FramesSummary =>
            Rate == 0f ? "毎フレーム" : $"{RateNames[Mathf.Clamp(_rate.Get(), 0, RateNames.Length - 1)]}（{TargetNames[TargetIndex]}）";

        private int TargetIndex => Mathf.Clamp(_target.Get(), 0, TargetNames.Length - 1);

        // Once a frame: renewed when the rate's step changes.
        private void UpdateHold()
        {
            var rate = Rate;
            if (rate == 0f)
            {
                _step = long.MinValue;
                Hold = new ArborFrameHold(ArborHoldTarget.None, true);
                return;
            }

            double position;
            if (rate > 0f)
            {
                var frameRate = Application.targetFrameRate > 0 ? Application.targetFrameRate : FallbackFrameRate;
                position = Time.frameCount * (double)rate / frameRate;
            }
            else
            {
                position = (_bpmManager?.Beat ?? Time.timeAsDouble * FallbackBeatsPerSecond) * -rate;
            }

            var step = (long)System.Math.Floor(position);
            var refresh = step != _step;
            _step = step;
            Hold = new ArborFrameHold(ArborHoldTarget.All + TargetIndex, refresh);
        }

        private void NextRate() => _rate.Set((Mathf.Clamp(_rate.Get(), 0, Rates.Length - 1) + 1) % Rates.Length);

        private void NextTarget() => _target.Set((TargetIndex + 1) % TargetNames.Length);

        private void FramesOff() => _rate.Set(0);

        private VisualElement CreateFramesSettings(ConsoleSettingsUi ui)
        {
            return ui.Column(
                ui.Section("コマ落とし（fpsは固定のまま、絵の更新だけ減らす）"),
                ui.Choice(_rate, "更新", RateNames),
                ui.Choice(_target, "対象", TargetNames),
                ui.Row(
                    ui.Button("次の更新", NextRate, MidiPrefix + "Frames Next", "Frames Next"),
                    ui.Button("次の対象", NextTarget, MidiPrefix + "Frames Target", "Frames Target"),
                    ui.Button("毎フレーム", FramesOff, MidiPrefix + "Frames Off", "Frames Off")));
        }
    }
}
