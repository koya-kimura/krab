using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine.UIElements;

namespace Krab.Labs.Camerawork
{
    public sealed partial class CameraworkRig
    {
        private static readonly string[] SubjectNames = { "人", "木", "柱", "塔" };

        public string SettingsTitle => "Camerawork";

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            return ui.Column(
                ui.Label(Status),
                ui.Fold("被写体",
                    ui.Choice(_subject, "被写体", SubjectNames)),
                ui.Fold("サイズ（どれくらい写すか）",
                    ui.Choice(_size, "サイズ", CameraworkTerms.Sizes),
                    ui.Label(() => "→ " + CameraworkTerms.SizeNotes[(int)Size])),
                ui.Fold("アングル（どこから見るか）",
                    ui.Choice(_angle, "アングル", CameraworkTerms.Angles),
                    ui.Label(() => "→ " + CameraworkTerms.AngleNotes[(int)Angle]),
                    ui.Slider(_heading, "向き（被写体のまわりの角度）", -180f, 180f)),
                ui.Fold("動き（カメラがどう動くか）",
                    ui.Choice(_move, "動き", CameraworkTerms.Moves),
                    ui.Label(() => "→ " + CameraworkTerms.MoveNotes[MoveIndex]),
                    ui.Slider(_moveAmount, "動きの大きさ", 0f, 1f),
                    ui.Slider(_movePeriod, "往復の秒数", MinPeriod, 30f),
                    ui.Slider(_handheld, "手持ち", 0f, 1f),
                    ui.Label("→ " + CameraworkTerms.Handheld)),
                ui.Fold("カットのつなぎ方",
                    ui.Row(Enumerable.Range(0, CameraworkTerms.Cuts.Length)
                        .Select(i => (VisualElement)ui.Button(CameraworkTerms.Cuts[i], () => Play((CutSequence)i)))
                        .ToArray()),
                    ui.Label(() => "→ " + CameraworkTerms.CutNotes[(int)_sequence]),
                    ui.Label($"{CutSeconds:0}秒ごとに切り替わる。止めるには「なし」")),
                ui.Fold("レンズと切り替え",
                    ui.Slider(_fieldOfView, "画角（縦、度）", 10f, 100f),
                    ui.Slider(_blendSeconds, "設定を変えたときの移り変わりの秒数（0 = カット）", 0f, 5f)));
        }

        private int MoveIndex => UnityEngine.Mathf.Clamp(_move.Get(), 0, CameraworkTerms.Moves.Length - 1);

        private string Status()
        {
            var subject = SubjectNames[UnityEngine.Mathf.Clamp(_subject.Get(), 0, SubjectNames.Length - 1)];
            var shot = _sequence == CutSequence.None
                ? $"{CameraworkTerms.Sizes[(int)Size]}／{CameraworkTerms.Angles[(int)Angle]}"
                : $"カット：{CameraworkTerms.Cuts[(int)_sequence]}";
            return $"{subject}を撮る：{shot}／動き：{CameraworkTerms.Moves[MoveIndex]}";
        }
    }
}
