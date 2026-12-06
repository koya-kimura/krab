using System;
using UnityEngine;

namespace Krab.Console.Unity
{
    /// <summary>A named layout in DockLayoutText form, e.g. <c>1.7;program:3,worlds:1.3|1;camera,mpd:2</c>.</summary>
    [Serializable]
    public sealed class ConsoleLayoutPreset
    {
        [SerializeField] private string _name;
        [SerializeField, TextArea] private string _layout;

        public ConsoleLayoutPreset(string name, string layout)
        {
            _name = name;
            _layout = layout;
        }

        public string Name => _name;
        public string Layout => _layout;
    }
}
