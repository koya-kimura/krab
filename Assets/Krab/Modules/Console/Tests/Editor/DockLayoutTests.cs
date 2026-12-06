using System.Linq;
using Krab.Console.Core.Layout;
using NUnit.Framework;

namespace Krab.Console.Tests.Editor
{
    public sealed class DockLayoutTests
    {
        [Test]
        public void EmptyLayoutKeepsOnePlaceholderColumn()
        {
            var layout = new DockLayout();

            Assert.That(layout.Columns.Count, Is.EqualTo(1));
            Assert.That(layout.Columns[0].Panels, Is.Empty);
        }

        [Test]
        public void DuplicateIdsAreDroppedOnConstruction()
        {
            var layout = new DockLayout(new[]
            {
                new DockColumn(1, new[] { new DockPanel("a"), new DockPanel("a") }),
                new DockColumn(1, new[] { new DockPanel("a"), new DockPanel("b") }),
            });

            Assert.That(layout.PanelIds, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void MoveDownWithinColumnAccountsForRemovedPanel()
        {
            var layout = Layout("1;a,b,c");

            Assert.That(layout.Move("a", DockDropTarget.Insert(0, 3)), Is.True);

            Assert.That(Text(layout), Is.EqualTo("1;b:1,c:1,a:1"));
        }

        [Test]
        public void DroppingOntoOwnPositionIsNoChange()
        {
            var layout = Layout("1;a,b");

            Assert.That(layout.Move("a", DockDropTarget.Insert(0, 0)), Is.False);
            Assert.That(layout.Move("a", DockDropTarget.Insert(0, 1)), Is.False);
            Assert.That(Text(layout), Is.EqualTo("1;a:1,b:1"));
        }

        [Test]
        public void MovingLastPanelOutRemovesItsColumn()
        {
            var layout = Layout("1;a|2;b");

            layout.Move("a", DockDropTarget.Insert(1, 0));

            Assert.That(Text(layout), Is.EqualTo("2;a:1,b:1"));
        }

        [Test]
        public void NewColumnRightOfEmptiedSourceLandsInPlace()
        {
            var layout = Layout("1;a|1;b|1;c");

            layout.Move("a", DockDropTarget.NewColumn(2));

            Assert.That(layout.Columns.Select(column => column.Panels[0].Id), Is.EqualTo(new[] { "b", "a", "c" }));
        }

        [Test]
        public void NewColumnNextToAloneSourceIsNoChange()
        {
            var layout = Layout("1;a|1;b");

            Assert.That(layout.Move("a", DockDropTarget.NewColumn(0)), Is.False);
            Assert.That(layout.Move("a", DockDropTarget.NewColumn(1)), Is.False);
        }

        [Test]
        public void NewColumnTakesAverageWeight()
        {
            var layout = Layout("1;a,b|3;c");

            layout.Move("b", DockDropTarget.NewColumn(2));

            Assert.That(layout.Columns[2].Weight, Is.EqualTo(2).Within(1e-9));
        }

        [Test]
        public void AddGoesToColumnWithFewestPanels()
        {
            var layout = Layout("1;a,b|1;c");

            Assert.That(layout.Add("d"), Is.True);
            Assert.That(layout.Add("d"), Is.False);
            Assert.That(layout.Columns[1].Panels.Select(panel => panel.Id), Is.EqualTo(new[] { "c", "d" }));
        }

        [Test]
        public void RemovingEveryPanelLeavesPlaceholder()
        {
            var layout = Layout("1;a|1;b");

            layout.Remove("a");
            layout.Remove("b");

            Assert.That(layout.Columns.Count, Is.EqualTo(1));
            Assert.That(layout.PanelIds, Is.Empty);
        }

        [Test]
        public void RemoveWherePrunesUnknownPanels()
        {
            var layout = Layout("1;old|1;a");

            layout.RemoveWhere(id => id == "old");

            Assert.That(Text(layout), Is.EqualTo("1;a:1"));
        }

        [Test]
        public void ResizeKeepsCombinedWeightAndMinimum()
        {
            var layout = Layout("1;a:1,b:3|2;c");

            layout.ResizePanels(0, 0, 1, 0.75);
            Assert.That(layout.Columns[0].Panels[0].Weight, Is.EqualTo(3).Within(1e-9));
            Assert.That(layout.Columns[0].Panels[1].Weight, Is.EqualTo(1).Within(1e-9));

            layout.ResizeColumns(0, 1, 2);
            Assert.That(layout.Columns[0].Weight + layout.Columns[1].Weight, Is.EqualTo(3).Within(1e-9));
            Assert.That(layout.Columns[1].Weight, Is.EqualTo(DockLayout.MinWeight).Within(1e-9));
        }

        [Test]
        public void InvalidResizeIndicesAreIgnored()
        {
            var layout = Layout("1;a|1;b");

            layout.ResizeColumns(0, 5, 0.5);
            layout.ResizePanels(0, 0, 0, 0.5);

            Assert.That(Text(layout), Is.EqualTo("1;a:1|1;b:1"));
        }

        [Test]
        public void CloneIsIndependent()
        {
            var layout = Layout("1;a,b");
            var clone = layout.Clone();

            clone.Move("b", DockDropTarget.NewColumn(1));
            clone.ToggleCollapsed("a");

            Assert.That(Text(layout), Is.EqualTo("1;a:1,b:1"));
        }

        private static DockLayout Layout(string text)
        {
            Assert.That(DockLayoutText.TryParse(text, out var layout), Is.True, text);
            return layout;
        }

        private static string Text(DockLayout layout) => DockLayoutText.Format(layout);
    }
}
