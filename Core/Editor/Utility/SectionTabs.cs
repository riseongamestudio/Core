using System;
using System.Collections.Generic;
using System.Linq;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Utility.Editor {
    /// <summary>
    /// Tabs across an unpadded <see cref="Section"/>, drawn as Unity draws a settings page's platform tabs: the selected tab in the page's color, opening into it, the others darker and closed off by a line.<br/>
    /// A tab not selected lights under the mouse; the selected one stays as it is, as Unity's do.<br/>
    /// A switch slides the pages sideways and eases the height between them, as Odin's tab groups do, repainting every frame of it on any window.<br/>
    /// The pages meet the tabs and the section's border: no margin above, below or inside them.
    /// </summary>
    /// <example><code>
    /// tabs ??= new SectionTabs(new[] { "Android", "iOS" }, 0);
    /// tabs.Draw(page => DrawPlatform(page));
    /// </code></example>
    public sealed class SectionTabs {
        // Material's medium duration: a settings window repaints at about 20 frames a second, too few for Odin's 0.13 s slide to show.
        private const float Duration = 0.25f;

        private static GUIStyle label;

        private readonly string[] labels;
        private readonly float[] heights;
        private readonly bool[]  lit;

        // The tabs' width at the last repaint: a slide lays its pages out at it, the same in every event of a frame.
        private float width = 1;
        private int previous  = -1;
        private int requested = -1;
        private double started = -1;
        private float progress = 1;

        /// <summary>The selected tab, the one a slide ends on.</summary>
        public int Current { get; private set; }

        public SectionTabs(IReadOnlyList<string> labels, int current) {
            this.labels = labels.ToArray();
            heights     = new float[this.labels.Length];
            lit         = new bool[this.labels.Length];
            Current     = current;
        }

        /// <summary>
        /// Draws the tabs and the selected page, or both pages while one slides out for the other.<br/>
        /// <paramref name="drawPage"/> draws, with layout, the page at the index it gets.
        /// </summary>
        public void Draw(Action<int> drawPage) {
            // The state changes only at layout, so every event of a frame lays out the same controls.
            if (Event.current.type is EventType.Layout) Advance(this);

            var row = LayoutTabs(this);
            if (previous < 0) DrawPage(this, Current, drawPage);
            else DrawSlide(this, drawPage);

            if (Event.current.type is EventType.Repaint) PaintTabs(this, row);

            static void DrawSlide(SectionTabs context, Action<int> drawPage) {
                RepaintUtility.Request();
                if (Event.current.type is EventType.Repaint && context.started < 0) context.started = EditorApplication.timeSinceStartup;
                // Ease-out quad: at the window's few frames a cubic covers most of the way in the first one and reads as a jump.
                var eased  = 1 - (1 - context.progress) * (1 - context.progress);
                var target = context.heights[context.Current] > 0 ? context.heights[context.Current] : context.heights[context.previous];
                var height = Mathf.Lerp(context.heights[context.previous], target, eased);

                // Both pages side by side in a scroll view without bars, which clips them and lays them out as any other
                // controls; the scroll moves from one page to the other. The page on the left is the lower tab's.
                var forward = context.Current > context.previous;
                var scroll  = new Vector2((forward ? eased : 1 - eased) * context.width, 0);
                GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUIStyle.none, GUIStyle.none, GUILayout.Height(Mathf.Ceil(height)));
                GUILayout.BeginHorizontal(GUILayout.Width(context.width * 2));
                DrawSliding(context, forward ? context.previous : context.Current, drawPage);
                DrawSliding(context, forward ? context.Current : context.previous, drawPage);
                GUILayout.EndHorizontal();
                GUILayout.EndScrollView();

                // A page as wide as the tabs, at the top of the scroll view, as tall as it needs.
                static void DrawSliding(SectionTabs context, int index, Action<int> drawPage) {
                    GUILayout.BeginVertical(GUILayout.Width(context.width));
                    DrawPage(                    context, index, drawPage);
                    GUILayout.EndVertical();
                }
            }

            static void Advance(SectionTabs context) {
                if (context.requested >= 0) {
                    context.previous  = context.Current;
                    context.Current   = context.requested;
                    context.requested = -1;
                    context.started   = -1;
                    context.progress  = 0;
                }

                // The clock starts with the first frame shown: a window may repaint well after the click, and the slide would be over unseen.
                if (context.previous < 0 || context.started < 0) return;

                context.progress = Mathf.Clamp01((float) ((EditorApplication.timeSinceStartup - context.started) / Duration));
                if (context.progress >= 1) context.previous = -1;
            }

            // The tabs' row and their clicks; what is lit is kept for the paint.
            static Rect LayoutTabs(SectionTabs context) {
                // As tall as the section's bar shows less the line under it, in whole points as the rest of the layout.
                var row = GUILayoutUtility.GetRect(0, Section.Height - 1, GUILayout.ExpandWidth(true));
                if (Event.current.type is EventType.Repaint) context.width = row.width;

                for (var i = 0; i < context.labels.Length; i++) {
                    var cell = Cell(context, row, i);
                    context.lit[i] = HoverUtility.Track(cell);
                    if (Event.current.type is not EventType.MouseDown || Event.current.button is not 0 || !cell.Contains(Event.current.mousePosition)) continue;

                    if (i != context.Selected) context.requested = i;
                    Event.current.Use();
                    RepaintUtility.Request();
                }

                return row;
            }

            static void PaintTabs(SectionTabs context, Rect row) {
                label ??= new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Ellipsis };
                for (var i = 0; i < context.labels.Length; i++) DrawTab(Cell(context, row, i), context.labels[i], i == context.Selected, context.lit[i], i < context.labels.Length - 1);

                // The selected tab paints nothing, so it is the color of the box under it, as its page is: it opens onto the page whatever skin or content.
                // The others shade it.
                static void DrawTab(Rect cell, string text, bool on, bool lit, bool divided) {
                    if (!on) EditorGUI.DrawRect(cell, lit ? new Color(0, 0, 0, shade.a / 2) : shade);

                    // The others close off from the page; a line parts each tab from the next.
                    var line = SirenixGUIStyles.BorderColor;
                    var pixel = PixelUtility.Pixel;
                    if (!on) EditorGUI.DrawRect(new Rect(cell.x, cell.yMax - pixel, cell.width, pixel), line);
                    if (divided) EditorGUI.DrawRect(new Rect(cell.xMax - pixel, cell.y, pixel, cell.height), line);

                    label.Draw(cell, new GUIContent(text), false, false, false, false);
                }
            }

            // Edges on the pixel grid, so neighboring tabs neither overlap nor leave a gap.
            static Rect Cell(SectionTabs context, Rect row, int index) {
                var x0 = PixelUtility.SnapX(row.x + row.width * index / context.labels.Length);
                var x1 = PixelUtility.SnapX(row.x + row.width * (index + 1) / context.labels.Length);
                return PixelUtility.Snap(new Rect(x0, row.y, x1 - x0, row.height));
            }

            static void DrawPage(SectionTabs context, int index, Action<int> drawPage) {
                var repaint = Event.current.type is EventType.Repaint;
                var page    = EditorGUILayout.BeginVertical();
                drawPage(index);
                EditorGUILayout.EndVertical();
                if (repaint) context.heights[index] = page.height;
            }
        }

        // The others' darkening, from the tabs of Unity's Player page: 53 beside a page of 65; half of it under the mouse.
        private static readonly Color shade = new(0, 0, 0, 0.27f);

        private int Selected => requested >= 0 ? requested : Current;

    }
}