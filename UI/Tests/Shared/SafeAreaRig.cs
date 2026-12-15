using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Utility.UI.Tests {
    public sealed class SafeAreaRig : IDisposable {
        public const SafeArea.SafeAreaMode All = SafeArea.SafeAreaMode.Top | SafeArea.SafeAreaMode.Right |
            SafeArea.SafeAreaMode.Bottom | SafeArea.SafeAreaMode.Left;
        public readonly GameObject Root;
        public readonly Canvas Canvas;
        public readonly CanvasScaler Scaler;
        public readonly SimulatedSafeArea Area;

        public SafeAreaRig() {
            Root = new GameObject("Safe Area Test", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas = Root.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Scaler = Root.GetComponent<CanvasScaler>();
            Canvas.ForceUpdateCanvases();
            Area = Add((RectTransform)Root.transform);
            Area.Edges = All;
        }

        public static SimulatedSafeArea Add(RectTransform parent) {
            var obj = new GameObject("Content", typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return obj.AddComponent<SimulatedSafeArea>();
        }

        public static void AssertAnchors(SafeArea area, float left, float bottom, float right, float top) {
            var rect = (RectTransform)area.transform;
            Assert.That(rect.anchorMin.x, Is.EqualTo(left).Within(0.0001f));
            Assert.That(rect.anchorMin.y, Is.EqualTo(bottom).Within(0.0001f));
            Assert.That(rect.anchorMax.x, Is.EqualTo(right).Within(0.0001f));
            Assert.That(rect.anchorMax.y, Is.EqualTo(top).Within(0.0001f));
            Assert.That(rect.offsetMin, Is.EqualTo(Vector2.zero));
            Assert.That(rect.offsetMax, Is.EqualTo(Vector2.zero));
        }

        public static void AssertBounds(SafeArea area, RectTransform root, Rect expected) {
            var rect = (RectTransform)area.transform;
            var min = root.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
            var max = root.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            var bounds = root.rect;
            Assert.That((min.x - bounds.xMin) / bounds.width, Is.EqualTo(expected.xMin).Within(0.0002f));
            Assert.That((min.y - bounds.yMin) / bounds.height, Is.EqualTo(expected.yMin).Within(0.0002f));
            Assert.That((max.x - bounds.xMin) / bounds.width, Is.EqualTo(expected.xMax).Within(0.0002f));
            Assert.That((max.y - bounds.yMin) / bounds.height, Is.EqualTo(expected.yMax).Within(0.0002f));
        }

        public void Dispose() {
            UnityEngine.Object.DestroyImmediate(Root);
        }
    }
}