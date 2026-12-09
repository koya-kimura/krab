using System;
using System.Collections.Generic;
using System.Linq;
using Krab.Common.Views;
using Krab.Console.Midi;
using Krab.Console.Unity.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Settings
{
    /// <summary>
    /// Draws Common's <see cref="UiBuilder"/> with console controls in a <see cref="FloatingWindow"/>: a section per
    /// heading, a fold per category and target, Save at the end. Used by the SettingsWindow prefab; a
    /// <see cref="ConsoleMidi"/> on the same GameObject, if any, lets faders and pads be learned onto the MPD218.
    /// </summary>
    public sealed class ConsoleSettingsWindow : MonoBehaviour, ISettingsUiProvider
    {
        [SerializeField] private float _width = 380f;
        [SerializeField] private Vector2 _position = new(12f, 12f);

        private ConsoleMidi _midi;

        private void Awake()
        {
            _midi = GetComponent<ConsoleMidi>();
        }

        public VisualElement CreateWindow(VisualElement root, string title, IReadOnlyList<SettingsNode> headings,
            Action save)
        {
            var ui = new ConsoleSettingsUi(_midi);
            var sections = headings.SelectMany(heading =>
                heading.Children.Select(node => CreateNode(ui, node)).Prepend(ui.Section(heading.Name)));
            var body = ui.Column(sections.Append(ui.Button("Save", save)).ToArray());

            var window = new FloatingWindow(title, false);
            window.style.width = _width;
            window.MoveTo(_position);
            window.SetBody(body);
            return window;
        }

        private static VisualElement CreateNode(ISettingsUi ui, SettingsNode node) => node.IsTarget
            ? ui.Fold(node.Name, node.Create(ui))
            : ui.Fold(node.Name, node.Children.Select(child => CreateNode(ui, child)).ToArray());
    }
}
