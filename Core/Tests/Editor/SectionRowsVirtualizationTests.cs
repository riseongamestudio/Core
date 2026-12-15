using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Utility.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Utility.Tests {
    public sealed class SectionRowsVirtualizationTests {
        [TestCase(0, 0, 260, 0, 0)]
        [TestCase(408, 0, 260, 0, 13)]
        [TestCase(408, 2200, 260, 99, 113)]
        [TestCase(408, 100000, 260, 395, 408)]
        [TestCase(3, 100000, 260, 0, 3)]
        public void RangeIncludesPartialRowsAndClampsAfterFiltering(int count, float scroll, float viewport, int first, int end) {
            SectionRows.FixedRange(count, scroll, viewport, 22, out var actualFirst, out var actualEnd);
            Assert.That(actualFirst, Is.EqualTo(first));
            Assert.That(actualEnd, Is.EqualTo(end));
        }

        [Test]
        public void RangeRejectsInvalidHeightsAndHandlesNonfiniteScroll() {
            Assert.Throws<ArgumentOutOfRangeException>(() => SectionRows.FixedRange(1, 0, 260, 0, out _, out _));
            SectionRows.FixedRange(408, float.NaN, 260, 22, out var first, out var end);
            Assert.That(first, Is.Zero); Assert.That(end, Is.EqualTo(13));
        }

        [UnityTest]
        public IEnumerator LongListOnlyDrawsVisibleLabelsAndKeepsFollowingKeyboardControlStable() {
            using var fixture = new Fixture(); var window = fixture.Window;
            yield return window.Paint();
            var firstControl = window.FollowingControl;
            Assert.That(window.Drawn.Count, Is.InRange(12, 16));
            Assert.That(window.Drawn.First(), Is.EqualTo(0));
            window.AssertGeometry();
            window.Scroll = new Vector2(0, 2200);
            yield return window.Paint();
            Assert.That(window.Drawn.Count, Is.InRange(12, 16));
            Assert.That(window.Drawn.First(), Is.GreaterThan(90));
            window.AssertGeometry();
            Assert.That(window.FollowingControl, Is.EqualTo(firstControl), "Scrolling must not steal focus from fields after the list.");
            window.Scroll = new Vector2(0, 100000);
            yield return window.Paint();
            Assert.That(window.Drawn.Last(), Is.EqualTo(407));
            Assert.That(window.FollowingControl, Is.EqualTo(firstControl));
            window.Count = 3;
            yield return window.Paint();
            Assert.That(window.Scroll.y, Is.Zero);
            Assert.That(window.Drawn, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [UnityTest]
        public IEnumerator SelectionRemoveAndDisabledRowsUseAbsoluteIndices() {
            using var fixture = new Fixture(); var window = fixture.Window;
            window.Scroll = new Vector2(0, 2200);
            yield return window.Paint();
            var index = window.Drawn[3];
            window.Click(window.Points[index]);
            yield return window.Paint();
            Assert.That(window.Selected, Is.EqualTo(index));
            window.Enabled = false;
            window.Click(window.Removes[index]);
            yield return window.Paint();
            Assert.That(window.Removed, Is.EqualTo(-1));
            window.Enabled = true;
            window.Click(window.Removes[index]);
            yield return window.Paint();
            Assert.That(window.Removed, Is.EqualTo(index));
        }

        [UnityTest]
        public IEnumerator ScrollWhileRemoveIsPressedCannotDeleteAnotherRow() {
            using var fixture = new Fixture(); var window = fixture.Window;
            yield return window.Paint();
            var point = window.Removes[4];
            window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = point });
            window.Scroll = new Vector2(0, 2200);
            yield return window.Paint();
            window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = point });
            yield return window.Paint();
            Assert.That(window.Removed, Is.EqualTo(-1), "The original pressed row left the pointer; no newly visible row owns the release.");
        }

        [UnityTest]
        public IEnumerator DragKeepsExistingSharedMoveBehaviorAndEmptyRowsRemainUsable() {
            using var fixture = new Fixture(); var window = fixture.Window;
            yield return window.Paint();
            var start = window.Handles[2]; var target = window.Handles[6];
            window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = start });
            yield return window.Paint();
            window.SendEvent(new Event { type = EventType.MouseDrag, button = 0, mousePosition = target });
            yield return window.Paint();
            window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = target });
            yield return window.Paint();
            Assert.That(window.MovedFrom, Is.EqualTo(2));
            Assert.That(window.MovedTo, Is.EqualTo(6));
            window.Count = 0;
            yield return window.Paint();
            Assert.That(window.Drawn.Count, Is.Zero);
            window.Count = 1;
            yield return window.Paint();
            Assert.That(window.Drawn, Is.EqualTo(new[] { 0 }));
        }

        private sealed class Fixture : IDisposable {
            internal readonly SectionRowsVirtualizationWindow Window = ScriptableObject.CreateInstance<SectionRowsVirtualizationWindow>();
            internal Fixture() { Window.position = new Rect(-30000, -30000, 480, 600); Window.ShowPopup(); }
            public void Dispose() => Window.Close();
        }
    }

    internal sealed class SectionRowsVirtualizationWindow : EditorWindow {
        private readonly SectionRows rows = new();
        internal readonly List<int> Drawn = new();
        internal readonly Dictionary<int, Vector2> Points = new(), Removes = new(), Handles = new();
        private readonly Dictionary<int, Rect> contentRects = new();
        internal Vector2 Scroll;
        internal bool Enabled = true;
        internal int Count = 408, Selected = -1, Removed = -1, MovedFrom = -1, MovedTo = -1, FollowingControl, Repaints;
        private void OnGUI() {
            if (Event.current.type == EventType.Repaint) { Drawn.Clear(); Points.Clear(); Removes.Clear(); Handles.Clear(); contentRects.Clear(); }
            using (new EditorGUI.DisabledScope(!Enabled))
            using (new Section("Rows", padded: false)) {
                rows.DrawFixedScroll(Count, ref Scroll, 260, index => {
                    EditorGUILayout.LabelField("Text key " + index);
                    if (Event.current.type != EventType.Repaint) return;
                    Drawn.Add(index);
                    var rect = GUILayoutUtility.GetLastRect();
                    contentRects[index] = rect;
                    Points[index] = Local(rect.center);
                    Handles[index] = Local(new Vector2(rect.xMin - Section.ButtonWidth / 2, rect.center.y));
                    Removes[index] = Local(new Vector2(rect.xMax + Section.ButtonWidth / 2, rect.center.y));
                }, "No keys", (from, to) => { MovedFrom = from; MovedTo = to; }, index => Removed = index,
                isSelected: index => Selected == index, select: (index, _) => Selected = index);
            }
            FollowingControl = GUIUtility.GetControlID("Following keyboard field".GetHashCode(), FocusType.Keyboard);
            EditorGUILayout.TextField("Following field", "Keyboard/Undo stay outside the label list");
            if (Event.current.type == EventType.Repaint) Repaints++;
        }
        private Vector2 Local(Vector2 point) => GUIUtility.GUIToScreenPoint(point) - position.position;
        internal void AssertGeometry() {
            var bounds = (List<Rect>)typeof(SectionRows).GetField("itemRects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(rows);
            foreach (var index in Drawn) {
                Assert.That(contentRects[index].yMin, Is.EqualTo(bounds[index].yMin + Section.RowPadding).Within(.1f), "Virtual spacer height must equal the existing shared row height.");
                Assert.That(contentRects[index].yMax, Is.EqualTo(bounds[index].yMax - Section.RowPadding).Within(.1f));
            }
        }
        internal void Click(Vector2 point) {
            SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = point });
            SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = point });
        }
        internal IEnumerator Paint() {
            // A repaint request must get a fresh Layout before observing the slice.
            var before = Repaints;
            for (var frame = 0; frame < 60 && Repaints < before + 2; frame++) { Repaint(); yield return null; }
            Assert.That(Repaints, Is.GreaterThan(before));
        }
    }
}