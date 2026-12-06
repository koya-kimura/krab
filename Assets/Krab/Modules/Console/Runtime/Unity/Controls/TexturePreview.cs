using UnityEngine;
using UnityEngine.UIElements;

namespace Krab.Console.Unity.Controls
{
    /// <summary>Shows a texture (e.g. the output RenderTexture) fitted inside, with corner tags and a blackout veil.</summary>
    public sealed class TexturePreview : VisualElement
    {
        private readonly Image _image;
        private readonly Label _leftTag;
        private readonly Label _rightTag;
        private readonly VisualElement _veil;

        public TexturePreview(string leftTag = "PGM", string rightTag = null)
        {
            AddToClassList("kc-preview");
            _image = new Image { scaleMode = ScaleMode.ScaleToFit };
            _image.AddToClassList("kc-preview__image");
            Add(_image);
            _veil = new VisualElement { pickingMode = PickingMode.Ignore };
            _veil.AddToClassList("kc-preview__veil");
            Add(_veil);
            _leftTag = AddTag("kc-preview__tag--left");
            _rightTag = AddTag("kc-preview__tag--right");
            SetTags(leftTag, rightTag);
        }

        public Texture Texture
        {
            get => _image.image;
            set => _image.image = value;
        }

        /// <summary>Multiplies the image, e.g. to show a master fade.</summary>
        public Color Tint
        {
            get => _image.tintColor;
            set => _image.tintColor = value;
        }

        public bool Veiled
        {
            get => _veil.ClassListContains("kc-preview__veil--on");
            set => _veil.EnableInClassList("kc-preview__veil--on", value);
        }

        public void SetTags(string left, string right)
        {
            SetTag(_leftTag, left);
            SetTag(_rightTag, right);
        }

        private Label AddTag(string className)
        {
            var tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("kc-preview__tag");
            tag.AddToClassList(className);
            var label = new Label();
            tag.Add(label);
            Add(tag);
            return label;
        }

        private static void SetTag(Label label, string text)
        {
            label.text = text ?? string.Empty;
            label.parent.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
