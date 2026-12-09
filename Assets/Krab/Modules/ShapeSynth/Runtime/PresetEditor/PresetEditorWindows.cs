using System.Linq;
using RosettaUI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Krab.ShapeSynth.PresetEditor
{
    /// <summary>
    /// Shows the <see cref="ShapeSynthPresetEditor"/> windows (Visual, Values, Gallery, Value Gallery) with RosettaUI,
    /// apart from the scene's settings window: the editor is still written for RosettaUI's wide, floating windows.
    /// The toggle key (D, as the settings window) hides them, not while typing.
    /// </summary>
    [RequireComponent(typeof(RosettaUIRoot))]
    public sealed class PresetEditorWindows : MonoBehaviour
    {
        [SerializeField] private ShapeSynthPresetEditor _editor;
        [SerializeField] private InputAction _toggleUIAction = new("Toggle UI", binding: "<Keyboard>/d");

        private RosettaUIRoot _root;

        private void Start()
        {
            _root = GetComponent<RosettaUIRoot>();
            if (!_editor) _editor = FindAnyObjectByType<ShapeSynthPresetEditor>();
            if (!_editor) return;

            _root.Build(UI.Column(_editor.CreateWindows()
                .Select(window => (Element)UI.WindowLauncher($"Preset Editor - {window.Name}",
                    UI.Window($"Preset Editor - {window.Name}", UI.Page(window.Content))))));
        }

        private void Update()
        {
            if (_toggleUIAction.WasPressedThisFrame() && _root && !_root.WillUseKeyInput()) _root.enabled = !_root.enabled;
        }

        private void OnEnable() => _toggleUIAction.Enable();

        private void OnDisable() => _toggleUIAction.Disable();
    }
}
