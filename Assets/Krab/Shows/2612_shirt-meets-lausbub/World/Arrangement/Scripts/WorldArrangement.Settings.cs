using System;
using System.Linq;
using Krab.Common.Views;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Shows.ShirtMeetsLausbub.World.Arrangement
{
    // The settings, the console panel's keys, the MIDI pads and placing anew every few beats.
    public sealed partial class WorldArrangement : ISettingsTarget
    {
        private const string Key = "World Arrangement ";
        private const string MidiPrefix = "World.Arrangement.";
        private const int MaxCount = 300;

        private static readonly int[] AutoBeats = { 0, 1, 2, 4, 8, 16, 32 };
        private static readonly string[] AutoBeatNames = { "オフ", "1拍", "2拍", "4拍", "8拍", "16拍", "32拍" };
        private static readonly string[] FacingNames = { "水平", "正面" };

        // The flow's speed is in times through the layout per this many beats.
        private const float FlowBeats = 16f;

        // 0 is off; then the samplers, in order (a value past them, saved from a longer list, is off).
        private readonly PrefsInt _layout = new(Key + "Layout", 0);
        private readonly PrefsInt _objects = new(Key + "Objects", 0);
        private readonly PrefsInt _count = new(Key + "Count", 24);
        private readonly PrefsFloat _radius = new(Key + "Radius", 18f);
        private readonly PrefsFloat _size = new(Key + "Size", 1f);
        // 0 lies level before the camera, 1 stands facing it (the layout's level turned up into the frame).
        private readonly PrefsInt _facing = new(Key + "Facing", 0);
        private readonly PrefsFloat _flow = new(Key + "Flow", 1f);
        private readonly PrefsFloat _tumble = new(Key + "Tumble", 0f);
        private readonly PrefsInt _autoBeats = new(Key + "Auto Beats", 0);

        private readonly WorldMidiActions _midi = new();
        private readonly System.Random _random = new();

        private int _seed = 1;
        private int _lastLayout = 1;
        private long _autoStep = long.MinValue;

        /// <summary>The keys of the show console's panel, as ConsoleSettingsPanels takes them.</summary>
        public static (string Group, string[] Keys)[] Live => new[]
        {
            ("配置", new[] { Key + "Layout|並べ方", Key + "Objects|もの" }),
            ("形", new[]
            {
                Key + "Count|数", Key + "Radius|広さ", Key + "Size|大きさ", Key + "Facing|向き"
            }),
            ("動き", new[]
            {
                Key + "Flow|流れ", Key + "Tumble|ころがり", Key + "Auto Beats|拍ごとに並べ方"
            }),
            ("残像", new[] { Key + "Trail|残像", Key + "Trail Step|間隔" }),
            ("パッド（押すたびに）", new[]
            {
                MidiPrefix + "On|オン・オフ", MidiPrefix + "Next|次の並べ方", MidiPrefix + "Shuffle|seed",
                MidiPrefix + "Flip|ひっくり返す"
            }),
            ("光", new[] { Key + "Held Light|持っている間の光", Key + "Drop Light Beats|世界の光へ移る" }),
            ("落とす", new[] { MidiPrefix + "Drop|落とす", MidiPrefix + "Clear Dropped|片付ける", Key + "Drop Gravity|重力" }),
            ("落として戻す", new[]
            {
                Key + "Cycle Beats|周期（拍）", Key + "Cycle Fall Beats|落ちる拍", Key + "Cycle Back Beats|戻るまで（拍）"
            })
        };

        public string SettingsTitle => "World Arrangement";

        /// <summary>What is on, in a few words, for the show console.</summary>
        public string Summary => IsOn
            ? $"{ArrangementSamplers.All[Layout - 1].Name} ・ {ObjectNames[Objects]} ・ {_things.Count}個 ・ seed {_seed}"
            : "オフ";

        private int Layout => _layout.Get() is var value && value > 0 && value <= ArrangementSamplers.All.Length ? value : 0;

        private bool IsOn => Layout > 0;

        public VisualElement CreateSettings(ISettingsUi ui)
        {
            var layouts = new[] { "オフ" }.Concat(ArrangementSamplers.All.Select(sampler => sampler.Name)).ToArray();
            return ui.Column(
                ui.Label(() => Summary),
                ui.Choice(_layout, "並べ方", layouts),
                ui.Choice(_objects, "もの", ObjectNames),
                ui.Slider(_count, "数", 1, MaxCount),
                ui.Slider(_radius, "広さ（m）", 0.2f, 40f),
                ui.Slider(_size, "大きさ（倍）", 0.05f, 3f),
                ui.Choice(_facing, "向き", FacingNames),
                ui.Slider(_flow, "流れ（周／16拍）", -8f, 8f),
                ui.Slider(_tumble, "ころがり（度／拍）", 0f, 90f),
                ui.Slider(_trail, "残像（個）", 0, MaxTrail),
                ui.Choice(_trailStep, "残像の間隔", TrailStepNames),
                ui.Choice(_autoBeats, "拍ごとに並べ方を変える", AutoBeatNames),
                ui.Section("パッド（押すたびに）"),
                ui.Row(
                    ui.Button("オン・オフ", Toggle, MidiPrefix + "On", "Arrangement On / Off"),
                    ui.Button("次の並べ方", NextLayout, MidiPrefix + "Next", "Arrangement Next Layout"),
                    ui.Button("seed", Shuffle, MidiPrefix + "Shuffle", "Arrangement Seed"),
                    ui.Button("ひっくり返す", Flip, MidiPrefix + "Flip", "Arrangement Flip")),
                ui.Section("光（持っている間はカメラの左上からの光、落とすと世界の光へ移る）"),
                ui.Slider(_heldLight, "持っている間の光", 0f, 2f),
                ui.Slider(_lightBeats, "世界の光へ移る（拍）", 0f, 8f),
                ui.Section("落とす（世界の物になって落ち、見えなくなると消える。地面に刺さった物はその場で消える）"),
                ui.Row(
                    ui.Button("落とす", Drop, MidiPrefix + "Drop", "Arrangement Drop"),
                    ui.Button("片付ける", ClearDropped, MidiPrefix + "Clear Dropped", "Arrangement Clear Dropped")),
                ui.Slider(_gravity, "重力（m/s²）", 1f, 40f),
                ui.Section("落として戻す（周期ごとに、終わりの数拍で落とし、少し後に元の並べ方が小さいところから戻る。0でオフ）"),
                ui.Slider(_cycleBeats, "周期（拍、0でオフ）", 0, MaxCycleBeats),
                ui.Slider(_cycleFallBeats, "落ちる拍（周期の終わりの何拍）", 1, MaxCycleBeats),
                ui.Slider(_cycleBackBeats, "戻るまで（落ち始めから何拍）", 1, MaxCycleBeats));
        }

        private void NextLayout() => _layout.Set(Layout % ArrangementSamplers.All.Length + 1);

        // Off, or back to the last way of placing them.
        private void Toggle()
        {
            if (IsOn)
            {
                _lastLayout = Layout;
                _layout.Set(0);
            }
            else
            {
                _layout.Set(Mathf.Clamp(_lastLayout, 1, ArrangementSamplers.All.Length));
            }
        }

        // Another mix of things, colors and tumbles (and another scatter).
        private void Shuffle() => _seed = _random.Next(1, int.MaxValue);

        // Another way of placing them, not off and not the same.
        private void RandomLayout()
        {
            var count = ArrangementSamplers.All.Length;
            if (count < 2) return;

            var index = _random.Next(count - 1) + 1;
            _layout.Set(index >= Layout ? index + 1 : index);
        }

        // On every N-th beat (counted from beat 0, so it lands on the grid), another way of placing them.
        private void UpdateAuto(double beat)
        {
            var beats = AutoBeats[Mathf.Clamp(_autoBeats.Get(), 0, AutoBeats.Length - 1)];
            if (beats <= 0 || !IsOn)
            {
                _autoStep = long.MinValue;
                return;
            }

            var step = (long)Math.Floor(beat / beats);
            if (_autoStep != long.MinValue && step != _autoStep) RandomLayout();
            _autoStep = step;
        }

        private void RegisterMidi()
        {
            _midi.Add(MidiPrefix + "On", Toggle);
            _midi.Add(MidiPrefix + "Next", NextLayout);
            _midi.Add(MidiPrefix + "Shuffle", Shuffle);
            _midi.Add(MidiPrefix + "Flip", Flip);
            _midi.Add(MidiPrefix + "Drop", Drop);
            _midi.Add(MidiPrefix + "Clear Dropped", ClearDropped);
        }

        private void UnregisterMidi() => _midi.Clear();
    }
}
