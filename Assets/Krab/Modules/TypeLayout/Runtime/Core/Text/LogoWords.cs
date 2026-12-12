using System.Text;

namespace Krab.TypeLayout.Core.Text
{
    /// <summary>
    /// Puts the logo in place of words: <see cref="LogoMode.Logo"/> turns each word into one logo,
    /// <see cref="LogoMode.Mix"/> keeps every word and puts a logo after each (one space between), <see cref="LogoMode.Text"/> none. A word
    /// is a run of characters between white space; the white space stays, so the words keep their spacing. Done on
    /// the text before a pattern takes it apart, so the patterns that drop the spaces still see one logo per word.
    /// With <see cref="LogoUnit.Letter"/> each letter (cluster) counts instead of each word.
    /// </summary>
    public static class LogoWords
    {
        /// <summary>The character that stands for the logo (a private-use character no font draws), one cluster.</summary>
        public const string Token = "";

        public static string Apply(string text, LogoMode mode, LogoUnit unit = LogoUnit.Word)
        {
            if (string.IsNullOrEmpty(text) || mode == LogoMode.Text) return text ?? string.Empty;
            if (unit == LogoUnit.Letter) return ApplyToLetters(text, mode);

            var result = new StringBuilder(text.Length);
            var word = 0;
            var start = -1;
            for (var i = 0; i <= text.Length; i++)
            {
                var space = i == text.Length || char.IsWhiteSpace(text[i]);
                if (!space)
                {
                    if (start < 0) start = i;
                    continue;
                }

                if (start >= 0)
                {
                    if (mode == LogoMode.Logo) result.Append(Token);
                    else result.Append(text, start, i - start).Append(' ').Append(Token);

                    word++;
                    start = -1;
                }

                if (i < text.Length) result.Append(text[i]);
            }

            return result.ToString();
        }

        private static string ApplyToLetters(string text, LogoMode mode)
        {
            var result = new StringBuilder(text.Length);
            var letter = 0;
            foreach (var cluster in TextClusters.Split(text))
            {
                if (string.IsNullOrWhiteSpace(cluster))
                {
                    result.Append(cluster);
                    continue;
                }

                if (mode == LogoMode.Logo) result.Append(Token);
                else result.Append(cluster).Append(Token);
                letter++;
            }

            return result.ToString();
        }
    }
}
