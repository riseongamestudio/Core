using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Utility.UI.Tests.EditMode {
    public class SafeAreaTests {
        public static IEnumerable<TestCaseData> Devices() {
            // Synthetic rectangular insets, not vendor device measurements.
            yield return new TestCaseData(1170, 2532, new Rect(0, 102, 1170, 2289)).SetName("Notch_Portrait");
            yield return new TestCaseData(1179, 2556, new Rect(0, 102, 1179, 2277)).SetName("DynamicIsland_Portrait");
            yield return new TestCaseData(1080, 2400, new Rect(0, 60, 1080, 2250)).SetName("PunchHole_Portrait");
            yield return new TestCaseData(2532, 1170, new Rect(141, 63, 2250, 1107)).SetName("Notch_Landscape");
            yield return new TestCaseData(2556, 1179, new Rect(177, 63, 2202, 1116)).SetName("DynamicIsland_Landscape");
            yield return new TestCaseData(2400, 1080, new Rect(90, 0, 2250, 1080)).SetName("PunchHole_Landscape");
            yield return new TestCaseData(1080, 1920, new Rect(0, 0, 1080, 1920)).SetName("FullScreen");
        }

        [TestCaseSource(nameof(Devices))]
        public void NormalizesDeviceInsets(int width, int height, Rect safe) {
            using var rig = new SafeAreaRig();
            rig.Area.Size = new Vector2Int(width, height);
            rig.Area.Safe = safe;
            rig.Area.Orientation = width > height ? ScreenOrientation.LandscapeLeft : ScreenOrientation.Portrait;
            rig.Area.Tick();
            SafeAreaRig.AssertAnchors(rig.Area, safe.xMin / width, safe.yMin / height, safe.xMax / width, safe.yMax / height);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
        [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(11)]
        [TestCase(12)] [TestCase(13)] [TestCase(14)] [TestCase(15)]
        public void EveryEdgeCombination(int flags) {
            using var rig = new SafeAreaRig();
            rig.Area.Size = new Vector2Int(1000, 2000);
            rig.Area.Safe = Rect.MinMaxRect(40, 100, 940, 1800);
            rig.Area.Edges = (SafeArea.SafeAreaMode)flags;
            rig.Area.Tick();
            SafeAreaRig.AssertAnchors(rig.Area, (flags & 8) is not 0 ? .04f : 0,
                (flags & 4) is not 0 ? .05f : 0, (flags & 2) is not 0 ? .94f : 1, (flags & 1) is not 0 ? .9f : 1);
        }

        [TestCase(-.25f, 0f, SafeArea.SafeAreaMode.Top)]
        [TestCase(.25f, 0f, SafeArea.SafeAreaMode.Top)]
        [TestCase(0f, -.25f, SafeArea.SafeAreaMode.Top)]
        [TestCase(0f, .25f, SafeArea.SafeAreaMode.Top)]
        [TestCase(-.25f, 0f, (SafeArea.SafeAreaMode)0)]
        [TestCase(.25f, 0f, (SafeArea.SafeAreaMode)0)]
        [TestCase(0f, -.25f, (SafeArea.SafeAreaMode)0)]
        [TestCase(0f, .25f, (SafeArea.SafeAreaMode)0)]
        public void DisabledEdgesFollowSlidingParent(float x, float y, SafeArea.SafeAreaMode edges) {
            using var rig = new SafeAreaRig();
            rig.Area.enabled = false;
            var panel = (RectTransform)rig.Area.transform;
            var root = (RectTransform)rig.Root.transform;
            panel.anchoredPosition = new Vector2(root.rect.width * x, root.rect.height * y);
            var child = SafeAreaRig.Add(panel);
            child.Edges = edges;
            child.Tick();
            float top = edges is SafeArea.SafeAreaMode.Top ? Mathf.Clamp01(2450f / 2600 - y) : 1;
            SafeAreaRig.AssertAnchors(child, 0, 0, 1, top);
            SafeAreaRig.AssertBounds(child, root, Rect.MinMaxRect(x, y, x + 1, y + top));
        }

        [TestCase(-.25f)]
        [TestCase(.25f)]
        public void AlignmentMirrorsEnabledEdgesOnSlidingParent(float shift) {
            using var rig = new SafeAreaRig();
            rig.Area.enabled = false;
            var panel = (RectTransform)rig.Area.transform;
            var root = (RectTransform)rig.Root.transform;
            panel.anchoredPosition = new Vector2(root.rect.width * shift, root.rect.height * shift);
            var child = SafeAreaRig.Add(panel);
            child.Size = new Vector2Int(1000, 2000);
            child.Safe = Rect.MinMaxRect(40, 100, 940, 1800);
            child.Edges = SafeArea.SafeAreaMode.Right;
            child.Alignment = SafeArea.AlignmentMode.CenterHorizontally;
            child.Tick();
            SafeAreaRig.AssertAnchors(child, Mathf.Clamp01(.06f - shift), 0, Mathf.Clamp01(.94f - shift), 1);
        }

        [TestCase(-.25f)]
        [TestCase(.25f)]
        public void ConsumedEdgesFollowMovingBridgeWhileRemainingEdgeUsesScreen(float shift) {
            using var rig = new SafeAreaRig();
            rig.Area.Edges = SafeArea.SafeAreaMode.Top;
            rig.Area.Alignment = SafeArea.AlignmentMode.CenterVertically;
            rig.Area.Tick();
            var bridge = new GameObject("Moving bridge", typeof(RectTransform));
            var rect = (RectTransform)bridge.transform;
            rect.SetParent(rig.Area.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = new Vector2(rect.rect.width * shift, rect.rect.height * shift);
            var child = SafeAreaRig.Add(rect);
            child.Edges = SafeArea.SafeAreaMode.Top | SafeArea.SafeAreaMode.Bottom | SafeArea.SafeAreaMode.Right;
            child.Tick();
            SafeAreaRig.AssertAnchors(child, 0, 0, Mathf.Clamp01(1 - shift), 1);
        }

        [Test]
        public void UnityFindsInternalRaycastBlockerEditor() {
            var obj = new GameObject("Blocker", typeof(RectTransform), typeof(RaycastBlocker));
            UnityEditor.Editor editor = null;
            try {
                editor = UnityEditor.Editor.CreateEditor(obj.GetComponent<RaycastBlocker>());
                Assert.That(editor.GetType().FullName, Is.EqualTo("RiseOn.Utility.UI.Editor.RaycastBlockerEditor"));
                Assert.That(editor.GetType().IsPublic, Is.False);
            }
            finally {
                UnityEngine.Object.DestroyImmediate(editor);
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void DefaultsAndSerializationMatchMigrationContract() {
            using var rig = new SafeAreaRig();
            var obj = new GameObject("Defaults", typeof(RectTransform));
            try {
                obj.transform.SetParent(rig.Root.transform, false);
                var area = obj.AddComponent<SafeArea>();
                Assert.That((int)area.Edges, Is.Zero);
                Assert.That((int)area.Alignment, Is.Zero);
                Assert.That(area.ReferenceOrientation, Is.EqualTo(ScreenOrientation.Portrait));
                var data = new SerializedObject(area);
                Assert.That(data.FindProperty("edges"), Is.Not.Null);
                Assert.That(data.FindProperty("alignment"), Is.Not.Null);
                Assert.That(data.FindProperty("referenceOrientation"), Is.Not.Null);
                Assert.Throws<ArgumentOutOfRangeException>(() => area.ReferenceOrientation = ScreenOrientation.AutoRotation);
                data.FindProperty("edges").intValue = 1;
                data.ApplyModifiedProperties();
                Assert.That(area.Edges, Is.EqualTo(SafeArea.SafeAreaMode.Top));
                Undo.PerformUndo();
                Assert.That((int)area.Edges, Is.Zero);
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        [TestCase(ScreenOrientation.Portrait, SafeArea.SafeAreaMode.Top)]
        [TestCase(ScreenOrientation.LandscapeLeft, SafeArea.SafeAreaMode.Left)]
        [TestCase(ScreenOrientation.PortraitUpsideDown, SafeArea.SafeAreaMode.Bottom)]
        [TestCase(ScreenOrientation.LandscapeRight, SafeArea.SafeAreaMode.Right)]
        public void RemapsReferenceTop(ScreenOrientation orientation, SafeArea.SafeAreaMode expected) {
            using var rig = new SafeAreaRig();
            rig.Area.Orientation = orientation;
            rig.Area.Edges = SafeArea.SafeAreaMode.Top;
            Assert.That(rig.Area.GetReferenceOrientationMappedDirection(SafeArea.SafeAreaMode.Top), Is.EqualTo(expected));
            Assert.That(rig.Area.RespectSafeAreaScreenTop, Is.EqualTo(expected is SafeArea.SafeAreaMode.Top));
            Assert.That(rig.Area.RespectSafeAreaScreenBottom, Is.EqualTo(expected is SafeArea.SafeAreaMode.Bottom));
            Assert.That(rig.Area.RespectSafeAreaScreenLeft, Is.EqualTo(expected is SafeArea.SafeAreaMode.Left));
            Assert.That(rig.Area.RespectSafeAreaScreenRight, Is.EqualTo(expected is SafeArea.SafeAreaMode.Right));
            rig.Area.ReferenceOrientation = orientation;
            Assert.That(rig.Area.GetReferenceOrientationMappedDirection(SafeArea.SafeAreaMode.Top), Is.EqualTo(SafeArea.SafeAreaMode.Top));
        }

        [TestCase(ScreenOrientation.Portrait, .06f, 0f, .94f, 1f)]
        [TestCase(ScreenOrientation.LandscapeLeft, 0f, .1f, 1f, .9f)]
        public void MirrorsSelectedInsetsAndRotatesAlignment(ScreenOrientation orientation, float left, float bottom, float right, float top) {
            using var rig = new SafeAreaRig();
            rig.Area.Size = new Vector2Int(1000, 2000);
            rig.Area.Safe = Rect.MinMaxRect(40, 100, 940, 1800);
            rig.Area.Orientation = orientation;
            rig.Area.Edges = SafeArea.SafeAreaMode.Left | SafeArea.SafeAreaMode.Right;
            rig.Area.Alignment = SafeArea.AlignmentMode.CenterHorizontally;
            rig.Area.Tick();
            SafeAreaRig.AssertAnchors(rig.Area, left, bottom, right, top);
        }

        [Test]
        public void PollsInspectorChangesResizeAndSameSizeHalfTurn() {
            using var rig = new SafeAreaRig();
            var a = rig.Area;
            a.Edges = SafeArea.SafeAreaMode.Top;
            a.Tick();
            SafeAreaRig.AssertAnchors(a, 0, 0, 1, 2450f / 2600);
            a.Orientation = ScreenOrientation.PortraitUpsideDown;
            a.Tick();
            SafeAreaRig.AssertAnchors(a, 0, 100f / 2600, 1, 1);
            a.Size = new Vector2Int(600, 1000);
            a.Safe = new Rect(0, 50, 600, 850);
            a.Tick();
            SafeAreaRig.AssertAnchors(a, 0, .05f, 1, 1);
            a.Edges = SafeAreaRig.All;
            a.Tick();
            SafeAreaRig.AssertAnchors(a, 0, .05f, 1, .9f);
            a.Safe = new Rect(0, 20, 600, 900);
            a.Tick();
            SafeAreaRig.AssertAnchors(a, 0, .02f, 1, .92f);
        }

        [Test]
        public void InvalidInitializationRetriesAndRepairsDrivenValues() {
            using var rig = new SafeAreaRig();
            rig.Area.Size = Vector2Int.zero;
            rig.Area.Tick();
            rig.Area.Size = new Vector2Int(1200, 2600);
            rig.Area.Safe = Rect.zero;
            rig.Area.Tick();
            rig.Area.Safe = new Rect(0, 100, 1200, 2350);
            rig.Area.Tick();
            var rect = (RectTransform)rig.Area.transform;
            rect.anchorMin = new Vector2(float.NaN, 0);
            rect.offsetMax = Vector2.one * 20;
            rig.Area.Tick();
            SafeAreaRig.AssertAnchors(rig.Area, 0, 100f / 2600, 1, 2450f / 2600);
            Assert.That(rect.drivenByObject, Is.EqualTo(rig.Area));
            rig.Area.enabled = false;
            Assert.That(rect.drivenByObject, Is.Null);
            rig.Area.enabled = true;
            rig.Area.Tick();
            Assert.That(rect.drivenByObject, Is.EqualTo(rig.Area));
        }

        [Test]
        public void NestedPartialPoliciesUseRemainingParentSpaceAndReparent() {
            using var rig = new SafeAreaRig();
            rig.Area.Edges = SafeArea.SafeAreaMode.Top;
            var child = SafeAreaRig.Add((RectTransform)rig.Area.transform);
            child.Edges = SafeAreaRig.All;
            child.Tick(); // Deliberately tick the descendant first.
            SafeAreaRig.AssertAnchors(child, 0, 100f / 2450, 1, 1);
            var grandchild = SafeAreaRig.Add((RectTransform)child.transform);
            grandchild.Edges = SafeAreaRig.All;
            grandchild.Tick();
            SafeAreaRig.AssertAnchors(grandchild, 0, 0, 1, 1);
            SafeAreaRig.AssertBounds(grandchild, (RectTransform)rig.Root.transform, Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
            child.transform.SetParent(rig.Root.transform, false);
            child.Tick();
            SafeAreaRig.AssertAnchors(child, 0, 100f / 2600, 1, 2450f / 2600);
            rig.Area.Edges = SafeAreaRig.All;
            child.transform.SetParent(rig.Area.transform, false);
            child.Tick();
            SafeAreaRig.AssertAnchors(child, 0, 0, 1, 1);
            rig.Area.enabled = false;
            child.Tick();
            SafeAreaRig.AssertBounds(child, (RectTransform)rig.Root.transform, Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
        }

        [Test]
        public void SymmetryIsConsumedThroughStretchedIntermediateAndChangesAtRuntime() {
            using var rig = new SafeAreaRig();
            rig.Area.Edges = SafeArea.SafeAreaMode.Top;
            rig.Area.Alignment = SafeArea.AlignmentMode.CenterVertically;
            var bridge = new GameObject("Bridge", typeof(RectTransform));
            var rect = (RectTransform)bridge.transform;
            rect.SetParent(rig.Area.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var child = SafeAreaRig.Add(rect);
            child.Edges = SafeAreaRig.All;
            child.Tick();
            SafeAreaRig.AssertAnchors(child, 0, 0, 1, 1);
            SafeAreaRig.AssertBounds(child, (RectTransform)rig.Root.transform, Rect.MinMaxRect(0, 150f / 2600, 1, 2450f / 2600));
            rig.Area.Alignment = 0;
            child.Tick();
            SafeAreaRig.AssertBounds(child, (RectTransform)rig.Root.transform, Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
        }

        [TestCase(ScreenOrientation.Portrait)]
        [TestCase(ScreenOrientation.LandscapeLeft)]
        [TestCase(ScreenOrientation.PortraitUpsideDown)]
        [TestCase(ScreenOrientation.LandscapeRight)]
        public void NestedConsumptionUsesScreenEdgesAcrossOrientations(ScreenOrientation orientation) {
            using var rig = new SafeAreaRig();
            rig.Area.Edges = SafeArea.SafeAreaMode.Top;
            rig.Area.Size = new Vector2Int(1000, 2000);
            rig.Area.Safe = Rect.MinMaxRect(40, 100, 940, 1800);
            rig.Area.Orientation = orientation;
            var child = SafeAreaRig.Add((RectTransform)rig.Area.transform);
            child.Edges = SafeAreaRig.All;
            child.Size = rig.Area.Size;
            child.Safe = rig.Area.Safe;
            child.Orientation = orientation;
            child.ReferenceOrientation = ScreenOrientation.LandscapeRight;
            child.Tick();
            SafeAreaRig.AssertBounds(child, (RectTransform)rig.Root.transform, Rect.MinMaxRect(.04f, .05f, .94f, .9f));
        }

        [TestCase((ScreenOrientation)0, 1000, 2000, SafeArea.SafeAreaMode.Top)]
        [TestCase(ScreenOrientation.AutoRotation, 2000, 1000, SafeArea.SafeAreaMode.Left)]
        public void ResolvesNonFixedDesktopOrientation(ScreenOrientation orientation, int width, int height, SafeArea.SafeAreaMode expected) {
            using var rig = new SafeAreaRig();
            rig.Area.Orientation = orientation;
            rig.Area.Size = new Vector2Int(width, height);
            Assert.That(rig.Area.GetReferenceOrientationMappedDirection(SafeArea.SafeAreaMode.Top), Is.EqualTo(expected));
        }

        [Test]
        public void DeepHierarchyRefreshesEachAncestorOnce() {
            using var rig = new SafeAreaRig();
            var areas = new SimulatedSafeArea[8];
            areas[0] = rig.Area;
            for (int i = 1; i < areas.Length; i++) {
                areas[i] = SafeAreaRig.Add((RectTransform)areas[i - 1].transform);
                areas[i].Edges = SafeAreaRig.All;
            }
            foreach (var area in areas) area.Reads = 0;
            areas[areas.Length - 1].Tick();
            int reads = 0;
            foreach (var area in areas) reads += area.Reads;
            Assert.That(reads, Is.EqualTo(areas.Length * 2));
            SafeAreaRig.AssertAnchors(areas[areas.Length - 1], 0, 0, 1, 1);
        }

        [Test]
        public void YieldsToAnotherRectTransformDriverAndReclaimsAfterRelease() {
            using var rig = new SafeAreaRig();
            var rect = (RectTransform)rig.Area.transform;
            rig.Area.enabled = false;
            var tracker = new DrivenRectTransformTracker();
            tracker.Add(rig.Canvas, rect, DrivenTransformProperties.Anchors);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rig.Area.enabled = true;
            rig.Area.Tick();
            Assert.That(rect.drivenByObject, Is.EqualTo(rig.Canvas));
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
            tracker.Clear();
            rig.Area.Tick();
            Assert.That(rect.drivenByObject, Is.EqualTo(rig.Area));
        }
    }
}