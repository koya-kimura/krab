using System.Collections.Generic;
using System.Linq;
using Krab.Console.Core.Parameters;
using Krab.Console.Unity;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Samples
{
    public sealed partial class ConsoleSample
    {
        private static readonly WorldInfo[] Worlds =
        {
            new("街", "Skyline", ConsolePalette.Foreground, new Color(0.78f, 0.77f, 0.74f), 0, 8),
            new("銭湯", "Sento", ConsolePalette.Orange, new Color(0.23f, 0.14f, 0.09f), 8, 15),
            new("海", "Sento / 湯船の中", ConsolePalette.Cyan, new Color(0.04f, 0.18f, 0.28f), 15, 22),
            new("森", "Arbor", ConsolePalette.Green, new Color(0.06f, 0.1f, 0.07f), 22, 30),
        };

        private static readonly string[] Shots = { "Walk", "Low", "Truck", "Canopy", "Orbit" };

        private static readonly (string Name, Color Color)[] Ids =
        {
            ("人", ConsolePalette.Blue), ("木", ConsolePalette.Green), ("建物", ConsolePalette.Foreground),
            ("車", ConsolePalette.Yellow), ("湯船", ConsolePalette.Orange), ("魚", ConsolePalette.Cyan),
            ("空", ConsolePalette.Purple), ("地面", ConsolePalette.Dim),
        };

        private static readonly Color[] Fills =
        {
            ConsolePalette.Accent, ConsolePalette.Orange, ConsolePalette.Cyan, ConsolePalette.Green,
            ConsolePalette.Purple, ConsolePalette.Red, Color.white, Color.black,
        };

        private static readonly Dictionary<string, int> BankFirstNote = new() { ["A"] = 36, ["B"] = 52, ["C"] = 68 };

        private readonly List<SelectCard> _worldCards = new();
        private readonly List<SelectCard> _shotCards = new();
        private readonly List<ToggleChip> _idChips = new();
        private ConsoleParameter _zoom;
        private ConsoleParameter _fNumber;
        private ConsoleParameter _blendSeconds;
        private ConsoleParameter _handheld;
        private ConsoleParameter _fill;
        private ConsoleParameter _feather;
        private ConsoleParameter _master;
        private ConsoleParameter _joinBeats;
        private TexturePreview _previewPanel;
        private Label _worldLabel;
        private Label _shotLabel;
        private Label _matteLabel;
        private Label _bpmLabel;
        private Label _timerLabel;
        private Button _timerButton;
        private Button _blackoutButton;
        private BeatIndicator _beats;
        private LogView _log;
        private PadGrid _pads;
        private SegmentedControl _matteControl;
        private SwatchRow _swatches;
        private StatusItem _worldStatus;
        private StatusItem _fpsStatus;
        private string _joinMode = "歩いて移る";
        private bool _cameraCuts;
        private string _bank = "A";
        private float _lastParameterLog;
        private ConsoleParameter _lastLoggedParameter;

        private void CreateParameters()
        {
            _zoom = new ConsoleParameter("zoom", "Zoom", 0.44, 2.3, 1, ParameterCurve.Exponential, value => $"×{value:0.00}");
            _fNumber = new ConsoleParameter("f", "F値", 1, 22, 2.5, ParameterCurve.Exponential, value => $"f/{value:0.0}");
            _blendSeconds = new ConsoleParameter("blend", "Blend", 0, 8, 2, format: value => $"{value:0.0}s");
            _handheld = new ConsoleParameter("hand", "手持ち", 0, 1, 0.1);
            _fill = new ConsoleParameter("fill", "Fill", 0, 1, 0.7, format: value => $"{value * 100:0}%");
            _feather = new ConsoleParameter("feather", "Feather", 0, 32, 6, format: value => $"{value:0}px");
            _master = new ConsoleParameter("master", "Master", 0, 1, 1, format: value => $"{value * 100:0}%");
            _joinBeats = new ConsoleParameter("join", "移り変わり", 0, 16, 8, format: value => $"{value:0} beats");
            foreach (var parameter in new[] { _zoom, _fNumber, _blendSeconds, _handheld, _fill, _feather, _master })
            {
                parameter.Changed += OnParameterChanged;
            }
        }

        private void RegisterPanels()
        {
            _console.Register(new ConsolePanel("program", "Program", CreateProgram, "▣", false));
            _console.Register(new ConsolePanel("worlds", "World / Chapters", CreateWorlds, "◎"));
            _console.Register(new ConsolePanel("camera", "Camera", CreateCamera, "◉"));
            _console.Register(new ConsolePanel("cutout", "Cutout / Matte", CreateCutout, "◧"));
            _console.Register(new ConsolePanel("mpd", "MPD218", CreateMpd, "▦"));
            _console.Register(new ConsolePanel("layers", "Layers", CreateLayers, "≡"));
            _console.Register(new ConsolePanel("master", "Master", CreateMaster, "◆", false));
            _console.Register(new ConsolePanel("log", "MIDI / Log", CreateLog, "›_"));
        }

        private void RegisterBarItems()
        {
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.TitleCenter, () => ConsoleUi.Row(
                ConsoleUi.IconButton("−", () => SetBpm(Mathf.Round(_bpm) - 1), "BPM −1"),
                ConsoleUi.Readout(out _bpmLabel, "BPM"),
                ConsoleUi.IconButton("+", () => SetBpm(Mathf.Round(_bpm) + 1), "BPM +1"),
                ConsoleUi.Button("TAP", Tap))));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.TitleCenter, () => _beats = new BeatIndicator(), 1));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.TitleCenter, CreateTimer, 2));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusLeft,
                () => new StatusItem("Console Sample", accent: true)));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusLeft, () => new StatusItem("MPD218", StatusState.Ok), 1));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusLeft,
                () => new StatusItem("Syphon: Krab Out", StatusState.Ok), 2));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusLeft, () => _worldStatus = new StatusItem("World: 街"), 3));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusRight,
                () => new StatusItem("1–4 world · T tap · B blackout · Space cut")));
            _console.Register(new ConsoleBarItem(ConsoleBarSlot.StatusRight, () => _fpsStatus = new StatusItem("— fps"), 1));
        }

        private VisualElement CreateTimer()
        {
            _timerLabel = ConsoleUi.Label("30:00", "kc-readout");
            _timerLabel.style.color = ConsolePalette.Teal;
            _timerButton = ConsoleUi.IconButton("▶", ToggleTimer, "Start / Pause");
            SetBpm(_bpm);
            return ConsoleUi.Row(ConsoleUi.Label("SHOW", "kc-caps"), _timerLabel, _timerButton);
        }

        private VisualElement CreateProgram()
        {
            _previewPanel = new TexturePreview("PGM", $"{_programResolution.x}×{_programResolution.y} · Syphon")
            {
                Texture = _programTexture,
            };
            _worldLabel = ConsoleUi.Label(Worlds[_world].Name);
            _shotLabel = ConsoleUi.Label(Shots[_shot]);
            _matteLabel = ConsoleUi.Label("Cutout");
            var meta = ConsoleUi.Row(
                MetaKey("world"), _worldLabel, MetaKey("shot"), _shotLabel, MetaKey("matte"), _matteLabel);
            _worldLabel.style.marginRight = _shotLabel.style.marginRight = 16;
            meta.style.marginTop = 6;
            var column = new VisualElement();
            column.Add(_previewPanel);
            column.Add(meta);
            return column;
        }

        private static Label MetaKey(string text)
        {
            var label = ConsoleUi.Label(text, "kc-dim");
            label.style.marginRight = 6;
            return label;
        }

        private VisualElement CreateWorlds()
        {
            _worldCards.Clear();
            for (var index = 0; index < Worlds.Length; index++)
            {
                var world = Worlds[index];
                var card = new SelectCard(world.Name, world.Accent, $"{index + 1:00} · {world.FromMinute}–{world.ToMinute}min", world.Sub);
                var captured = index;
                card.Clicked += _ => SetWorld(captured, "ui");
                _worldCards.Add(card);
            }

            SetWorld(_world, "init");
            var join = new SegmentedControl(new[] { ("歩いて移る", "歩いて移る"), ("カット", "カット"), ("マットで抜く", "マットで抜く") });
            join.ValueChanged += value =>
            {
                _joinMode = value;
                Log("ui", $"つなぎ → {value}");
            };
            var beats = ConsoleUi.Label(_joinBeats.FormattedValue, "kc-value");
            _joinBeats.Changed += (parameter, _) => beats.text = parameter.FormattedValue;
            return ConsoleUi.Stack(
                ConsoleUi.CardGrid(_worldCards.ToArray()),
                ConsoleUi.Field("つなぎ", join),
                ConsoleUi.Field("移り変わり", new Fader(_joinBeats), beats));
        }

        private VisualElement CreateCamera()
        {
            var mode = new SegmentedControl(new[] { ("move", "移る"), ("cut", "カット") }, fullWidth: true);
            mode.ValueChanged += value => _cameraCuts = value == "cut";
            _shotCards.Clear();
            for (var index = 0; index < Shots.Length; index++)
            {
                var card = new SelectCard(Shots[index], ConsolePalette.Blue, $"{index + 5}", compact: true);
                var captured = index;
                card.Clicked += _ => SetShot(captured, _cameraCuts, "ui");
                card.Selected = index == _shot;
                _shotCards.Add(card);
            }

            return ConsoleUi.Stack(
                mode,
                ConsoleUi.CardGrid(_shotCards.ToArray()),
                ConsoleUi.KnobRow(new Knob(_zoom, accent: ConsoleAccent.Blue), new Knob(_fNumber, accent: ConsoleAccent.Blue),
                    new Knob(_blendSeconds, accent: ConsoleAccent.Teal), new Knob(_handheld, accent: ConsoleAccent.Teal)));
        }

        private VisualElement CreateCutout()
        {
            _matteControl = new SegmentedControl(new[] { ("Cutout", "Cutout"), ("SplitMatte", "SplitMatte"), ("Join", "World Join") },
                fullWidth: true);
            _matteControl.ValueChanged += value => SetMatte(value, "ui");
            _swatches = new SwatchRow(Fills);
            _swatches.SelectionChanged += index => Log("ui", $"fill → #{ColorUtility.ToHtmlStringRGB(Fills[index])}");
            _idChips.Clear();
            var chips = ConsoleUi.Wrap();
            for (var index = 0; index < Ids.Length; index++)
            {
                var chip = new ToggleChip(Ids[index].Name, Ids[index].Color, $"#{index}", index == 0);
                chip.ValueChanged += (target, on) => Log("ui", $"ID {Ids[_idChips.IndexOf(target)].Name} {(on ? "on" : "off")}");
                _idChips.Add(chip);
                chips.Add(chip);
            }

            return ConsoleUi.Stack(
                _matteControl,
                ConsoleUi.Field("Fill", _swatches),
                chips,
                ConsoleUi.KnobRow(new Knob(_fill), new Knob(_feather)));
        }

        private VisualElement CreateMpd()
        {
            var bank = new SegmentedControl(new[] { ("A", "Bank A"), ("B", "Bank B"), ("C", "Bank C") });
            bank.ValueChanged += value =>
            {
                _bank = value;
                AssignPads();
            };
            _pads = new PadGrid();
            _pads.PadPressed += index => HitPad(index, "ui");
            AssignPads();

            var knobs = new[] { _zoom, _fNumber, _blendSeconds, _handheld, _fill, _master }
                .Select((parameter, index) => new Knob(parameter, $"K{index + 1} {parameter.Label}"))
                .ToArray();
            foreach (var knob in knobs) knob.AddToClassList("kc-knob--compact");
            return ConsoleUi.Stack(bank, _pads, ConsoleUi.KnobRow(knobs));
        }

        private VisualElement CreateLayers()
        {
            var list = new VisualElement();
            var layers = new[]
            {
                ("Overlay / Logo", ConsolePalette.Purple, 0.0, false),
                ("Matte (Cutout)", ConsolePalette.Accent, 1.0, true),
                ("World Camera", ConsolePalette.Blue, 1.0, true),
                ("Sky / Fog", ConsolePalette.Teal, 0.8, true),
            };
            foreach (var (name, color, opacity, visible) in layers)
            {
                var parameter = new ConsoleParameter(name, name, 0, 1, opacity, format: value => $"{value * 100:0}");
                var row = new VisualElement();
                row.AddToClassList("kc-list-row");
                row.EnableInClassList("kc-list-row--off", !visible);
                var on = visible;
                var eye = ConsoleUi.Button(on ? "●" : "○", null, "kc-button--icon");
                eye.clicked += () =>
                {
                    on = !on;
                    eye.text = on ? "●" : "○";
                    row.EnableInClassList("kc-list-row--off", !on);
                    Log("ui", $"layer {name} {(on ? "on" : "off")}");
                };
                var mark = new VisualElement();
                mark.AddToClassList("kc-chip__mark");
                mark.style.backgroundColor = color;
                mark.style.marginLeft = 8;
                var label = ConsoleUi.Label(name);
                label.style.width = 120;
                var value = ConsoleUi.Label(parameter.FormattedValue, "kc-value");
                parameter.Changed += (changed, _) => value.text = changed.FormattedValue;
                row.Add(eye);
                row.Add(mark);
                row.Add(label);
                row.Add(new Fader(parameter, accent: ConsoleAccent.Dim));
                row.Add(value);
                list.Add(row);
            }

            return list;
        }

        private VisualElement CreateMaster()
        {
            var value = ConsoleUi.Label(_master.FormattedValue, "kc-value");
            _master.Changed += (parameter, _) => value.text = parameter.FormattedValue;
            var fader = ConsoleUi.Stack();
            fader.style.alignItems = Align.Center;
            fader.style.width = 48;
            var vertical = new Fader(_master, true, ConsoleAccent.Red);
            vertical.style.flexGrow = 1;
            fader.Add(vertical);
            fader.Add(value);

            _blackoutButton = ConsoleUi.BigButton("BLACKOUT", () => ToggleBlackout("ui"), "kc-button--danger");
            var buttons = ConsoleUi.Wrap(
                _blackoutButton,
                ConsoleUi.BigButton("WHITE FLASH", () => Log("ui", "white flash")),
                ConsoleUi.BigButton("全消し", Panic, "kc-button--warn"));
            buttons.style.flexGrow = 1;
            buttons.style.alignContent = Align.FlexStart;
            buttons.style.alignItems = Align.FlexStart;
            buttons.style.marginLeft = 12;

            var row = ConsoleUi.Row(fader, buttons);
            row.style.alignItems = Align.Stretch;
            row.style.minHeight = 120;
            return row;
        }

        private VisualElement CreateLog()
        {
            _log = new LogView();
            Log("ui", "Console sample ready — drag panel headers to rearrange");
            return _log;
        }

        private void OnParameterChanged(ConsoleParameter parameter, ParameterSource source)
        {
            if (source == ParameterSource.Code) return;

            // Knobs fire every frame while dragging; log the value only now and then.
            if (Time.unscaledTime - _lastParameterLog < 0.25f && parameter == _lastLoggedParameter) return;

            _lastParameterLog = Time.unscaledTime;
            _lastLoggedParameter = parameter;
            Log(source == ParameterSource.Midi ? "midi" : "ui", $"{parameter.Label} = {parameter.FormattedValue}");
        }

        private void ToggleTimer()
        {
            _timerRunning = !_timerRunning;
            if (_timerButton != null) _timerButton.text = _timerRunning ? "❚❚" : "▶";
        }

        private void SetMatte(string value, string source)
        {
            _matteControl?.SetValueWithoutNotify(value);
            if (_matteLabel != null) _matteLabel.text = value;
            Log(source, $"matte → {value}");
        }

        private void Panic()
        {
            if (!_blackout) ToggleBlackout("ui");
            foreach (var chip in _idChips) chip.SetValueWithoutNotify(false);
            Log("ui", "全消し — blackout, IDs cleared");
        }

        private readonly struct WorldInfo
        {
            public WorldInfo(string name, string sub, Color accent, Color sky, int fromMinute, int toMinute)
            {
                Name = name;
                Sub = sub;
                Accent = accent;
                Sky = sky;
                FromMinute = fromMinute;
                ToMinute = toMinute;
            }

            public string Name { get; }
            public string Sub { get; }
            public Color Accent { get; }
            public Color Sky { get; }
            public int FromMinute { get; }
            public int ToMinute { get; }
        }
    }
}
