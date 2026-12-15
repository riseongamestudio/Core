using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RiseOn.Utility.UI.Tests.PlayMode {
    public class SafeAreaPlayTests {
        [UnityTest]
        public IEnumerator DisabledEdgesFollowSlidingParentOnFrames() {
            using var rig = new SafeAreaRig();
            rig.Area.enabled = false;
            var panel = (RectTransform)rig.Area.transform;
            var root = (RectTransform)rig.Root.transform;
            var child = SafeAreaRig.Add(panel);
            foreach (var edges in new[] { SafeArea.SafeAreaMode.Top, (SafeArea.SafeAreaMode)0 }) {
                child.Edges = edges;
                foreach (var shift in new[] { Vector2.zero, new Vector2(.25f, 0), new Vector2(-.25f, 0),
                             new Vector2(0, .25f), new Vector2(0, -.25f), Vector2.zero }) {
                    panel.anchoredPosition = Vector2.Scale(root.rect.size, shift);
                    yield return null;
                    float top = edges is SafeArea.SafeAreaMode.Top ? Mathf.Clamp01(2450f / 2600 - shift.y) : 1;
                    SafeAreaRig.AssertAnchors(child, 0, 0, 1, top);
                    SafeAreaRig.AssertBounds(child, root, Rect.MinMaxRect(shift.x, shift.y, shift.x + 1, shift.y + top));
                }
            }
        }

        [UnityTest]
        public IEnumerator DeviceFixturesAndEveryEdgeCombinationUpdateOnFrames() {
            using var rig = new SafeAreaRig();
            var sizes = new[] { new Vector2Int(1170, 2532), new Vector2Int(1179, 2556), new Vector2Int(1080, 2400),
                new Vector2Int(2532, 1170), new Vector2Int(2556, 1179), new Vector2Int(2400, 1080) };
            var safeRects = new[] { new Rect(0, 102, 1170, 2289), new Rect(0, 102, 1179, 2277), new Rect(0, 60, 1080, 2250),
                new Rect(141, 63, 2250, 1107), new Rect(177, 63, 2202, 1116), new Rect(90, 0, 2250, 1080) };
            for (int i = 0; i < sizes.Length; i++) {
                rig.Area.Size = sizes[i];
                rig.Area.Safe = safeRects[i];
                rig.Area.Orientation = sizes[i].x > sizes[i].y ? ScreenOrientation.LandscapeLeft : ScreenOrientation.Portrait;
                rig.Area.ReferenceOrientation = rig.Area.Orientation;
                for (int flags = 0; flags < 16; flags++) {
                    rig.Area.Edges = (SafeArea.SafeAreaMode)flags;
                    yield return null;
                    SafeAreaRig.AssertAnchors(rig.Area, (flags & 8) is not 0 ? safeRects[i].xMin / sizes[i].x : 0,
                        (flags & 4) is not 0 ? safeRects[i].yMin / sizes[i].y : 0,
                        (flags & 2) is not 0 ? safeRects[i].xMax / sizes[i].x : 1,
                        (flags & 1) is not 0 ? safeRects[i].yMax / sizes[i].y : 1);
                }
            }
        }

        [UnityTest]
        public IEnumerator PollsFramesAcrossRotationsResizeAndEnableChanges() {
            using var rig = new SafeAreaRig();
            var a = rig.Area;
            a.Edges = SafeArea.SafeAreaMode.Top;
            yield return null;
            SafeAreaRig.AssertAnchors(a, 0, 0, 1, 2450f / 2600);
            a.Orientation = ScreenOrientation.PortraitUpsideDown;
            yield return null;
            SafeAreaRig.AssertAnchors(a, 0, 100f / 2600, 1, 1);
            a.Orientation = ScreenOrientation.LandscapeLeft;
            a.Size = new Vector2Int(2600, 1200);
            a.Safe = new Rect(150, 60, 2350, 1140);
            yield return null;
            SafeAreaRig.AssertAnchors(a, 150f / 2600, 0, 1, 1);
            a.Orientation = ScreenOrientation.LandscapeRight;
            a.Safe = new Rect(100, 60, 2350, 1140);
            yield return null;
            SafeAreaRig.AssertAnchors(a, 0, 0, 2450f / 2600, 1);
            a.Size = new Vector2Int(1000, 600);
            a.Safe = new Rect(20, 0, 940, 600);
            yield return null;
            SafeAreaRig.AssertAnchors(a, 0, 0, .96f, 1);
            a.Edges = 0;
            yield return null;
            SafeAreaRig.AssertAnchors(a, 0, 0, 1, 1);
            a.enabled = false;
            a.Edges = SafeAreaRig.All;
            a.enabled = true;
            yield return null;
            SafeAreaRig.AssertAnchors(a, .02f, 0, .96f, 1);
        }

        [UnityTest]
        public IEnumerator NestedPoliciesUpdateOnFramesWithoutDoubleInsets() {
            using var rig = new SafeAreaRig();
            rig.Area.Edges = SafeArea.SafeAreaMode.Top;
            var child = SafeAreaRig.Add((RectTransform)rig.Area.transform);
            child.Edges = SafeAreaRig.All;
            yield return null;
            SafeAreaRig.AssertAnchors(child, 0, 100f / 2450, 1, 1);
            rig.Area.Edges = SafeAreaRig.All;
            yield return null;
            SafeAreaRig.AssertAnchors(child, 0, 0, 1, 1);
            rig.Area.Edges = 0;
            yield return null;
            SafeAreaRig.AssertAnchors(child, 0, 100f / 2600, 1, 2450f / 2600);
            rig.Area.gameObject.SetActive(false);
            yield return null;
            rig.Area.gameObject.SetActive(true);
            yield return null;
            SafeAreaRig.AssertBounds(child, (RectTransform)rig.Root.transform, Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
        }

        [UnityTest]
        public IEnumerator EveryCanvasScalerModePreservesNormalizedScreenBounds() {
            using var rig = new SafeAreaRig();
            var child = SafeAreaRig.Add((RectTransform)rig.Area.transform);
            child.Edges = SafeAreaRig.All;
            foreach (var mode in new[] { CanvasScaler.ScaleMode.ConstantPixelSize, CanvasScaler.ScaleMode.ScaleWithScreenSize,
                         CanvasScaler.ScaleMode.ConstantPhysicalSize }) {
                rig.Scaler.uiScaleMode = mode;
                rig.Scaler.scaleFactor = 2.5f;
                rig.Scaler.referenceResolution = new Vector2(720, 1280);
                rig.Scaler.fallbackScreenDPI = 160;
                foreach (var match in new[] { CanvasScaler.ScreenMatchMode.MatchWidthOrHeight,
                             CanvasScaler.ScreenMatchMode.Expand, CanvasScaler.ScreenMatchMode.Shrink }) {
                    rig.Scaler.screenMatchMode = match;
                    foreach (var weight in new[] { 0f, .5f, 1f }) {
                        rig.Scaler.matchWidthOrHeight = weight;
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        SafeAreaRig.AssertAnchors(rig.Area, 0, 100f / 2600, 1, 2450f / 2600);
                        SafeAreaRig.AssertBounds(rig.Area, (RectTransform)rig.Root.transform,
                            Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
                        SafeAreaRig.AssertAnchors(child, 0, 0, 1, 1);
                        SafeAreaRig.AssertBounds(child, (RectTransform)rig.Root.transform,
                            Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator DefaultScreenProviderAndCameraCanvasWork() {
            using var rig = new SafeAreaRig();
            var cameraObj = new GameObject("UI Camera", typeof(Camera));
            try {
                rig.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
                rig.Canvas.worldCamera = cameraObj.GetComponent<Camera>();
                yield return null;
                SafeAreaRig.AssertBounds(rig.Area, (RectTransform)rig.Root.transform,
                    Rect.MinMaxRect(0, 100f / 2600, 1, 2450f / 2600));
                var obj = new GameObject("Device Screen", typeof(RectTransform));
                obj.transform.SetParent(rig.Root.transform, false);
                var actual = obj.AddComponent<SafeArea>();
                actual.Edges = SafeAreaRig.All;
                yield return null;
                var safe = UnityEngine.Device.Screen.safeArea;
                SafeAreaRig.AssertAnchors(actual, safe.xMin / UnityEngine.Device.Screen.width,
                    safe.yMin / UnityEngine.Device.Screen.height, safe.xMax / UnityEngine.Device.Screen.width,
                    safe.yMax / UnityEngine.Device.Screen.height);
            }
            finally { Object.DestroyImmediate(cameraObj); }
        }
    }
}