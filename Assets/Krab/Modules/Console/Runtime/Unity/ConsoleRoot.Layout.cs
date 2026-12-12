using System.Linq;
using Krab.Console.Core.Layout;
using Krab.Console.Unity.Dock;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity
{
    // Layout: presets, the saved arrangement per key, and the automatic arrangement when there is neither.
    public sealed partial class ConsoleRoot
    {
        private const string LayoutPrefsPrefix = "Krab.Console.Layout.";
        private const int AutoColumnCount = 3;

        private string _basePreset;
        private string _beforeToggle;
        private string _beforeTogglePreset;
        // The preset shown without the title and status bars (a full-screen preview), while it is on.
        private string _barless;

        /// <summary>The preset the layout is now, else null (edited since, or none).</summary>
        public string ActivePreset => _activePreset;

        /// <summary>The preset the layout last came from; kept while it is edited since.</summary>
        public string BasePreset => _basePreset;

        /// <summary>
        /// A preset, or, when it is the one on the screen, the layout from before it (e.g. a full-screen preview on
        /// one key and back). Without bars, the title and status bars are hidden while it is on.
        /// </summary>
        public void TogglePreset(string presetName, bool withoutBars = false)
        {
            if (_dock == null) return;

            if (_activePreset == presetName && DockLayoutText.TryParse(_beforeToggle, out var before))
            {
                _barless = null;
                SetLayout(before, _beforeTogglePreset);
                _beforeToggle = null;
                return;
            }

            _beforeToggle = DockLayoutText.Format(_dock.Layout);
            _beforeTogglePreset = _activePreset;
            _barless = withoutBars ? presetName : null;
            ApplyPreset(presetName);
        }

        // The bars are hidden only while the barless preset is on; any other layout brings them back.
        private void UpdateBars()
        {
            var shown = _barless == null || _activePreset != _barless;
            if (shown) _barless = null;
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (_titleBar != null) _titleBar.style.display = display;
            if (_statusBar != null) _statusBar.style.display = display;
        }

        /// <summary>A preset's layout: as saved from the title bar, else as set in the Inspector.</summary>
        public void ApplyPreset(string presetName)
        {
            var preset = _presets.FirstOrDefault(candidate => candidate.Name == presetName);
            if (preset == null || !TryPresetLayout(preset, out var layout))
            {
                Debug.LogWarning($"{nameof(ConsoleRoot)}: preset '{presetName}' is missing or malformed.", this);
                return;
            }

            SetLayout(layout, preset.Name);
        }

        /// <summary>
        /// Keeps the layout as it is now (panels, where, how large) as the preset it came from (else the first), so
        /// that preset gives it back; written to disk at once (with the settings: they are kept in one file).
        /// </summary>
        public void SaveLayoutToPreset()
        {
            if (_dock == null || _presets.Count == 0) return;

            var name = _presets.Any(preset => preset.Name == _basePreset) ? _basePreset : _presets[0].Name;
            ConsoleStore.SetString(PresetPrefsKey(name), DockLayoutText.Format(_dock.Layout));
            SaveLayout();
            ConsoleStore.Save();
            OnLayoutEdited(name);
            Log.Add("ui", $"layout saved as {name}");
        }

        /// <summary>The preset the layout came from back as set in the Inspector, forgetting a saved one.</summary>
        public void ForgetSavedPreset()
        {
            var name = _basePreset ?? (_presets.Count > 0 ? _presets[0].Name : null);
            if (name == null) return;

            ConsoleStore.Delete(PresetPrefsKey(name));
            ConsoleStore.Save();
            ApplyPreset(name);
        }

        private string PresetPrefsKey(string name) => LayoutPrefsPrefix + _layoutKey + ".Preset." + name;

        private bool TryPresetLayout(ConsoleLayoutPreset preset, out DockLayout layout) =>
            DockLayoutText.TryParse(ConsoleStore.GetString(PresetPrefsKey(preset.Name), null), out layout) ||
            DockLayoutText.TryParse(preset.Layout, out layout);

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

        private (DockLayout Layout, string Preset) LoadInitialLayout()
        {
            var saved = ConsoleStore.GetString(LayoutPrefsPrefix + _layoutKey, null);
            if (DockLayoutText.TryParse(saved, out var layout))
            {
                // A saved layout still equal to a preset lights that preset's button.
                var formatted = DockLayoutText.Format(layout);
                var match = _presets.FirstOrDefault(preset =>
                    TryPresetLayout(preset, out var presetLayout) && DockLayoutText.Format(presetLayout) == formatted);
                return (layout, match?.Name);
            }

            foreach (var preset in _presets)
            {
                if (TryPresetLayout(preset, out layout)) return (layout, preset.Name);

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
            if (preset != null) _basePreset = preset;
            _presetControl?.SetValueWithoutNotify(preset);
            UpdateBars();
            if (notify) OnLayoutEdited(preset);
        }

        private void OnLayoutEdited(string preset)
        {
            _activePreset = preset;
            if (preset != null) _basePreset = preset;
            _presetControl?.SetValueWithoutNotify(preset);
            UpdateBars();
            SaveLayout();
            CloseViewMenu();
            LayoutChanged?.Invoke();
        }

        private void SaveLayout()
        {
            if (_dock == null) return;

            ConsoleStore.SetString(LayoutPrefsPrefix + _layoutKey, DockLayoutText.Format(_dock.Layout));
        }
    }
}
