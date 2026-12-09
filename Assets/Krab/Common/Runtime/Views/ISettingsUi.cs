using System;
using System.Collections.Generic;
using PrefsGUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Common.Views
{
    /// <summary>
    /// Builds the controls of a settings view. Controls for PrefsGUI settings and for get / set pairs follow their value
    /// while shown, so changes from MIDI or code appear. midiId names the OneShot a component registered itself, so the
    /// view can offer it for MIDI learn; id names a control for MIDI learn and other views (defaults to owner + label).
    /// </summary>
    public interface ISettingsUi
    {
        public VisualElement Column(params VisualElement[] children);

        public VisualElement Row(params VisualElement[] children);

        public VisualElement Space();

        /// <summary>Scrolls content vertically (and horizontally when wide); height 0 grows with the parent.</summary>
        public VisualElement Scroll(VisualElement content, float height = 0f, bool horizontal = false);

        /// <summary>A closed section that opens from its header.</summary>
        public VisualElement Fold(string title, params VisualElement[] children);

        /// <summary>A section whose header follows title; open says how it starts.</summary>
        public VisualElement Fold(Func<string> title, bool open, params VisualElement[] children);

        public Label Section(string text);

        public Label Label(string text);

        /// <summary>A label that follows text while shown.</summary>
        public Label Label(Func<string> text);

        public Button Button(string text, Action onClick, string midiId = null, string midiLabel = null);

        public VisualElement Toggle(PrefsBool prefs, string label, string midiId = null, string midiLabel = null);

        public VisualElement Toggle(string label, Func<bool> get, Action<bool> set, string midiId = null,
            string midiLabel = null);

        public VisualElement Slider(PrefsFloat prefs, string label, float min, float max);

        public VisualElement Slider(PrefsInt prefs, string label, int min, int max);

        public VisualElement Slider(string label, Func<float> get, Action<float> set, float min, float max,
            string id = null);

        public VisualElement Slider(string label, Func<int> get, Action<int> set, int min, int max, string id = null);

        /// <summary>A swatch with hue, saturation and value faders; alpha is kept.</summary>
        public VisualElement Color(PrefsColor prefs, string label);

        /// <summary>One of several options, as a row of buttons.</summary>
        public VisualElement Choice(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set,
            string id = null);

        public VisualElement Choice(PrefsInt prefs, string label, IReadOnlyList<string> options);

        /// <summary>One of several values of a PrefsGUI setting (not indices), as a row of buttons.</summary>
        public VisualElement Choice(PrefsInt prefs, string label, IReadOnlyList<int> values);

        /// <summary>A number field; set is called when the field loses focus or Enter is pressed. label may be null.</summary>
        public VisualElement Number(string label, Func<float> get, Action<float> set);

        public VisualElement Number(string label, Func<int> get, Action<int> set);

        /// <summary>One of many options, as a drop-down menu (Choice is a row of buttons). label may be null.</summary>
        public VisualElement Dropdown(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set);

        public VisualElement Color(string label, Func<Color> get, Action<Color> set);

        /// <summary>A text field; set is called when the field loses focus or Enter is pressed.</summary>
        public VisualElement Text(string label, Func<string> get, Action<string> set);

        public VisualElement Text(PrefsString prefs, string label);

        /// <summary>Pages switched by a row of buttons; each page is built the first time it is shown.</summary>
        public VisualElement Tabs(params (string Name, Func<VisualElement> Create)[] pages);

        /// <summary>Tabs that start on the page named selected (if any) and report the page the user picks.</summary>
        public VisualElement Tabs(string selected, Action<string> select,
            params (string Name, Func<VisualElement> Create)[] pages);

        /// <summary>Rebuilt whenever state() changes (compared with Equals), e.g. a list that grows.</summary>
        public VisualElement Dynamic(Func<object> state, Func<VisualElement> build);

        /// <summary>A plain editor for any PrefsGUI setting: a number field, toggle, text or color (others read-only).</summary>
        public VisualElement Plain(PrefsParam prefs, string label);

        /// <summary>
        /// A floating window over the view, built when first opened and rebuilt after it is closed. Opened beside an
        /// anchor (any element already shown), it moves by its title bar and closes from its close button.
        /// </summary>
        public ISettingsWindow Window(string title, Func<VisualElement> content);

        /// <summary>Calls update regularly while element is shown, e.g. to color a pad; returns element.</summary>
        public T Every<T>(T element, Action update) where T : VisualElement;
    }
}
