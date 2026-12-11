using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Cutout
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

    // Held frames (コマ落とし), an effect of the background and the subject layers (the front held with the subjects):
    // the show keeps its fixed frame rate, and those layers are renewed once every so many frames, or so many times a
    // beat, at one rate for both.
    public sealed partial class WorldLayerEffects
    {
        private const float FallbackBeatsPerSecond = 2f;

        // Rates (positive: each picture held this many frames; negative: renewals a beat).
        private static readonly float[] Rates = { 2f, 3f, 4f, 5f, 6f, 8f, 12f, -4f, -2f, -1f };
        private static readonly string[] RateNames =
            { "2コマ", "3コマ", "4コマ", "5コマ", "6コマ", "8コマ", "12コマ", "1/4拍", "1/2拍", "1拍" };

        private readonly PrefsInt _rate = new("Arbor Look Frames Speed", 1);

        private long _step = long.MinValue;

        /// <summary>This frame's held frames, for the pass.</summary>
        public ArborFrameHold Hold { get; private set; }

        private int RateIndex => Mathf.Clamp(_rate.Get(), 0, Rates.Length - 1);

        private ArborHoldTarget HoldTarget
        {
            get
            {
                var background = _background.Frames.Get();
                var subjects = _subjects.Frames.Get();
                if (background && subjects) return ArborHoldTarget.All;
                if (background) return ArborHoldTarget.Background;
                return subjects ? ArborHoldTarget.Subjects : ArborHoldTarget.None;
            }
        }

        private string FramesSummary => HoldTarget == ArborHoldTarget.None ? "なし" : $"{RateNames[RateIndex]}";

        // Once a frame: renewed when the rate's step changes.
        private void UpdateHold()
        {
            var target = HoldTarget;
            var rate = Rates[RateIndex];
            if (target == ArborHoldTarget.None)
            {
                _step = long.MinValue;
                Hold = new ArborFrameHold(ArborHoldTarget.None, true);
                return;
            }

            double position;
            if (rate > 0f)
                position = Time.frameCount / (double)rate;
            else
            {
                position = (_bpmManager?.Beat ?? Time.timeAsDouble * FallbackBeatsPerSecond) * -rate;
            }

            var step = (long)System.Math.Floor(position);
            var refresh = step != _step;
            _step = step;
            Hold = new ArborFrameHold(target, refresh);
        }

        private void NextRate() => _rate.Set((RateIndex + 1) % Rates.Length);

        private void FramesOff()
        {
            _background.Frames.Set(false);
            _subjects.Frames.Set(false);
        }

        private VisualElement CreateFramesSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Section("コマ落とし（fpsは固定のまま、絵の更新だけ減らす。オンオフは層ごと）"),
                ui.Choice(_rate, "更新", RateNames),
                ui.Row(
                    ui.Button("次の更新", NextRate, MidiPrefix + "Frames Next", "Frames Next Rate"),
                    ui.Button("コマ落としオフ", FramesOff, MidiPrefix + "Frames Off", "Frames Off")));
        }
    }
}
