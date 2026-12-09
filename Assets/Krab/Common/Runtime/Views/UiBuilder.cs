using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PrefsGUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Views
{
    /// <summary>
    /// The settings window: every <see cref="ISettingsTarget"/> injected by the scene container (active ones), one fold each, under headings from
    /// <see cref="SettingsCategoryAttribute"/>. The controls come from an <see cref="ISettingsUiProvider"/> on the same
    /// GameObject. The toggle key hides it (not while typing); Save (and the save key) saves Prefs and every
    /// <see cref="IUiSaveTarget"/> injected.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UiBuilder : MonoBehaviour
    {
        private const string OtherCategory = "Other";

        [SerializeField] private string _title = "Settings";
        [SerializeField] private InputAction _prefsSaveAction;
        [SerializeField] private InputAction _toggleUIAction;
        [SerializeField] private bool _visible = true;

        private UIDocument _document;
        private ISettingsUiProvider _provider;
        private IEnumerable<ISettingsTarget> _injectedTargets;
        private IEnumerable<IUiSaveTarget> _saveTargets;
        private List<ISettingsTarget> _targets;
        private VisualElement _window;
        private bool _started;

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            _provider = GetComponent<ISettingsUiProvider>();
            if (_provider == null) Debug.LogError($"{nameof(UiBuilder)}: no {nameof(ISettingsUiProvider)} on {name}.", this);
        }

        private void Start()
        {
            if (_injectedTargets == null)
                Debug.LogError($"{nameof(UiBuilder)}: nothing injected; put a SceneContainer in the scene.", this);

            _targets = SceneTargets.Active(_injectedTargets).ToList();
            _started = true;
            Build();
        }

        private void Update()
        {
            // The toggle key is a plain letter; typing it into a text field must not close the UI.
            if (_toggleUIAction.WasPressedThisFrame() && !IsTyping) SetVisible(!_visible);
            if (_prefsSaveAction.WasPressedThisFrame()) SaveAll();
        }

        private void OnEnable()
        {
            _toggleUIAction.Enable();
            _prefsSaveAction.Enable();
            // UIDocument recreates its tree when re-enabled.
            if (_started) Build();
        }

        private void OnDisable()
        {
            _toggleUIAction.Disable();
            _prefsSaveAction.Disable();
        }

        [Inject]
        public void Construct(IEnumerable<ISettingsTarget> targets, IEnumerable<IUiSaveTarget> saveTargets)
        {
            _injectedTargets = targets;
            _saveTargets = saveTargets;
        }

        private bool IsTyping =>
            _document && _document.rootVisualElement?.focusController?.focusedElement is VisualElement focused &&
            (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null || IsNumberField(focused));

        // Number fields (FloatField, IntegerField) are typed into like text.
        private static bool IsNumberField(VisualElement focused) =>
            focused is FloatField || focused is IntegerField ||
            focused.GetFirstAncestorOfType<FloatField>() != null || focused.GetFirstAncestorOfType<IntegerField>() != null;

        private void SetVisible(bool visible)
        {
            _visible = visible;
            // The whole document, so windows opened from the settings (ISettingsUi.Window) hide with it.
            if (_document && _document.rootVisualElement != null)
                _document.rootVisualElement.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void SaveAll()
        {
            Prefs.Save();
            foreach (var target in SceneTargets.Active(_saveTargets))
                target.Save();
        }

        private void Build()
        {
            if (_provider == null || !_document) return;

            var root = _document.rootVisualElement;
            root.Clear();
            var ui = _provider.CreateUi();
            var entries = _targets.Select(target => new Entry(target)).ToList();
            var headings = entries.GroupBy(entry => entry.Path[0])
                .OrderBy(group => group.Min(entry => entry.Order))
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .SelectMany(group => CreateCategory(ui, group.ToList(), 1).Prepend(ui.Section(group.Key)));
            var body = ui.Column(headings.Append(ui.Button("Save", SaveAll)).ToArray());
            _window = _provider.CreateWindow(root, _title, body);
            root.Add(_window);
            SetVisible(_visible);
        }

        // Targets at this depth and nested categories, in order; a category uses its lowest order.
        private static IEnumerable<VisualElement> CreateCategory(ISettingsUi ui, List<Entry> entries, int depth)
        {
            var items = entries.Where(entry => entry.Path.Length == depth)
                .Select(entry => (entry.Order, Name: entry.Title, Create: (Func<VisualElement>)(() =>
                    ui.Fold(entry.Title, entry.Target.CreateSettings(ui)))))
                .Concat(entries.Where(entry => entry.Path.Length > depth)
                    .GroupBy(entry => entry.Path[depth])
                    .Select(group => (group.Min(entry => entry.Order), Name: group.Key,
                        Create: (Func<VisualElement>)(() =>
                            ui.Fold(group.Key, CreateCategory(ui, group.ToList(), depth + 1).ToArray())))));
            return items.OrderBy(item => item.Item1)
                .ThenBy(item => item.Name, StringComparer.Ordinal)
                .Select(item => item.Create()).ToList();
        }

        private sealed class Entry
        {
            public ISettingsTarget Target { get; }
            public string[] Path { get; }
            public string Title { get; }
            public int Order { get; }

            public Entry(ISettingsTarget target)
            {
                Target = target;
                var attribute = target.GetType().GetCustomAttribute<SettingsCategoryAttribute>(true);
                Path = (attribute?.Path ?? string.Empty).Split('/')
                    .Select(segment => segment.Trim()).Where(segment => segment.Length > 0).ToArray();
                if (Path.Length == 0) Path = new[] { OtherCategory };
                Title = string.IsNullOrWhiteSpace(target.SettingsTitle) ? target.GetType().Name : target.SettingsTitle;
                Order = attribute?.Order ?? 0;
            }
        }
    }
}
