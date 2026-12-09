using Krab.Common.Midi.Views;
using RosettaUI;
using RosettaUI.UIToolkit;
using UnityEngine;
using UnityEngine.UIElements;
using UnitySimpleContainer;

namespace Krab.Common.Views.Rosetta
{
    /// <summary>
    /// Draws Common's <see cref="UiBuilder"/> with RosettaUI: the RosettaSettingsWindow prefab puts it beside the
    /// UiBuilder, on a UIDocument with RosettaUI's panel settings. As a RosettaUI root it also gives undo / redo and
    /// keeps keys and clicks on the UI from reaching the scene. The MIDI buttons come from an
    /// <see cref="IMidiBindingUi"/> in the scene, if any.
    /// </summary>
    public sealed class RosettaSettingsWindow : RosettaUIRootUIToolkit, ISettingsUiProvider
    {
        [SerializeField] private float _width = 480f;
        [SerializeField] private Vector2 _position = new(12f, 12f);
        [SerializeField, Range(0.2f, 1f)] private float _maxHeight = 0.95f;

        private IMidiBindingUi _midi;

        [Inject]
        public void Construct([Nullable] IMidiBindingUi midi)
        {
            _midi = midi;
        }

        public ISettingsUi CreateUi() => new RosettaSettingsUi(_midi);

        public VisualElement CreateWindow(VisualElement root, string title, VisualElement body)
        {
            var scroll = UI.ScrollViewVertical(null, new HostedElement(body));
            var window = UI.Window(title, scroll);
            window.Closable = false;
            window.Position = _position;
            Build(window);

            var view = RosettaUI.UIToolkit.Builder.UIToolkitBuilder.Instance.GetUIObj(window);
            view.style.width = _width;
            view.style.maxHeight = Length.Percent(_maxHeight * 100f);
            return view;
        }
    }
}
