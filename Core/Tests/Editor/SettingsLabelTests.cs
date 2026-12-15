using NUnit.Framework;
using RiseOn.Utility.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    public class SettingsLabelTests {
        [TestCase("Rewarded Interstitial")]
        [TestCase("Editor Sorting Order")]
        [TestCase("Debug in Dev Builds")]
        public void NarrowLabelFitsAndRetainsFullNameAndDescription(string name) {
            var original = new GUIContent(name, "Original explanation");
            var shown = SettingsLabels.Fit(original, 100);
            Assert.That(shown.text, Does.EndWith("…"));
            Assert.That(EditorStyles.label.CalcSize(shown).x, Is.LessThanOrEqualTo(100));
            Assert.That(shown.tooltip, Is.EqualTo(name + "\nOriginal explanation"));
            Assert.That(original.text, Is.EqualTo(name));
            Assert.That(original.tooltip, Is.EqualTo("Original explanation"));
            Assert.That(SettingsLabels.Fit(original, 600).text, Is.EqualTo(name));
        }

        [Test] public void NestedScopesRestoreOptInAndPreserveDefaultScope() {
            Assert.That(SettingsLabels.Active, Is.False);
            using (new SettingsLabels()) {
                using (new SettingsLabels()) Assert.That(SettingsLabels.Active, Is.True);
                Assert.That(SettingsLabels.Active, Is.True);
            }
            Assert.That(SettingsLabels.Active, Is.False);
        }

        [Test] public void EmptyAndUnlabeledValuesKeepTheirMeaning() {
            Assert.That(SettingsLabels.Fit(null, 100), Is.Null);
            Assert.That(SettingsLabels.Fit(GUIContent.none, 100), Is.SameAs(GUIContent.none));
            Assert.That(SettingsLabels.Fit(new GUIContent("Name"), 100).tooltip, Is.EqualTo("Name"));
            Assert.That(SettingsLabels.Fit(new GUIContent("Name", "Name"), 100).tooltip, Is.EqualTo("Name"));
        }

        [Test] public void TruncationKeepsTextElementsAndLeavesSharedStylesIntact() {
            var style = new GUIStyle(EditorStyles.label);
            var clipping = style.clipping;
            var shown = SettingsLabels.Fit(new GUIContent("A\u0301A\u0301A\u0301A\u0301A\u0301"), style.CalcSize(new GUIContent("A\u0301…")).x, style);
            Assert.That(shown.text, Is.EqualTo("A\u0301…"));
            Assert.That(style.clipping, Is.EqualTo(clipping));
        }
    }
}