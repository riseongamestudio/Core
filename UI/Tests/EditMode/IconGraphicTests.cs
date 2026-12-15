using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Utility.UI.Tests.EditMode {
    public class IconGraphicTests {
        [Test]
        public void MaterialUsesSharedPathsAndShaderIsIncluded() {
            var root = new GameObject("Canvas", typeof(Canvas));
            var child = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(IconGraphic));
            try {
                child.transform.SetParent(root.transform, false);
                var icon = child.GetComponent<IconGraphic>();
                var rect = child.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(96, 48);
                icon.Shape = IconShape.Clock;
                icon.DiskColor = Color.green;
                icon.color = Color.red;
                icon.Rebuild(CanvasUpdate.PreRender);
                Assert.That(icon.material.shader.name, Is.EqualTo("RiseOn/UI/Icon"));
                Assert.That(icon.material.shader.isSupported, Is.True);
                Assert.That(icon.material.GetInt("_SegmentCount"), Is.EqualTo(2));
                Assert.That(icon.material.GetVector("_Circle").z, Is.EqualTo(.32f));
                Assert.That(icon.material.GetColor("_DiskColor"), Is.EqualTo(Color.green));
                var mesh = icon.canvasRenderer.GetMesh();
                Assert.That(mesh.vertexCount, Is.EqualTo(4));
                Assert.That(mesh.bounds.center, Is.EqualTo(Vector3.zero));
                Assert.That(mesh.bounds.size, Is.EqualTo(new Vector3(48, 48)));
                icon.Shape = IconShape.TriangleRight;
                icon.Rebuild(CanvasUpdate.PreRender);
                Assert.That(icon.material.GetInt("_SegmentCount"), Is.EqualTo(3));
                Assert.That(icon.material.GetFloat("_Polygon"), Is.EqualTo(1));
            } finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ChangingMaskedIconPreservesStencilAndUpdatesItsMaterialCopy() {
            var root = new GameObject("Canvas", typeof(Canvas));
            var mask = new GameObject("Mask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
            var child = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(IconGraphic));
            try {
                mask.transform.SetParent(root.transform, false);
                child.transform.SetParent(mask.transform, false);
                var icon = child.GetComponent<IconGraphic>();
                icon.RecalculateMasking();
                icon.Rebuild(CanvasUpdate.PreRender);
                var material = icon.materialForRendering;
                Assert.That(material.GetInt("_Stencil"), Is.EqualTo(1));
                icon.Shape = IconShape.Clock;
                icon.DiskColor = Color.blue;
                icon.Rebuild(CanvasUpdate.PreRender);
                Assert.That(material.GetInt("_Stencil"), Is.EqualTo(1));
                Assert.That(material.GetInt("_SegmentCount"), Is.EqualTo(2));
                Assert.That(material.GetColor("_DiskColor"), Is.EqualTo(Color.blue));
            } finally { Object.DestroyImmediate(root); }
        }
    }
}