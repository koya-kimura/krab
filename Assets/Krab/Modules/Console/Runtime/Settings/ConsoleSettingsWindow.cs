using Krab.Common.Views;
using Krab.Console.Midi;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Settings
{
    /// <summary>
    /// Draws Common's <see cref="UiBuilder"/> with console controls in a <see cref="FloatingWindow"/>. Used by the
    /// SettingsWindow prefab; a <see cref="ConsoleMidi"/>, if given, lets faders and pads be learned onto the MPD218.
    /// </summary>
    public sealed class ConsoleSettingsWindow : MonoBehaviour, ISettingsUiProvider
    {
        [SerializeField] private ConsoleMidi _midi;
        [SerializeField] private float _width = 380f;
        [SerializeField] private Vector2 _position = new(12f, 12f);

        public ISettingsUi CreateUi() => new ConsoleSettingsUi(_midi);

        public VisualElement CreateWindow(VisualElement root, string title, VisualElement body)
        {
            var window = new FloatingWindow(title, false);
            window.style.width = _width;
            window.MoveTo(_position);
            window.SetBody(body);
            return window;
        }
    }
}
