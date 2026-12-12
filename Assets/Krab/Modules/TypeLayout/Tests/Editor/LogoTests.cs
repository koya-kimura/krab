using Krab.TypeLayout.Core.Text;
using NUnit.Framework;

namespace Krab.TypeLayout.Tests.Editor
{
    public sealed class LogoTests
    {
        private static string Substitute(string text, LogoMode mode) =>
            LogoWords.Apply(text, mode).Replace(LogoWords.Token, "#");

        [Test]
        public void TextModeKeepsEveryCluster()
        {
            Assert.That(Substitute("in the blue", LogoMode.Text), Is.EqualTo("in the blue"));
        }

        [Test]
        public void LogoModeTurnsEachWordIntoOneLogoAndKeepsTheSpaces()
        {
            Assert.That(Substitute("in the blue", LogoMode.Logo), Is.EqualTo("# # #"));
            Assert.That(Substitute("  in  the ", LogoMode.Logo), Is.EqualTo("  #  # "));
            Assert.That(Substitute(string.Empty, LogoMode.Logo), Is.EqualTo(string.Empty));
            Assert.That(Substitute("   ", LogoMode.Logo), Is.EqualTo("   "));
        }

        [Test]
        public void MixModeKeepsEveryWordAndPutsALogoAfterEach()
        {
            Assert.That(Substitute("in the blue shirt", LogoMode.Mix), Is.EqualTo("in # the # blue # shirt #"));
            Assert.That(Substitute("one", LogoMode.Mix), Is.EqualTo("one #"));
            Assert.That(LogoWords.Apply(null, LogoMode.Mix), Is.EqualTo(string.Empty));
        }

        [Test]
        public void ByLetterEachLetterCountsAndSpacesStay()
        {
            Assert.That(LogoWords.Apply("012 3", LogoMode.Logo, LogoUnit.Letter).Replace(LogoWords.Token, "#"),
                Is.EqualTo("### #"));
            Assert.That(LogoWords.Apply("012 3", LogoMode.Mix, LogoUnit.Letter).Replace(LogoWords.Token, "#"),
                Is.EqualTo("0#1#2# 3#"));
            Assert.That(LogoWords.Apply("012", LogoMode.Text, LogoUnit.Letter), Is.EqualTo("012"));
        }

        [Test]
        public void TheLogoIsOneClusterSoLetterPatternsKeepOnePerWord()
        {
            var text = LogoWords.Apply("in the", LogoMode.Logo).Replace(" ", string.Empty);
            Assert.That(TextClusters.Split(text), Is.EqualTo(new[] { LogoWords.Token, LogoWords.Token }));
        }

        [Test]
        public void LogoIsASquareOnTheCapitalsMiddleWithRoomOnBothSides()
        {
            var metrics = new LogoGlyphMetrics(new FakeMetrics()) { Scale = 2 };
            var logo = metrics.Measure(LogoWords.Token);
            var side = 0.7 * 2;

            Assert.That(logo.InkRight - logo.InkLeft, Is.EqualTo(side).Within(1e-9));
            Assert.That(logo.InkBottom - logo.InkTop, Is.EqualTo(side).Within(1e-9));
            Assert.That((logo.InkTop + logo.InkBottom) / 2, Is.EqualTo(-0.35).Within(1e-9));
            Assert.That(logo.InkLeft, Is.EqualTo(logo.Advance - logo.InkRight).Within(1e-9));
            Assert.That(logo.Advance, Is.EqualTo(side * (1 + 2 * LogoGlyphMetrics.Gap)).Within(1e-9));
            Assert.That(metrics.Center.X, Is.EqualTo((logo.InkLeft + logo.InkRight) / 2).Within(1e-9));
            Assert.That(metrics.Center.Y, Is.EqualTo(-0.35).Within(1e-9));
        }

        [Test]
        public void OtherClustersKeepTheFontsMeasure()
        {
            var font = new FakeMetrics();
            var metrics = new LogoGlyphMetrics(font);
            Assert.That(metrics.Measure("M").Advance, Is.EqualTo(font.Measure("M").Advance));
            Assert.That(() => metrics.Scale = 0, Throws.InstanceOf<System.ArgumentOutOfRangeException>());
        }
    }
}
