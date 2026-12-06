using Krab.Console.Core.Layout;
using NUnit.Framework;

namespace Krab.Console.Tests.Editor
{
    public sealed class DockLayoutTextTests
    {
        [Test]
        public void RoundTripKeepsWeightsAndCollapse()
        {
            const string text = "1.7;program:3,worlds:1.3|1;camera:1,mpd:2:c";

            Assert.That(DockLayoutText.TryParse(text, out var layout), Is.True);
            Assert.That(DockLayoutText.Format(layout), Is.EqualTo(text));
            Assert.That(layout.Find("mpd").Collapsed, Is.True);
        }

        [Test]
        public void PanelWeightDefaultsToOne()
        {
            Assert.That(DockLayoutText.TryParse("2; a , b:0.5 ", out var layout), Is.True);

            Assert.That(DockLayoutText.Format(layout), Is.EqualTo("2;a:1,b:0.5"));
        }

        [Test]
        public void EmptyColumnIsPrunedButStillParses()
        {
            Assert.That(DockLayoutText.TryParse("1;|1;a", out var layout), Is.True);

            Assert.That(DockLayoutText.Format(layout), Is.EqualTo("1;a:1"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("a,b")]
        [TestCase("x;a")]
        [TestCase("0;a")]
        [TestCase("-1;a")]
        [TestCase("1;a:x")]
        [TestCase("1;a:1:z")]
        [TestCase("1;a:1:c:c")]
        [TestCase("1;:2")]
        public void MalformedTextIsRejected(string text)
        {
            Assert.That(DockLayoutText.TryParse(text, out var layout), Is.False);
            Assert.That(layout, Is.Null);
        }

        [Test]
        public void NumbersIgnoreCurrentCulture()
        {
            var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

                Assert.That(DockLayoutText.TryParse("1.5;a:0.25", out var layout), Is.True);
                Assert.That(DockLayoutText.Format(layout), Is.EqualTo("1.5;a:0.25"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = previous;
            }
        }
    }
}
