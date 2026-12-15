using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Editor.SearchWindow {
    public abstract partial class SearchWindow {
        private const double MoveDuration = 0.15;

        // How far a press moves before it drags rather than picks.
        private const float DragThreshold = 4f;

        private Func<SearchNode, bool>   canMove;
        private Action<List<SearchNode>> onReordered;

        // The row pressed, on a row that moves: a release without a drag picks it.
        private SearchNode pressed;
        private float      pressedAt;
        private bool       isDragging;
        private float      dragShift;

        // Each row sliding, or held aside while a dragged row passes it, by its node.
        private readonly Dictionary<SearchNode, Slide> slides = new();
        private IVisualElementScheduledItem             slider;

        private sealed class Slide {
            public float  From;
            public float  To;
            public float  Now;
            public double Start;
        }

        /// <summary>
        /// Lets the rows accepted by <paramref name="movable"/> be dragged among each other; the rows between make way.<br/>
        /// On release, <paramref name="reordered"/> receives those nodes in their new order, starting from their tree order, to update the folder's children.<br/>
        /// Each row then slides into its place.<br/>
        /// A click on such a row with no drag picks it as before, as the button comes up rather than as it goes down.<br/>
        /// For a list shown whole, with no search field. Call before <see cref="Show"/>.
        /// </summary>
        protected void AllowReorder(Func<SearchNode, bool> movable, Action<List<SearchNode>> reordered) {
            canMove     = movable;
            onReordered = reordered;
        }

        /// <summary>
        /// Shows the open folder's children in their order now, after a change to it made in place, such as a pick that moves its row: each row slides from where it shows to its new place.
        /// </summary>
        protected void MoveRows() {
            var section = ActiveSection;
            if (!IsOpen || page == null || section is not { IsBuilding: false }) return;

            // Where each row shows now, from the top of the list.
            var shown = new Dictionary<SearchNode, float>();
            for (var i = 0; i < page.Items.Count; i++) shown[page.Items[i]] = page.VisualOf(i) * ItemHeight + ShiftOf(page.Items[i]);

            var selected = TryGetSelected(out var item) ? item : null;
            RefreshSection(section);
            ApplyFilter();
            page.Items.Clear();
            page.Items.AddRange(section.FilteredItems);
            page.SelectedIndex    = selected == null ? -1 : page.Items.IndexOf(selected);
            section.SelectedIndex = page.SelectedIndex;

            slides.Clear();
            var now = EditorApplication.timeSinceStartup;
            for (var i = 0; i < page.Items.Count; i++) {
                if (!shown.TryGetValue(page.Items[i], out var y)) continue;

                var offset = y - page.VisualOf(i) * ItemHeight;
                if (Mathf.Abs(offset) > .01f) slides[page.Items[i]] = new Slide { From = offset, To = 0, Now = offset, Start = now };
            }

            InvalidateColumns(page);
            UpdateColumns(page);
            page.List.RefreshItems();
            StartSliding();
        }

        // How far a row shows from its place: the dragged one where the pointer has it, the others where they slide.
        private float ShiftOf(SearchNode node) {
            if (isDragging && node == pressed) return dragShift;

            return slides.TryGetValue(node, out var slide) ? slide.Now : 0f;
        }

        private void StartSliding() {
            if (!IsOpen) return;
            if (slider != null) {
                slider.Resume();
                return;
            }

            IVisualElementScheduledItem current = null;
            current = Schedule(rootVisualElement, () => {
                if (slider == current) StepSlides(this, current);
            }, repeat: true).Every(0);
            slider = current;

            // Every slide a step on, eased out; a row back in its place is done.
            static void StepSlides(SearchWindow context, IVisualElementScheduledItem current) {
                var now = EditorApplication.timeSinceStartup;
                foreach (var (node, slide) in context.slides.ToList()) {
                    var t = Mathf.Clamp01((float) ((now - slide.Start) / MoveDuration));
                    slide.Now = Mathf.Lerp(slide.From, slide.To, 1f - Mathf.Pow(1f - t, 3f));
                    if (t >= 1f && slide.To == 0f && !(context.isDragging && node == context.pressed)) context.slides.Remove(node);
                }

                context.ApplyShifts();
                var moving = context.slides.Values.Any(slide => slide.Now != slide.To);
                if (!moving && !context.isDragging && context.slider == current) current.Pause();
            }
        }

        private void ApplyShifts() {
            if (page?.List == null) return;

            page.List.Query(className: Uss.Row).ForEach(row => {
                if (row.userData is int index && index < page.Items.Count) row.style.translate = new Translate(0, ShiftOf(page.Items[index]));
            });
        }
    }
}