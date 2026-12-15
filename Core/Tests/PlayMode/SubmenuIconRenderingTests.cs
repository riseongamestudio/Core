using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Tests {
    public class SubmenuIconRenderingTests {
        [UnityTest] public IEnumerator TriangleHasCenteredAntialiasedPixelsInBothThemes() {
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "Run with graphics for pixel verification.");
            foreach (bool dark in new[] { false, true }) {
                var target = new RenderTexture(32, 32, 0, RenderTextureFormat.ARGB32);
                var panel = ScriptableObject.CreateInstance<PanelSettings>();
                var theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
                var host = new GameObject("Submenu icon render test", typeof(UIDocument));
                Texture2D pixels = null;
                try {
                    target.Create();
                    panel.themeStyleSheet = theme;
                    panel.targetTexture = target;
                    panel.scaleMode = PanelScaleMode.ConstantPixelSize;
                    panel.scale = 1;
                    panel.clearColor = true;
                    panel.colorClearValue = Color.clear;
                    var document = host.GetComponent<UIDocument>();
                    document.panelSettings = panel;
                    var root = document.rootVisualElement;
                    root.style.width = 32; root.style.height = 32;
                    var tint = dark ? Color.white : Color.black;
                    root.style.color = tint;
                    var icon = new IconElement(IconShape.TriangleRight);
                    icon.style.position = Position.Absolute;
                    icon.style.left = 9; icon.style.top = 10;
                    icon.style.width = 14; icon.style.height = 12;
                    root.Add(icon);
                    for (int frame = 0; frame < 5; frame++) yield return null;
                    var previous = RenderTexture.active;
                    try {
                        RenderTexture.active = target;
                        pixels = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                        pixels.ReadPixels(new Rect(0, 0, 32, 32), 0, 0); pixels.Apply();
                    } finally { RenderTexture.active = previous; }
                    int left = 32, right = -1, bottom = 32, top = -1, solid = 0, antialiased = 0;
                    for (int y = 0; y < 32; y++) {
                        for (int x = 0; x < 32; x++) {
                            var color = pixels.GetPixel(x, y);
                            if (color.a < .01f) continue;
                            left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                            bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
                            if (color.a is > .02f and < .98f) antialiased++;
                            if (color.a <= .98f) continue;
                            solid++;
                            Assert.That(color.r, Is.EqualTo(tint.r).Within(.02f), "Inherited theme tint");
                        }
                    }
                    Assert.That(solid, Is.GreaterThan(0));
                    Assert.That(antialiased, Is.GreaterThan(0));
                    Assert.That((top + bottom + 1) * .5f, Is.EqualTo(16).Within(1));
                    Assert.That(left, Is.GreaterThanOrEqualTo(9));
                    Assert.That(right, Is.LessThan(23));
                    Assert.That(icon.resolvedStyle.color, Is.EqualTo(tint));
                } finally {
                    Object.DestroyImmediate(host); Object.DestroyImmediate(panel); Object.DestroyImmediate(theme);
                    Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target);
                }
            }
        }
    }
}