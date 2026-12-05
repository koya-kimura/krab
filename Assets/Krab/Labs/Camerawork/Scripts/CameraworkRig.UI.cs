using System.Linq;
using PrefsGUI;
using PrefsGUI.RosettaUI;
using RosettaUI;

namespace Krab.Labs.Camerawork
{
    public sealed partial class CameraworkRig
    {
        private static readonly string[] SubjectNames = { "人", "木", "柱", "塔" };

        public Element CreateElement()
        {
            return UI.Column(
                UI.Label(Status),
                UI.Fold("被写体",
                    Choices(SubjectNames, _subject)),
                UI.Fold("サイズ（どれくらい写すか）",
                    Choices(CameraworkTerms.Sizes, _size),
                    UI.Label(() => "→ " + CameraworkTerms.SizeNotes[(int)Size])),
                UI.Fold("アングル（どこから見るか）",
                    Choices(CameraworkTerms.Angles, _angle),
                    UI.Label(() => "→ " + CameraworkTerms.AngleNotes[(int)Angle]),
                    _heading.CreateSlider("向き（被写体のまわりの角度）", -180f, 180f)),
                UI.Fold("動き（カメラがどう動くか）",
                    Choices(CameraworkTerms.Moves.Take(5).ToArray(), _move, 0),
                    Choices(CameraworkTerms.Moves.Skip(5).ToArray(), _move, 5),
                    UI.Label(() => "→ " + CameraworkTerms.MoveNotes[MoveIndex]),
                    _moveAmount.CreateSlider("動きの大きさ", 0f, 1f),
                    _movePeriod.CreateSlider("往復の秒数", MinPeriod, 30f),
                    _handheld.CreateSlider("手持ち", 0f, 1f),
                    UI.Label("→ " + CameraworkTerms.Handheld)),
                UI.Fold("カットのつなぎ方",
                    UI.Row(Enumerable.Range(0, CameraworkTerms.Cuts.Length)
                        .Select(i => UI.Button(CameraworkTerms.Cuts[i], () => Play((CutSequence)i))).ToArray()),
                    UI.Label(() => "→ " + CameraworkTerms.CutNotes[(int)_sequence]),
                    UI.Label($"{CutSeconds:0}秒ごとに切り替わる。止めるには「なし」")),
                UI.Fold("レンズと切り替え",
                    _fieldOfView.CreateSlider("画角（縦、度）", 10f, 100f),
                    _blendSeconds.CreateSlider("設定を変えたときの移り変わりの秒数（0 = カット）", 0f, 5f)));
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

        private static Element Choices(string[] names, PrefsInt prefs, int first = 0)
        {
            return UI.Row(names.Select((name, i) => UI.Button(name, () => prefs.Set(first + i))).ToArray());
        }
    }
}
