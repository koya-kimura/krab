using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>A clickable card with a colour stripe, for scenes, chapters, worlds or shots.</summary>
    public sealed class SelectCard : VisualElement
    {
        private readonly Color _color;
        private readonly VisualElement _badge;
        private readonly Label _badgeLabel;
        private readonly VisualElement _progress;
        private bool _selected;

        public SelectCard(string title, Color color, string meta = null, string sub = null, bool compact = false)
        {
            _color = color;
            AddToClassList("kc-card");
            if (compact) AddToClassList("kc-card--compact");

            var stripe = new VisualElement();
            stripe.AddToClassList("kc-card__stripe");
            stripe.style.backgroundColor = color;
            Add(stripe);

            if (!string.IsNullOrEmpty(meta)) Add(CreateLabel(meta, "kc-card__meta"));
            var titleLabel = CreateLabel(title, "kc-card__title");
            titleLabel.style.color = color;
            Add(titleLabel);
            if (!string.IsNullOrEmpty(sub)) Add(CreateLabel(sub, "kc-card__sub"));

            _badge = new VisualElement();
            _badge.AddToClassList("kc-card__badge");
            _badgeLabel = new Label();
            _badge.Add(_badgeLabel);
            _badge.style.display = DisplayStyle.None;
            Add(_badge);

            _progress = new VisualElement();
            _progress.AddToClassList("kc-card__progress");
            _progress.style.backgroundColor = color;
            Add(_progress);

            RegisterCallback<ClickEvent>(_ => Clicked?.Invoke(this));
            RegisterCallback<PointerEnterEvent>(_ => SetBorder(true));
            RegisterCallback<PointerLeaveEvent>(_ => SetBorder(_selected));
        }

        public event Action<SelectCard> Clicked;

        public bool Selected
        {
            get => _selected;
            set
            {
                _selected = value;
                style.backgroundColor = value ? ConsolePalette.Tint(_color) : new StyleColor(StyleKeyword.Null);
                SetBorder(value);
            }
        }

        /// <summary>Shows a small tag in the corner (e.g. LIVE, NEXT); null or empty hides it.</summary>
        public void SetBadge(string text, Color? background = null, Color? foreground = null)
        {
            var visible = !string.IsNullOrEmpty(text);
            _badge.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _badgeLabel.text = text ?? string.Empty;
            _badge.style.backgroundColor = background ?? ConsolePalette.Panel3;
            _badgeLabel.style.color = foreground ?? _color;
        }

        /// <summary>A thin bar along the bottom, 0..1.</summary>
        public void SetProgress(float progress) => _progress.style.width = Length.Percent(Mathf.Clamp01(progress) * 100f);

        private void SetBorder(bool highlighted)
        {
            var color = highlighted ? new StyleColor(_color) : new StyleColor(StyleKeyword.Null);
            style.borderTopColor = color;
            style.borderBottomColor = color;
            style.borderLeftColor = color;
            style.borderRightColor = color;
        }

        private static Label CreateLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }
    }
}
