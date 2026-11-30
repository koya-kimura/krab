using UnityEngine;

namespace Krab.Labs.Storefront
{
    /// <summary>Colours of one look of the shop.</summary>
    public readonly struct StorefrontTheme
    {
        public const int Count = 3;

        private StorefrontTheme(string name, Color page, Color card, Color text, Color subText, Color accent,
            Color sale, Color outline)
        {
            Name = name;
            Page = page;
            Card = card;
            Text = text;
            SubText = subText;
            Accent = accent;
            Sale = sale;
            Outline = outline;
        }

        public string Name { get; }
        public Color Page { get; }
        public Color Card { get; }
        public Color Text { get; }
        public Color SubText { get; }
        public Color Accent { get; }
        public Color Sale { get; }

        /// <summary>Alpha 0 draws no card outline.</summary>
        public Color Outline { get; }

        public static StorefrontTheme Get(int index)
        {
            switch (index)
            {
                case 1:
                    return new StorefrontTheme("Dark", Hex(0x0E0E10), Hex(0x1C1C20), Hex(0xF2F2F2), Hex(0x8A8A92),
                        Hex(0xC6FF3D), Hex(0xFF4D6D), Color.clear);
                case 2:
                    return new StorefrontTheme("Mono", Hex(0xFFFFFF), Hex(0xFFFFFF), Hex(0x000000), Hex(0x555555),
                        Hex(0x000000), Hex(0xE10600), Hex(0x000000));
                default:
                    return new StorefrontTheme("Shop", Hex(0xEDEEF0), Hex(0xFFFFFF), Hex(0x16181D), Hex(0x7A7F8A),
                        Hex(0xFF7A00), Hex(0xE5243B), Color.clear);
            }
        }

        private static Color Hex(int rgb) =>
            new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
