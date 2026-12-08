using System.Linq;
using Krab.Console.Core.Layout;
using Krab.Console.Unity.Dock;
using UnityEngine;

namespace Krab.Console.Unity
{
    // Layout: presets, the saved arrangement per key, and the automatic arrangement when there is neither.
    public sealed partial class ConsoleRoot
    {
        private const string LayoutPrefsPrefix = "Krab.Console.Layout.";
        private const int AutoColumnCount = 3;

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
