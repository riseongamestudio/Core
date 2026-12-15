using System;
using System.Globalization;
using System.Collections.Generic;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Editor {
    // Only settings pages and their trees opt in; ordinary inspectors keep their labels.
    internal sealed class SettingsLabels : IDisposable {
        private static int depth;
        private static readonly HashSet<PropertyTree> trees = new();
        internal static bool Active => depth > 0;
        internal static bool Applies(PropertyTree tree) => Active || trees.Contains(tree);
        internal static void Add(PropertyTree tree) => trees.Add(tree);
        internal static void Remove(PropertyTree tree) => trees.Remove(tree);

        internal SettingsLabels() {
            depth++;
        }

        public void Dispose() {
            depth--;
        }

        // Measure with the original style: an Ellipsis style's CalcSize returns padding only.
        internal static GUIContent Fit(GUIContent label, float width, GUIStyle style = null) {
            if (label == null || string.IsNullOrEmpty(label.text)) return label;
            style ??= EditorStyles.label;
            var shown = new GUIContent(label);
            shown.tooltip = string.IsNullOrEmpty(label.tooltip) || label.tooltip == label.text ? label.text : label.text + "\n" + label.tooltip;
            if (style.CalcSize(label).x <= width) return shown;

            var ends = StringInfo.ParseCombiningCharacters(label.text);
            int low = 0, high = ends.Length;
            while (low < high) {
                var middle = (low + high + 1) / 2;
                shown.text = label.text[..(middle < ends.Length ? ends[middle] : label.text.Length)] + "…";
                if (style.CalcSize(shown).x <= width) low = middle;
                else high = middle - 1;
            }

            shown.text = label.text[..(low < ends.Length ? ends[low] : label.text.Length)] + "…";
            return shown;
        }
    }
}