using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>Lists the old packages when the Editor opens. It blocks nothing; closing it is the same as Later.</summary>
    internal sealed class PackageUpdateWindow : EditorWindow {
        private const float Width = 480, Margin = 12, RowHeight = 22, Gap = 8, ButtonHeight = 24;
        private const int   MaxRows = 12;

        // Serialized, so the list outlives a compile.
        [SerializeField] private List<PackageUpdate> updates = new();
        [SerializeField] private Vector2 scroll;

        internal static void Open(List<PackageUpdate> updates) {
            var window = GetWindow<PackageUpdateWindow>(true, "RiseOn package updates", false);
            window.updates = updates;
            var size = new Vector2(Width, Margin + EditorGUIUtility.singleLineHeight + Gap + Mathf.Min(updates.Count, MaxRows) * RowHeight + Gap + window.NoteHeight() + Gap + ButtonHeight + Margin);
            window.minSize = window.maxSize = size;
            var main = EditorGUIUtility.GetMainWindowPosition();
            window.position = new Rect(Mathf.Round(main.center.x - size.x / 2), Mathf.Round(main.center.y - size.y / 2), size.x, size.y);
        }

        private string Note => "Update opens Project Settings > RiseOn." + (updates.Any(update => update.IsMajor) ? " A major version may need code changes." : "");
        private float NoteHeight() => EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(Note), Width - Margin * 2);

        private void OnGUI() {
            // A window the last Editor session left open has an old list.
            if (updates.Count == 0 || !PackageUpdateWarnings.Told) { Close(); return; }

            var area = new Rect(Margin, Margin, position.width - Margin * 2, position.height - Margin * 2);
            var line = new Rect(area.x, area.y, area.width, EditorGUIUtility.singleLineHeight);
            GUI.Label(line, updates.Count == 1 ? "1 RiseOn package has a newer version" : $"{updates.Count} RiseOn packages have newer versions", EditorStyles.boldLabel);

            var list    = new Rect(area.x, line.yMax + Gap, area.width, Mathf.Min(updates.Count, MaxRows) * RowHeight);
            var content = new Rect(0, 0, list.width - (updates.Count > MaxRows ? GUI.skin.verticalScrollbar.fixedWidth : 0), updates.Count * RowHeight);
            scroll = GUI.BeginScrollView(list, scroll, content);
            for (var i = 0; i < updates.Count; i++) DrawRow(new Rect(0, i * RowHeight, content.width, RowHeight), updates[i]);
            GUI.EndScrollView();

            GUI.Label(new Rect(area.x, list.yMax + Gap, area.width, NoteHeight()), Note, EditorStyles.wordWrappedLabel);

            var buttons = new Rect(area.x, area.yMax - ButtonHeight, area.width, ButtonHeight);
            if (Button(ref buttons, new GUIContent("Update"))) {
                EditorApplication.delayCall += () => SettingsService.OpenProjectSettings(RootSettingsOverviewProvider.Page);
                Finish();
            }
            if (Button(ref buttons, new GUIContent("Later", "Ask again the next time the Editor opens"))) Finish();
            if (Button(ref buttons, new GUIContent("Skip these versions", "Ask again once a package has a version newer than these"))) {
                PackageUpdateSettings.instance.Skip(updates.Select(update => (update.Package, update.Latest)));
                Finish();
            }
        }

        private static void DrawRow(Rect row, PackageUpdate update) {
            const float linkWidth = 64, versionWidth = 190;
            var open    = new Rect(row.xMax - linkWidth, row.y, linkWidth, row.height);
            var version = new Rect(open.x - versionWidth, row.y, versionWidth, row.height);
            var title   = new Rect(row.x, row.y, version.x - row.x - 4, row.height);
            GUI.Label(title, SettingsLabels.Fit(new GUIContent(update.Title, update.Package), title.width, EditorStyles.label));
            GUI.Label(version, $"{update.Installed} → {update.Latest}{(update.IsMajor ? "  (major)" : "")}");
            if (string.IsNullOrEmpty(update.ChangesUrl)) return;

            EditorGUIUtility.AddCursorRect(open, MouseCursor.Link);
            if (GUI.Button(open, new GUIContent("Changes", update.ChangesUrl), EditorStyles.linkLabel)) Application.OpenURL(update.ChangesUrl);
        }

        private static bool Button(ref Rect row, GUIContent label) {
            var width  = Mathf.Max(90, GUI.skin.button.CalcSize(label).x + 12);
            var button = new Rect(row.xMax - width, row.y, width, row.height);
            row.xMax = button.x - Gap;
            return GUI.Button(button, label);
        }

        private void Finish() {
            Close();
            GUIUtility.ExitGUI();
        }
    }
}