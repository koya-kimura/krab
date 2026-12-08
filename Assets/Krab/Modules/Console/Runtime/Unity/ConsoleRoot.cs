using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Console.Core.Layout;
using Krab.Console.Unity.Controls;
using Krab.Console.Unity.Dock;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    /// <summary>
    /// Builds the console screen (title bar, dock, status bar) on a UIDocument and gathers panels and bar items.
    /// Panels come from MonoBehaviours in the scene that implement IConsolePanel / IConsoleBarItem, and from Register.
    /// The layout is restored from PlayerPrefs, else the first preset, else an automatic arrangement.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class ConsoleRoot : MonoBehaviour
    {
        private const string ThemeResourcePath = "KrabConsole/ConsoleTheme";
        private const string LayoutPrefsPrefix = "Krab.Console.Layout.";
        private const int AutoColumnCount = 3;

        [SerializeField] private string _title = "krab";
        [SerializeField] private string _subtitle;
        [SerializeField, Tooltip("Saved layouts are kept per key; use one key per scene or show.")]
        private string _layoutKey = "Default";
        [SerializeField, Tooltip("Optional. Loaded from Resources when empty.")]
        private StyleSheet _styleSheet;
        [SerializeField] private List<ConsoleLayoutPreset> _presets = new();
        [SerializeField] private bool _findPanelsInScene = true;
        [SerializeField, Tooltip("Adds a 'log' panel showing Log.")]
        private bool _logPanel = true;
        [SerializeField, Tooltip("Also writes Unity's Debug.Log messages to Log.")]
        private bool _mirrorUnityLog = true;

        private readonly List<IConsolePanel> _panels = new();
        private readonly Dictionary<string, PanelView> _views = new();
        private readonly List<IConsoleBarItem> _barItems = new();
        private readonly Dictionary<ConsoleBarSlot, VisualElement> _slots = new();
        private UIDocument _document;
        private VisualElement _overlay;
        private DockView _dock;
        private SegmentedControl _presetControl;
        private Button _viewButton;
        private string _activePreset;
        private bool _started;

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            RegisterLogPanel();
        }

        private void Start()
        {
            if (_findPanelsInScene) FindInScene();
            _started = true;
            Build();
        }

        private void OnEnable()
        {
            FollowUnityLog(true);
            // UIDocument recreates its tree when re-enabled.
            if (_started) Build();
        }

        private void OnDisable()
        {
            FollowUnityLog(false);
            SaveLayout();
        }

        /// <summary>Raised after the layout changed by the user or by a preset.</summary>
        public event Action LayoutChanged;

        public IReadOnlyList<IConsolePanel> Panels => _panels;
        public IReadOnlyList<ConsoleLayoutPreset> Presets => _presets;
        public DockLayout Layout => _dock?.Layout;

        /// <summary>True while a text field has focus, so keyboard shortcuts can stay quiet.</summary>
        public bool IsTyping =>
            _document && _document.rootVisualElement?.focusController?.focusedElement is VisualElement focused &&
            (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);

        /// <summary>Adds a panel. Registered after the screen is built, it is shown right away.</summary>
        public void Register(IConsolePanel panel)
        {
            if (panel == null) throw new ArgumentNullException(nameof(panel));
            if (_panels.Any(existing => existing.Id == panel.Id))
            {
                Debug.LogWarning($"{nameof(ConsoleRoot)}: panel id '{panel.Id}' is already registered.", this);
                return;
            }

            _panels.Add(panel);
            if (_dock == null) return;

            var added = _dock.Layout.Add(panel.Id);
            _dock.Rebuild();
            if (added) OnLayoutEdited(null);
        }

        public void Register(IConsoleBarItem item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));

            _barItems.Add(item);
            if (_dock != null) AddBarItem(item);
        }

        public void ApplyPreset(string presetName)
        {
            var preset = _presets.FirstOrDefault(candidate => candidate.Name == presetName);
            if (preset == null || !DockLayoutText.TryParse(preset.Layout, out var layout))
            {
                Debug.LogWarning($"{nameof(ConsoleRoot)}: preset '{presetName}' is missing or malformed.", this);
                return;
            }

            SetLayout(layout, preset.Name);
        }

        public void ShowPanel(string id)
        {
            if (_dock == null || _panels.All(panel => panel.Id != id)) return;

            if (!_dock.Layout.Add(id)) return;

            // The layout is changed in place, so the dock is built again here.
            _dock.Rebuild();
            OnLayoutEdited(null);
        }

        public void HidePanel(string id)
        {
            if (_dock == null || !_dock.Layout.Remove(id)) return;

            _dock.Rebuild();
            OnLayoutEdited(null);
        }

        /// <summary>Back to the first preset, or the automatic arrangement when there is none.</summary>
        public void ResetLayout()
        {
            if (_presets.Count > 0) ApplyPreset(_presets[0].Name);
            else SetLayout(CreateAutoLayout(), null);
        }

        private void FindInScene()
        {
            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            foreach (var panel in behaviours.OfType<IConsolePanel>())
            {
                if (_panels.All(existing => existing.Id != panel.Id)) _panels.Add(panel);
            }

            foreach (var item in behaviours.OfType<IConsoleBarItem>())
            {
                if (!_barItems.Contains(item)) _barItems.Add(item);
            }
        }

        private void Build()
        {
            if (_document == null) return;

            var root = _document.rootVisualElement;
            root.Clear();
            var sheet = _styleSheet ? _styleSheet : Resources.Load<StyleSheet>(ThemeResourcePath);
            if (sheet) root.styleSheets.Add(sheet);
            else Debug.LogError($"{nameof(ConsoleRoot)}: theme '{ThemeResourcePath}' was not found.", this);

            var shell = new VisualElement();
            shell.AddToClassList("kc-root");
            root.Add(shell);
            _slots.Clear();
            _views.Clear();

            shell.Add(CreateTitleBar());
            _dock = new DockView(ResolveView);
            _dock.LayoutChanged += () => OnLayoutEdited(null);
            shell.Add(_dock);
            shell.Add(CreateStatusBar());

            _overlay = new VisualElement { pickingMode = PickingMode.Ignore };
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = _overlay.style.top = _overlay.style.right = _overlay.style.bottom = 0;
            shell.Add(_overlay);
            _dock.Overlay = _overlay;
            shell.RegisterCallback<PointerDownEvent>(OnShellPointerDown, TrickleDown.TrickleDown);

            foreach (var item in _barItems) AddBarItem(item);

            var (layout, preset) = LoadInitialLayout();
            SetLayout(layout, preset, false);
        }

        private VisualElement CreateTitleBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("kc-titlebar");

            var brand = ConsoleUi.Row(
                ConsoleUi.Label("◆", "kc-brand__mark"),
                ConsoleUi.Label(_title, "kc-brand__name"),
                ConsoleUi.Label(_subtitle ?? string.Empty, "kc-brand__sub"));
            brand.AddToClassList("kc-brand");

            var left = CreateSlot(ConsoleBarSlot.TitleLeft, "kc-bar-slot--left");
            left.Add(brand);
            bar.Add(left);
            bar.Add(CreateSlot(ConsoleBarSlot.TitleCenter, "kc-bar-slot--center"));
            var right = CreateSlot(ConsoleBarSlot.TitleRight, "kc-bar-slot--right");
            bar.Add(right);

            if (_presets.Count > 0)
            {
                _presetControl = new SegmentedControl(_presets.Select(preset => (preset.Name, preset.Name)));
                _presetControl.ValueChanged += ApplyPreset;
                right.Add(_presetControl);
            }

            _viewButton = ConsoleUi.Button("View ▾", ToggleViewMenu);
            right.Add(_viewButton);
            return bar;
        }

        private VisualElement CreateStatusBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("kc-statusbar");
            bar.Add(CreateSlot(ConsoleBarSlot.StatusLeft, "kc-bar-slot--left"));
            bar.Add(CreateSlot(ConsoleBarSlot.StatusCenter, "kc-bar-slot--center"));
            bar.Add(CreateSlot(ConsoleBarSlot.StatusRight, "kc-bar-slot--right"));
            return bar;
        }

        private VisualElement CreateSlot(ConsoleBarSlot slot, string modifier)
        {
            var element = new VisualElement();
            element.AddToClassList("kc-bar-slot");
            element.AddToClassList(modifier);
            _slots[slot] = element;
            return element;
        }

        private void AddBarItem(IConsoleBarItem item)
        {
            var element = item.CreateElement();
            if (element == null || !_slots.TryGetValue(item.Slot, out var slot)) return;

            element.userData = item;
            // Title-right keeps the preset switch and View button last.
            var fixedTail = item.Slot == ConsoleBarSlot.TitleRight ? (_presetControl != null ? 2 : 1) : 0;
            var index = 0;
            while (index < slot.childCount - fixedTail &&
                   (slot[index].userData is not IConsoleBarItem other || other.Order <= item.Order)) index++;
            slot.Insert(index, element);
        }

        private PanelView ResolveView(string id)
        {
            if (_views.TryGetValue(id, out var view)) return view;

            var panel = _panels.FirstOrDefault(candidate => candidate.Id == id);
            if (panel == null) return null;

            view = new PanelView(panel);
            _views.Add(id, view);
            return view;
        }

        private (DockLayout Layout, string Preset) LoadInitialLayout()
        {
            var saved = PlayerPrefs.GetString(LayoutPrefsPrefix + _layoutKey, null);
            if (DockLayoutText.TryParse(saved, out var layout))
            {
                // A saved layout still equal to a preset lights that preset's button.
                var formatted = DockLayoutText.Format(layout);
                var match = _presets.FirstOrDefault(preset =>
                    DockLayoutText.TryParse(preset.Layout, out var presetLayout) && DockLayoutText.Format(presetLayout) == formatted);
                return (layout, match?.Name);
            }

            foreach (var preset in _presets)
            {
                if (DockLayoutText.TryParse(preset.Layout, out layout)) return (layout, preset.Name);

                Debug.LogWarning($"{nameof(ConsoleRoot)}: preset '{preset.Name}' is malformed.", this);
            }

            return (CreateAutoLayout(), null);
        }

        private DockLayout CreateAutoLayout()
        {
            var count = Mathf.Clamp(_panels.Count, 1, AutoColumnCount);
            var columns = Enumerable.Range(0, count).Select(_ => new DockColumn()).ToList();
            for (var index = 0; index < _panels.Count; index++)
            {
                columns[index % count].Panels.Add(new DockPanel(_panels[index].Id));
            }

            return new DockLayout(columns);
        }

        private void SetLayout(DockLayout layout, string preset, bool notify = true)
        {
            _dock.Layout = layout;
            _activePreset = preset;
            _presetControl?.SetValueWithoutNotify(preset);
            if (notify) OnLayoutEdited(preset);
        }

        private void OnLayoutEdited(string preset)
        {
            _activePreset = preset;
            _presetControl?.SetValueWithoutNotify(preset);
            SaveLayout();
            CloseViewMenu();
            LayoutChanged?.Invoke();
        }

        private void SaveLayout()
        {
            if (_dock == null) return;

            PlayerPrefs.SetString(LayoutPrefsPrefix + _layoutKey, DockLayoutText.Format(_dock.Layout));
        }
    }
}
