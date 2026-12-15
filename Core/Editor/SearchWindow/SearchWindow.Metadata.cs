using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Editor.SearchWindow {
    public abstract partial class SearchWindow {
        private const int ColumnRetryLimit = 3;
        private const float MainMinimum = 48f;
        private const float SecondaryFraction = .35f;

        private static void InvalidateColumns(Page owner) {
            if (owner.IsReleased) return;
            owner.Window.PauseScheduled(owner.ColumnRetry);
            owner.ColumnRetry = null;
            owner.ColumnAttempts = 0;
            owner.ColumnsMeasured = owner.ColumnsStyled = false;
        }

        // Measure the page, including virtualized items, before the list binds its first rows.
        // Fixed end slots keep metadata aligned even when only some rows have an arrow, action or grip.
        private static void UpdateColumns(Page owner) {
            if (owner.IsReleased || owner.Window == null || !owner.Window.IsOpen) return;
            var sample = owner.List.Q(className: Uss.Row);
            var styleReady = sample?.panel != null && sample[3].resolvedStyle.fontSize > 0f;
            var styled = styleReady;
            RefreshColumnFonts(owner, sample);
            if (!owner.ColumnsMeasured || !owner.ColumnsStyled && styled && owner.ColumnAttempts < ColumnRetryLimit) {
                owner.ColumnAttempts++;
                var style = new GUIStyle { font = EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector).font, fontSize = 10, richText = false };
                owner.HasMetadata = owner.Items.Exists(item => !string.IsNullOrEmpty(item.SecondaryLabel) || !string.IsNullOrEmpty(item.BadgeLabel));
                owner.ShowsArrows = owner.Items.Exists(item => item.HasChildren || item.HasNextStep);
                owner.SecondaryWidth = owner.BadgeWidth = owner.ActionWidth = owner.GripWidth = 0f;
                foreach (var item in owner.Items) {
                    if (!string.IsNullOrEmpty(item.SecondaryLabel)) owner.SecondaryWidth = Mathf.Max(owner.SecondaryWidth, Measure(styled ? (TextElement)sample[2] : null, style, item.SecondaryLabel, ref styled) + 6f);
                    if (!string.IsNullOrEmpty(item.BadgeLabel)) owner.BadgeWidth = Mathf.Max(owner.BadgeWidth, Measure(styled ? (TextElement)sample[3] : null, style, item.BadgeLabel, ref styled) + 12f);
                    if (item.ActionLabel != null) owner.ActionWidth = Mathf.Max(owner.ActionWidth, Measure(styled ? (TextElement)sample[5] : null, style, item.ActionLabel, ref styled) + 20f);
                    if (owner.Movable(item)) owner.GripWidth = 20f;
                }

                owner.ColumnsMeasured = true;
                owner.ColumnsStyled = styled;
            }

            // Wait for the font watcher or geometry when the attached sample has no usable style.
            if (!owner.ColumnsStyled && styleReady && owner.ColumnRetry == null && owner.ColumnAttempts < ColumnRetryLimit) {
                IVisualElementScheduledItem retry = null;
                retry = owner.Window.Schedule(owner.List, () => {
                    if (owner.ColumnRetry != retry) return;
                    owner.ColumnRetry = null;
                    UpdateColumns(owner);
                }).StartingIn(1);
                owner.ColumnRetry = retry;
            }

            foreach (var row in owner.List.Query<VisualElement>(className: Uss.Row).ToList()) ApplyColumns(owner, row);

            static float Measure(TextElement label, GUIStyle style, string text, ref bool styled) {
                var size = label != null
                    ? label.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x
                    : style.CalcSize(new GUIContent(text)).x;
                if (float.IsNaN(size) || float.IsInfinity(size)) {
                    styled = false;
                    size = style.CalcSize(new GUIContent(text)).x * 1.15f;
                }
                if (float.IsNaN(size) || float.IsInfinity(size)) size = text.Length * 10f;
                // The layout rounds to device pixels; keep a point beyond the measured glyphs.
                return Mathf.Ceil(size) + 1f;
            }
        }

        // A font can change without changing the row's fixed geometry. The watcher only
        // compares the three realized styles; it never scans or restyles an unchanged page.
        private static bool RefreshColumnFonts(Page owner, VisualElement sample) {
            if (sample?.panel == null) return false;

            var secondaryFont = FontOf(sample[2]);
            var badgeFont = FontOf(sample[3]);
            var actionFont = FontOf(sample[5]);
            if (owner.SecondaryFont == secondaryFont && owner.BadgeFont == badgeFont && owner.ActionFont == actionFont) return false;

            InvalidateColumns(owner);
            owner.SecondaryFont = secondaryFont;
            owner.BadgeFont = badgeFont;
            owner.ActionFont = actionFont;
            return true;

            static (Font, FontDefinition, float, FontStyle) FontOf(VisualElement element) {
                var style = element.resolvedStyle;
                return (style.unityFont, style.unityFontDefinition, style.fontSize, style.unityFontStyleAndWeight);
            }

        }

        private static void ApplyColumns(Page owner, VisualElement row) {
            var width = owner.List.Q<ScrollView>().contentViewport.resolvedStyle.width;
            if (float.IsNaN(width)) width = 0f;
            var fixedWidth = 4f + (owner.ShowsIcons ? 18f : 0f) + owner.BadgeWidth + owner.ActionWidth + owner.GripWidth + (owner.ShowsArrows ? 14f : 0f);
            var secondary = Mathf.Max(0f, Mathf.Min(owner.SecondaryWidth, width * SecondaryFraction, width - fixedWidth - MainMinimum));
            row[1].style.minWidth = owner.HasMetadata ? MainMinimum : 0f;
            SetColumn(row[2], secondary, owner.SecondaryWidth > 0f);
            SetColumn(row[3], owner.BadgeWidth, owner.BadgeWidth > 0f);
            row[3].style.visibility = string.IsNullOrEmpty(((Label)row[3]).text) ? Visibility.Hidden : Visibility.Visible;
            row[5].style.width = StyleKeyword.Auto;
            row[5].style.visibility = Visibility.Visible;
            row[6].style.width = StyleKeyword.Null;
            if (!owner.HasMetadata) return;

            row[4].style.display = owner.ShowsArrows ? DisplayStyle.Flex : DisplayStyle.None;
            row[5].style.width = owner.ActionWidth > 0f ? owner.ActionWidth - 6f : StyleKeyword.Auto;
            row[5].style.display = owner.ActionWidth > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            row[5].style.visibility = string.IsNullOrEmpty(((Button)row[5]).text) ? Visibility.Hidden : Visibility.Visible;
            SetColumn(row[6], owner.GripWidth, owner.GripWidth > 0f);

            static void SetColumn(VisualElement element, float size, bool visible) {
                element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                element.style.width = size;
            }
        }
    }
}