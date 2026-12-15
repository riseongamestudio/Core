using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.EventSystems;
using DeviceScreen = UnityEngine.Device.Screen;

namespace RiseOn.Utility.UI {
    /// <summary>
    /// Fits a stretched content container to the device safe area.<br/>
    /// Temporary counterpart of UnityEngine.UI.SafeArea for Unity 6000.3.
    /// </summary>
    [ExecuteAlways, HideMonoScript, DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("RiseOn/UI/Safe Area")]
    [HelpURL("https://docs.unity3d.com/Packages/com.unity.ugui@2.6/manual/script-SafeArea.html")]
    public class SafeArea : UIBehaviour {
        [Flags]
        public enum SafeAreaMode {
            Top = 1 << 0,
            Right = 1 << 1,
            Bottom = 1 << 2,
            Left = 1 << 3
        }

        [Flags]
        public enum AlignmentMode {
            CenterHorizontally = 1 << 0,
            CenterVertically = 1 << 1
        }

        private enum Orientation {
            Portrait,
            LandscapeLeft,
            PortraitUpsideDown,
            LandscapeRight
        }

        [SerializeField, Tooltip("Orientation in which Edges and Alignment are authored.")]
        private Orientation referenceOrientation;
        [SerializeField, Tooltip("Edges to inset, relative to Reference Orientation.")]
        private SafeAreaMode edges;
        [SerializeField, Tooltip("Mirror the larger selected inset to center content, relative to Reference Orientation.")]
        private AlignmentMode alignment;

        private RectTransform rectTF;
        private DrivenRectTransformTracker tracker;
        private SafeAreaMode consumedEdges;
        private bool applying;

        public ScreenOrientation ReferenceOrientation {
            get => referenceOrientation switch {
                Orientation.Portrait => ScreenOrientation.Portrait,
                Orientation.LandscapeLeft => ScreenOrientation.LandscapeLeft,
                Orientation.PortraitUpsideDown => ScreenOrientation.PortraitUpsideDown,
                Orientation.LandscapeRight => ScreenOrientation.LandscapeRight,
                _ => throw new ArgumentOutOfRangeException()
            };
            set => referenceOrientation = ReadOrientation(value);
        }

        public SafeAreaMode Edges { get => edges; set => edges = value; }
        public AlignmentMode Alignment { get => alignment; set => alignment = value; }
        public bool RespectSafeAreaScreenLeft => (GetReferenceOrientationMappedDirection(edges) & SafeAreaMode.Left) is not 0;
        public bool RespectSafeAreaScreenRight => (GetReferenceOrientationMappedDirection(edges) & SafeAreaMode.Right) is not 0;
        public bool RespectSafeAreaScreenBottom => (GetReferenceOrientationMappedDirection(edges) & SafeAreaMode.Bottom) is not 0;
        public bool RespectSafeAreaScreenTop => (GetReferenceOrientationMappedDirection(edges) & SafeAreaMode.Top) is not 0;

        public SafeAreaMode GetReferenceOrientationMappedDirection(SafeAreaMode referenceOrientationDirection) {
            ReadScreen(out _, out var size, out var orientation);
            var current = ResolveOrientation(orientation, size);
            int shift = ((int)referenceOrientation - (int)current + 4) % 4;
            int bits = (int)referenceOrientationDirection & 15;
            return (SafeAreaMode)((bits << shift | bits >> (4 - shift)) & 15);
        }

        /// <summary>Override to supply screen measurements in specialized environments.</summary>
        protected virtual void ReadScreen(out Rect safeArea, out Vector2Int size, out ScreenOrientation orientation) {
            safeArea = DeviceScreen.safeArea;
            size = new Vector2Int(DeviceScreen.width, DeviceScreen.height);
            orientation = DeviceScreen.orientation;
        }

        protected override void OnEnable() {
            base.OnEnable();
            rectTF = (RectTransform)transform;
            RectTransform.reapplyDrivenProperties += Reapply;
            Refresh();
        }

        protected override void OnDisable() {
            RectTransform.reapplyDrivenProperties -= Reapply;
            if (rectTF != null && rectTF.drivenByObject == this) tracker.Clear();
            consumedEdges = 0;
            base.OnDisable();
        }

        protected virtual void Update() {
            Refresh();
        }

        private void Reapply(RectTransform driven) {
            if (driven == rectTF && !applying) Refresh();
        }

        private void Refresh() {
            if (!IsActive() || applying) return;
            if (rectTF == null) rectTF = (RectTransform)transform;
            if (rectTF.drivenByObject != null && rectTF.drivenByObject != this) {
                consumedEdges = 0;
                return;
            }

            ReadScreen(out var safe, out var size, out var orientation);
            if (size.x <= 0 || size.y <= 0 || safe.width <= 0 || safe.height <= 0) return;

            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null || canvas.rootCanvas.renderMode is RenderMode.WorldSpace ||
                rectTF.parent is not RectTransform parent) return;
            var root = (RectTransform)canvas.rootCanvas.transform;
            if (rectTF == root || root.rect.width <= 0 || root.rect.height <= 0) return;

