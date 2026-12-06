using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A status bar entry: optional state dot and text.</summary>
    public sealed class StatusItem : VisualElement
    {
        private readonly VisualElement _dot;
        private readonly Label _label;

        public StatusItem(string text, StatusState state = StatusState.None, bool accent = false)
        {
            AddToClassList("kc-status");
            if (accent) AddToClassList("kc-status--accent");
            _dot = new VisualElement();
            _dot.AddToClassList("kc-dot");
            _label = new Label(text);
            Add(_dot);
            Add(_label);
            SetState(state);
        }

        public string Text
        {
            get => _label.text;
            set => _label.text = value;
        }

        public void SetState(StatusState state)
        {
            _dot.style.display = state == StatusState.None ? DisplayStyle.None : DisplayStyle.Flex;
            _dot.EnableInClassList("kc-dot--ok", state == StatusState.Ok);
            _dot.EnableInClassList("kc-dot--warn", state == StatusState.Warning);
            _dot.EnableInClassList("kc-dot--error", state == StatusState.Error);
        }
    }
}
