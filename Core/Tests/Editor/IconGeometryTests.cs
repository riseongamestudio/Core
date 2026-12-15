using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Tests {
    public class IconGeometryTests {
        [TestCase(16)] [TestCase(24)] [TestCase(32)] [TestCase(48)]
        public void EveryPathStaysInsideItsCenteredSquare(float size) {
            foreach (IconShape shape in Enum.GetValues(typeof(IconShape))) {
                foreach (bool disk in new[] { false, true }) {
                    var square = IconGeometry.Fit(new Rect(13, 27, size * 2, size));
                    Assert.That(square.center, Is.EqualTo(new Vector2(13 + size, 27 + size * .5f)));
                    foreach (var path in IconGeometry.Get(shape)) {
                        foreach (var point in path.points) {
                            Vector2 mapped = IconGeometry.Map(point, square, disk);
                            float radius = (path.radius + (path.filled ? 0 : IconGeometry.Stroke * .5f)) * size * (disk ? IconGeometry.DiskScale : 1);
                            Assert.That(mapped.x - radius, Is.GreaterThanOrEqualTo(square.xMin));
                            Assert.That(mapped.y - radius, Is.GreaterThanOrEqualTo(square.yMin));
                            Assert.That(mapped.x + radius, Is.LessThanOrEqualTo(square.xMax));
                            Assert.That(mapped.y + radius, Is.LessThanOrEqualTo(square.yMax));
                        }
                    }
                    Assert.That(IconGeometry.DiskRadius, Is.LessThan(.5f));
                }
            }
        }

        [Test]
        public void CurvedAndFilledMarksUseTheirGeometricCenters() {
            var circle = IconGeometry.Get(IconShape.Clock).Single(path => path.radius > 0);
            Assert.That(circle.points.Single(), Is.EqualTo(Vector2.zero));
            foreach (IconShape shape in new[] { IconShape.TriangleRight, IconShape.TriangleDown }) {
                var triangle = IconGeometry.Get(shape).Single();
                Assert.That(triangle.points.Aggregate(Vector2.zero, (sum, point) => sum + point).magnitude, Is.LessThan(1e-6));
            }
            foreach (IconShape shape in Enum.GetValues(typeof(IconShape))) {
                if (shape is IconShape.TriangleDown or IconShape.TriangleRight) continue;
                var points = IconGeometry.Get(shape).SelectMany(path => path.points).ToArray();
                if (shape is IconShape.Clock) continue;
                Assert.That((points.Min(p => p.x) + points.Max(p => p.x)) * .5f, Is.EqualTo(0).Within(1e-6));
                Assert.That((points.Min(p => p.y) + points.Max(p => p.y)) * .5f, Is.EqualTo(0).Within(1e-6));
            }
        }

        [Test]
        public void CloseAndClockHaveCircularRoundCapsAndConstantStroke() {
            float radius = IconGeometry.Stroke * .5f;
            Assert.That(IconGeometry.Distance(new Vector2(.23f, .23f) + new Vector2(radius, 0), IconShape.Close), Is.EqualTo(0).Within(1e-6));
            for (int degree = 0; degree < 360; degree += 15) {
                var normal = new Vector2(Mathf.Cos(degree * Mathf.Deg2Rad), Mathf.Sin(degree * Mathf.Deg2Rad));
                Assert.That(IconGeometry.Distance(normal * (.32f + radius), IconShape.Clock), Is.EqualTo(0).Within(1e-6));
                Assert.That(IconGeometry.Distance(normal * (.32f - radius), IconShape.Clock), Is.EqualTo(0).Within(1e-6));
            }
        }

        [Test]
        public void DegenerateLayoutAndInvalidShapeDoNotProduceInvalidVertices() {
            Assert.That(IconGeometry.Fit(new Rect(0, 0, -10, 20)).size, Is.EqualTo(Vector2.zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => IconGeometry.Get((IconShape)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new IconElement((IconShape)(-1)));
        }

        [Test]
        public void ElementUsesStyleTintAndIgnoresPointerPicking() {
            var icon = new IconElement(IconShape.Close) { DiskColor = Color.red };
            icon.style.color = Color.yellow;
            icon.Shape = IconShape.Clock;
            Assert.That(icon.Shape, Is.EqualTo(IconShape.Clock));
            Assert.That(icon.DiskColor, Is.EqualTo(Color.red));
            Assert.That(icon.style.color.value, Is.EqualTo(Color.yellow));
            Assert.That(icon.pickingMode, Is.EqualTo(PickingMode.Ignore));
        }
    }
}