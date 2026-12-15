using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace RiseOn.Utility.UI.Tests.PlayMode {
    public class IconRenderingTests {
        [UnityTest]
        public IEnumerator TranslucentCrossingsMatchBranchesAndBothRenderers() {
            if (SystemInfo.graphicsDeviceType is GraphicsDeviceType.Null) Assert.Ignore("Requires a graphics device for pixel readback.");
            const int Width = 384, Height = 64;
            var shapes = new[] { IconShape.Close, IconShape.Clock, IconShape.ArrowUp, IconShape.ArrowDown, IconShape.ArrowRight, IconShape.MoveVertical };
            var samples = new[] {
                new[] { Vector2.zero, new Vector2(.12f, .12f) },
                new[] { Vector2.zero, new Vector2(0, -.1f), new Vector2(.08f, .048f) },
                new[] { new Vector2(0, -.29f), new Vector2(0, -.1f), new Vector2(-.1f, -.19f) },
                new[] { new Vector2(0, .29f), new Vector2(0, .1f), new Vector2(-.1f, .19f) },
                new[] { new Vector2(.29f, 0), new Vector2(.1f, 0), new Vector2(.19f, -.1f) },
                new[] { new Vector2(0, -.29f), Vector2.zero, new Vector2(0, .29f) }
            };
            foreach (bool dark in new[] { false, true }) {
                Color background = dark ? new Color(.1f, .11f, .13f) : new Color(.96f, .96f, .97f);
                Color tint = dark ? new Color(.93f, .94f, .96f, .5f) : new Color(.12f, .13f, .15f, .5f);
                var toolkit = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var gui = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var panel = ScriptableObject.CreateInstance<PanelSettings>();
                var theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
                panel.themeStyleSheet = theme;
                var documentObj = new GameObject("Icon test document", typeof(UIDocument));
                var cameraObj = new GameObject("Icon test camera", typeof(Camera));
                var canvasObj = new GameObject("Icon test canvas", typeof(Canvas));
                Texture2D toolkitPixels = null, guiPixels = null;
                try {
                    toolkit.Create(); gui.Create();
                    panel.targetTexture = toolkit;
                    panel.scaleMode = PanelScaleMode.ConstantPixelSize;
                    panel.scale = 1;
                    panel.clearColor = true;
                    panel.colorClearValue = background;
                    var document = documentObj.GetComponent<UIDocument>();
                    document.panelSettings = panel;
                    var root = document.rootVisualElement;
                    root.style.width = Width; root.style.height = Height; root.style.backgroundColor = background;
                    var camera = cameraObj.GetComponent<Camera>();
                    camera.orthographic = true; camera.orthographicSize = Height * .5f;
                    camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = background;
                    camera.nearClipPlane = .1f; camera.farClipPlane = 10; camera.targetTexture = gui;
                    var canvas = canvasObj.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                    for (int i = 0; i < shapes.Length; i++) {
                        var icon = new IconElement(shapes[i]);
                        icon.style.position = Position.Absolute; icon.style.left = i * 64 + 8; icon.style.top = 8;
                        icon.style.width = 48; icon.style.height = 48; icon.style.color = tint;
                        root.Add(icon);
                        var obj = new GameObject("Icon test graphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(IconGraphic));
                        obj.transform.SetParent(canvasObj.transform, false);
                        var rect = (RectTransform)obj.transform;
                        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                        rect.sizeDelta = new Vector2(48, 48); rect.anchoredPosition = new Vector2(i * 64 + 32, -32);
                        var graphic = obj.GetComponent<IconGraphic>();
                        graphic.Shape = shapes[i]; graphic.color = tint; graphic.raycastTarget = false;
                    }
                    for (int frame = 0; frame < 5; frame++) yield return null;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    toolkitPixels = Read(toolkit); guiPixels = Read(gui);
                    Color reference = guiPixels.GetPixel(32, Height - 1 - 32);
                    Assert.That(Mathf.Abs(reference.r - guiPixels.GetPixel(0, 0).r), Is.GreaterThan(.1f), "The reference mark must actually render.");
                    for (int i = 0; i < shapes.Length; i++) {
                        foreach (Vector2 sample in samples[i]) {
                            int x = Mathf.FloorToInt(i * 64 + 32 + sample.x * 48);
                            int y = Height - 1 - Mathf.FloorToInt(32 + sample.y * 48);
                            Compare(toolkitPixels.GetPixel(x, y), reference, shapes[i] + " UITK " + sample + " dark=" + dark);
                            Compare(guiPixels.GetPixel(x, y), reference, shapes[i] + " uGUI " + sample + " dark=" + dark);
                        }
                    }
                } finally {
                    Object.DestroyImmediate(documentObj); Object.DestroyImmediate(canvasObj); Object.DestroyImmediate(cameraObj);
                    Object.DestroyImmediate(panel); Object.DestroyImmediate(theme); Object.DestroyImmediate(toolkitPixels); Object.DestroyImmediate(guiPixels);
                    toolkit.Release(); gui.Release(); Object.DestroyImmediate(toolkit); Object.DestroyImmediate(gui);
                }
            }

            static Texture2D Read(RenderTexture target) {
                var previous = RenderTexture.active;
                try {
                    RenderTexture.active = target;
                    var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                    pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
                    return pixels;
                } finally { RenderTexture.active = previous; }
            }

            static void Compare(Color actual, Color expected, string message) {
                Assert.That(actual.r, Is.EqualTo(expected.r).Within(2f / 255), message);
                Assert.That(actual.g, Is.EqualTo(expected.g).Within(2f / 255), message);
                Assert.That(actual.b, Is.EqualTo(expected.b).Within(2f / 255), message);
            }
        }
    }
}