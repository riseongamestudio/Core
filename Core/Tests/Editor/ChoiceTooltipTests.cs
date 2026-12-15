using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RiseOn.Utility.Editor.SearchWindow;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    public class ChoiceTooltipTests {
        [Test] public void ExplicitTooltipIsIndependentOfTreeAndSearchLabels() {
            var choice = new SearchChoice<int>("Folder/<color=red>Row", 1, labelSearch: "<b>Search</b>", tooltip: "A plain explanation");
            var node = Build(choice);
            Assert.That(node.Tooltip, Is.EqualTo("A plain explanation"));
            Assert.That(node.Label, Is.EqualTo("<color=red>Row"));
            Assert.That(node.LabelSearch, Is.EqualTo("<b>Search</b>"));
        }
        [Test] public void ExistingCallAndNoneKeepPlainLabelFallback() {
            var node = Build(new SearchChoice<int>("Folder/<color=red>Row", 1));
            Assert.That(node.Tooltip, Is.Null);
            var plain = (string)typeof(SearchNode).GetProperty("PlainLabel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(node);
            Assert.That(plain, Is.EqualTo("Row"));
            Assert.That(Build(SearchChoice<int>.None("Folder/None")).Tooltip, Is.Null);
            Assert.That(Build(new SearchChoice<int>("Folder/Row", 1, tooltip: "")).Tooltip, Is.EqualTo(""));
        }
        private static SearchNode Build(SearchChoice<int> choice) {
            var window = ScriptableObject.CreateInstance<ChoiceSearchWindow>();
            try {
                typeof(ChoiceSearchWindow).GetMethod("Prepare", BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(typeof(int)).Invoke(window, new object[] { "Test", new[] { choice } });
                var build = (Func<SearchNode>)typeof(ChoiceSearchWindow).GetField("build", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                return build().Children.Single().Children.Single();
            } finally { UnityEngine.Object.DestroyImmediate(window); }
        }
    }
}