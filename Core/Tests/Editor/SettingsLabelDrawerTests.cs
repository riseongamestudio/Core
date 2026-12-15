using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using RiseOn.Utility.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Tests {
    public class SettingsLabelDrawerTests {
        [TestCase(320, 0, true)]
        [TestCase(320, 1, true)]
        [TestCase(800, 0, true)]
        [TestCase(800, 1, true)]
        [TestCase(320, 0, false)]
        [TestCase(320, 1, false)]
        [TestCase(800, 0, false)]
        [TestCase(800, 1, false)]
        public void RealOdinDrawKeepsResolvedLabelAndTooltip(float width, int indent, bool settings) {
            var asset = ScriptableObject.CreateInstance<SettingsLabelTestAsset>();
            var window = ScriptableObject.CreateInstance<SettingsLabelTestWindow>();
            try {
                window.asset = asset; window.indent = indent; window.settings = settings;
                window.ShowPopup(); window.position = new Rect(-30000, -30000, width, 240);
                SettingsLabelTestObserver.labels.Clear();
                for (int i = 0; i < 8; i++) SearchWindow.repaintNow(window);
                const string dropdownName = "Rewarded Interstitial in Development Builds";
                var dropdown = SettingsLabelTestObserver.labels[nameof(SettingsLabelTestAsset.dropdown)];
                Assert.That(dropdown.tooltip, Is.EqualTo(settings ? dropdownName + "\nExisting explanation" : "Existing explanation"));
                Assert.That(dropdown.text, settings && width < 400 ? Does.EndWith("…") : Is.EqualTo(dropdownName));
                var label = SettingsLabelTestObserver.labels[nameof(SettingsLabelTestAsset.debug)];
                Assert.That(label.tooltip, Is.EqualTo(settings ? "Debug in Dev Builds\nExisting explanation" : "Existing explanation"));
                Assert.That(label.text, settings && width < 400 && indent > 0 ? Does.EndWith("…") : Is.EqualTo("Debug in Dev Builds"));
            } finally {
                window.Close(); Object.DestroyImmediate(asset);
            }
        }
    }

    internal sealed class SettingsLabelTestAsset : ScriptableObject {
        [LabelText("Debug in Dev Builds"), Tooltip("Existing explanation")]
        public bool debug;

        [LabelText("Rewarded Interstitial in Development Builds"), Tooltip("Existing explanation"), ValueDropdown(nameof(Choices))]
        public int dropdown;
        private static int[] Choices => new[] { 1, 2 };
    }

    internal sealed class SettingsLabelTestWindow : EditorWindow {
        internal SettingsLabelTestAsset asset;
        internal int indent;
        internal bool settings;
        private readonly SettingsTree tree = new();
        private PropertyTree inspector;

        private void OnGUI() {
            using var indentScope = new EditorGUI.IndentLevelScope(indent);
            if (settings) {
                using var page = SettingsPage.Begin();
                tree.Draw(asset);
            } else {
                inspector ??= PropertyTree.Create(asset);
                inspector.Draw(false);
            }
        }

        private void OnDisable() {
            tree.Dispose();
            inspector?.Dispose();
        }
    }

    // Observe both labels after fitting and before the terminal ValueDropdown drawer (2003).
    [DrawerPriority(0, 0, 2003.5)]
    internal sealed class SettingsLabelTestObserver : OdinDrawer {
        internal static readonly Dictionary<string, GUIContent> labels = new();

        protected override void DrawPropertyLayout(GUIContent label) {
            if (Property.Tree.WeakTargets[0] is SettingsLabelTestAsset && label != null) labels[Property.Name] = new GUIContent(label);
            CallNextDrawer(label);
        }
    }
}