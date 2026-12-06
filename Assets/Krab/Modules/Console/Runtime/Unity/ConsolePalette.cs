using UnityEngine;

namespace Krab.Console.Unity
{
    /// <summary>
    /// Ayu Dark colours for code that draws (Painter2D) or tints elements inline.
    /// Keep in step with the variables at the top of ConsoleTheme.uss.
    /// </summary>
    public static class ConsolePalette
    {
        public static readonly Color Background = Hex(0x0B0E14);
        public static readonly Color Panel = Hex(0x0D1017);
        public static readonly Color Panel2 = Hex(0x131721);
        public static readonly Color Panel3 = Hex(0x1A1F29);
        public static readonly Color Line = Hex(0x272D38);
        public static readonly Color Foreground = Hex(0xBFBDB6);
        public static readonly Color Dim = Hex(0x6C7380);
        public static readonly Color Faint = Hex(0x3D424D);
        public static readonly Color Accent = Hex(0xE6B450);
        public static readonly Color Orange = Hex(0xFF8F40);
        public static readonly Color Yellow = Hex(0xFFB454);
        public static readonly Color Green = Hex(0xAAD94C);
        public static readonly Color Cyan = Hex(0x39BAE6);
        public static readonly Color Blue = Hex(0x59C2FF);
        public static readonly Color Teal = Hex(0x95E6CB);
        public static readonly Color Purple = Hex(0xD2A6FF);
        public static readonly Color Red = Hex(0xF07178);
        public static readonly Color Error = Hex(0xD95757);

        public static Color Get(ConsoleAccent accent)
        {
            return accent switch
            {
                ConsoleAccent.Foreground => Foreground,
                ConsoleAccent.Dim => Dim,
                ConsoleAccent.Orange => Orange,
                ConsoleAccent.Yellow => Yellow,
                ConsoleAccent.Green => Green,
                ConsoleAccent.Cyan => Cyan,
                ConsoleAccent.Blue => Blue,
                ConsoleAccent.Teal => Teal,
                ConsoleAccent.Purple => Purple,
                ConsoleAccent.Red => Red,
                ConsoleAccent.White => Color.white,
                _ => Accent,
            };
        }

        /// <summary>A panel background tinted toward the colour, for selected cards and chips.</summary>
        public static Color Tint(Color color, float amount = 0.14f) => Color.Lerp(Panel2, color, amount);

        private static Color Hex(int rgb) =>
            new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
