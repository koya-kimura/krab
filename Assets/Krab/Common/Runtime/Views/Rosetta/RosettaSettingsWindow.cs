using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Midi.Views;
using RosettaUI;
using RosettaUI.UIToolkit;
using RosettaUI.UIToolkit.Builder;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Views.Rosetta
{
    /// <summary>
    /// Draws Common's <see cref="UiBuilder"/> as a plain RosettaUI window: a tab per heading, a fold per category, and
    /// for each target a button that opens its settings in a window of their own. The RosettaSettingsWindow prefab
    /// puts it beside the UiBuilder, on a UIDocument with RosettaUI's panel settings. As a RosettaUI root it also gives
    /// undo / redo and keeps keys and clicks on the UI from reaching the scene. The MIDI buttons come from an
    /// <see cref="IMidiBindingUi"/> in the scene, if any.
    /// </summary>
    public sealed class RosettaSettingsWindow : RosettaUIRootUIToolkit, ISettingsUiProvider
    {
        [SerializeField] private float _width = 360f;

        private IMidiBindingUi _midi;

        [Inject]
        public void Construct([Nullable] IMidiBindingUi midi)
        {
            _midi = midi;
        }

        public VisualElement CreateWindow(VisualElement root, string title, IReadOnlyList<SettingsNode> headings,
            Action save)
        {
            var ui = new RosettaSettingsUi(_midi);
            var tabs = headings.Select(heading =>
                (heading.Name, (Element)UI.Page(heading.Children.Select(node => CreateNode(ui, node)))));
            var window = UI.Window(title, UI.Tabs(tabs).SetWidth(_width), UI.Button("Save", save)).SetClosable(false);
            Build(window);
            return UIToolkitBuilder.Instance.GetUIObj(window);
        }

        // A target's settings are built the first time its window opens.
        private static Element CreateNode(ISettingsUi ui, SettingsNode node) => node.IsTarget
            ? UI.WindowLauncher(node.Name,
                UI.Window(node.Name, UI.Page(UI.Lazy(() => new HostedElement(node.Create(ui))))))
            : UI.Fold(node.Name, node.Children.Select(child => CreateNode(ui, child)));
    }
}
