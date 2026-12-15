using System.Linq;
using NUnit.Framework;
using RiseOn.Utility.Editor.SearchWindow;

namespace RiseOn.Utility.Tests {
    public class SearchMetadataTests {
        [Test] public void BuildTreeCopiesMetadataIncludingNone() {
            var choices = new[] {
                new SearchChoice<int>("Folder/Name", 1) { SecondaryLabel = "Vector3", BadgeLabel = "private" },
                new SearchChoice<int>("Second", 0) { SecondaryLabel = "float", BadgeLabel = "internal" },
                SearchChoice<int>.None("Default")
            };
            var root = ChoiceSearchWindow.BuildTree("Choices", choices);
            Assert.That(root.Children[0].Children[0].SecondaryLabel, Is.EqualTo("Vector3"));
            Assert.That(root.Children[0].Children[0].BadgeLabel, Is.EqualTo("private"));
            Assert.That(root.Children[1].SecondaryLabel, Is.EqualTo("float"));
            Assert.That(root.Children[1].BadgeLabel, Is.EqualTo("internal"));
            Assert.That(root.Children[2].SecondaryLabel, Is.Null);
            Assert.That(root.Children[2].BadgeLabel, Is.Null);
            Assert.That(ChoiceSearchWindow.BuildTree("Choices", new[] { new SearchChoice<int>("Plain", 1) }).Children.Single().SecondaryLabel, Is.Null);
        }

        [Test] public void SearchMetadataRanksBelowNameAndDoesNotHighlightMetadata() {
            var name = new SearchNode { Label = "Vector3" };
            var type = new SearchNode { Label = "Position", SecondaryLabel = "Vector3", BadgeLabel = "private" };
            Assert.That(name.TryScore(new[] { "vector3" }, out var nameScore), Is.True);
            Assert.That(type.TryScore(new[] { "vector3" }, out var typeScore), Is.True);
            Assert.That(nameScore, Is.GreaterThan(typeScore));
            Assert.That(type.matchIndices, Is.Empty);
            Assert.That(type.GetSearchLabel(), Is.EqualTo("Position"));
            Assert.That(type.TryScore(new[] { "private" }, out _), Is.True);
            Assert.That(type.TryScore(new[] { "position", "vector3", "private" }, out _), Is.True);
        }

        [Test] public void TooltipContainsFullNameTypeAndAccess() {
            var node = new SearchNode { Label = "<b>Short</b>", Tooltip = "Namespace.Full.Name", SecondaryLabel = "Vector3", BadgeLabel = "private" };
            Assert.That(node.RowTooltip, Is.EqualTo("Namespace.Full.Name\nVector3\nprivate"));
            node.Tooltip = null;
            Assert.That(node.RowTooltip, Is.EqualTo("Short\nVector3\nprivate"));
            node.SecondaryLabel = node.BadgeLabel = null;
            Assert.That(node.RowTooltip, Is.EqualTo("Short"));
        }
    }
}