            applying = true;
            try {
                // Refresh ancestors first so sibling execution order cannot apply an inset twice.
                var inherited = (SafeAreaMode)0;
                for (var ancestor = rectTF.parent; ancestor != null; ancestor = ancestor.parent) {
                    if (ancestor.TryGetComponent<SafeArea>(out var area) && area.IsActive()) {
                        area.Refresh();
                        inherited |= area.consumedEdges;
                        // This ancestor already carries consumption from its own ancestors.
                        if (area.rectTF != null && area.rectTF.drivenByObject == area) break;
                    }
                    if (ancestor == root) break;
                }

                var currentOrientation = ResolveOrientation(orientation, size);
                var selected = GetReferenceOrientationMappedDirection(edges);
                var min = Vector2.zero;
                var max = Vector2.one;
                if ((selected & SafeAreaMode.Left) is not 0) min.x = safe.xMin / size.x;
                if ((selected & SafeAreaMode.Right) is not 0) max.x = safe.xMax / size.x;
                if ((selected & SafeAreaMode.Bottom) is not 0) min.y = safe.yMin / size.y;
                if ((selected & SafeAreaMode.Top) is not 0) max.y = safe.yMax / size.y;

                bool flipped = ((int)currentOrientation % 2) != ((int)referenceOrientation % 2);
                var horizontal = flipped ? AlignmentMode.CenterVertically : AlignmentMode.CenterHorizontally;
                var vertical = flipped ? AlignmentMode.CenterHorizontally : AlignmentMode.CenterVertically;
                if ((alignment & horizontal) is not 0) {
                    min.x = Mathf.Max(min.x, 1 - max.x);
                    max.x = 1 - min.x;
                    if (min.x > 0) selected |= SafeAreaMode.Left | SafeAreaMode.Right;
                }
                if ((alignment & vertical) is not 0) {
                    min.y = Mathf.Max(min.y, 1 - max.y);
                    max.y = 1 - min.y;
                    if (min.y > 0) selected |= SafeAreaMode.Top | SafeAreaMode.Bottom;
                }

                var bounds = MeasureParent(parent, root);
                if (bounds.width <= 0 || bounds.height <= 0) return;
                // Disabled and consumed edges follow the parent, including during panel transitions.
                var remaining = selected & ~inherited;
                min.x = (remaining & SafeAreaMode.Left) is 0 ? 0 : Mathf.Clamp01((min.x - bounds.xMin) / bounds.width);
                min.y = (remaining & SafeAreaMode.Bottom) is 0 ? 0 : Mathf.Clamp01((min.y - bounds.yMin) / bounds.height);
                max.x = (remaining & SafeAreaMode.Right) is 0 ? 1 : Mathf.Clamp01((max.x - bounds.xMin) / bounds.width);
                max.y = (remaining & SafeAreaMode.Top) is 0 ? 1 : Mathf.Clamp01((max.y - bounds.yMin) / bounds.height);
                max = Vector2.Max(min, max);
                consumedEdges = inherited | selected;

                if (rectTF.drivenByObject == null)
                    tracker.Add(this, rectTF, DrivenTransformProperties.Anchors |
                        DrivenTransformProperties.SizeDelta | DrivenTransformProperties.AnchoredPosition);
                if (rectTF.anchorMin != min) rectTF.anchorMin = min;
                if (rectTF.anchorMax != max) rectTF.anchorMax = max;
                // Assign directly: offset setters cannot recover an existing NaN position.
                if (rectTF.sizeDelta != Vector2.zero) rectTF.sizeDelta = Vector2.zero;
                if (rectTF.anchoredPosition != Vector2.zero) rectTF.anchoredPosition = Vector2.zero;
            }
            finally {
                applying = false;
            }

            static Rect MeasureParent(RectTransform parent, RectTransform root) {
                var min = root.InverseTransformPoint(parent.TransformPoint(parent.rect.min));
                var max = root.InverseTransformPoint(parent.TransformPoint(parent.rect.max));
                var rect = root.rect;
                return Rect.MinMaxRect((min.x - rect.xMin) / rect.width, (min.y - rect.yMin) / rect.height,
                    (max.x - rect.xMin) / rect.width, (max.y - rect.yMin) / rect.height);
            }
        }

        private static Orientation ReadOrientation(ScreenOrientation orientation) {
            return orientation switch {
                ScreenOrientation.Portrait => Orientation.Portrait,
                ScreenOrientation.LandscapeLeft => Orientation.LandscapeLeft,
                ScreenOrientation.PortraitUpsideDown => Orientation.PortraitUpsideDown,
                ScreenOrientation.LandscapeRight => Orientation.LandscapeRight,
                _ => throw new ArgumentOutOfRangeException(nameof(orientation), orientation, "Use a fixed reference orientation.")
            };
        }

        private static Orientation ResolveOrientation(ScreenOrientation orientation, Vector2Int size) {
            // Zero is Unity's deprecated Unknown enum value, also reported by desktop editors.
            if ((int)orientation is 0 || orientation is ScreenOrientation.AutoRotation)
                return size.x > size.y ? Orientation.LandscapeLeft : Orientation.Portrait;
            return ReadOrientation(orientation);
        }
    }
}