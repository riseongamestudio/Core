using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.PlatformKit
{
    internal static class PlatformKitView
    {
        internal static void AnimateOnAttach(VisualElement root, VisualElement transform, VisualElement opacity, VisualElement scrim)
        {
            PlatformMotionHandle motion = null;
            root.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                motion?.Cancel();
                motion = PlatformMotion.Start(transform, opacity, scrim);
            });
            root.RegisterCallback<DetachFromPanelEvent>(_ => motion?.Cancel());
        }

        internal static VisualElement Customize(VisualElement surface)
        {
            var sheet = Resources.Load<StyleSheet>("PlatformKit");
            if (sheet == null) throw new InvalidOperationException("PlatformKit style sheet is missing.");
            surface.styleSheets.Add(sheet);
            var prefab = PlatformKitSettings.CustomizationPrefab;
            if (prefab == null) return surface;
            var document = prefab.GetComponent<UIDocument>();
            if (document == null || document.visualTreeAsset == null)
                throw new InvalidOperationException("The PlatformKit customization prefab needs a UIDocument with a VisualTreeAsset.");
            var wrapper = document.visualTreeAsset.CloneTree();
            var slot = wrapper.Q<VisualElement>("platformkit-content");
            if (slot == null) throw new InvalidOperationException("The PlatformKit customization template needs a platformkit-content slot.");
            wrapper.style.flexGrow = 1;
            slot.style.flexGrow = 1;
            slot.Add(surface);
            return wrapper;
        }

        internal static void FollowAppearance(VisualElement surface, Action<PlatformTheme, PlatformStyle> apply)
        {
            var lastTheme = PlatformKitSettings.ResolveTheme();
            var lastStyle = PlatformKitSettings.ResolveStyle();
            apply(lastTheme, lastStyle);
            // Poll only while attached: OS appearance can change without a Unity focus event.
            surface.schedule.Execute(() =>
            {
                var theme = PlatformKitSettings.ResolveTheme();
                var style = PlatformKitSettings.ResolveStyle();
                if (lastTheme == theme && lastStyle == style) return;
                lastTheme = theme;
                lastStyle = style;
                apply(theme, style);
            }).Every(1000);
        }

        internal static Rect SafeAreaInPanel(Rect safeArea, Vector2Int screen, Rect panel)
        {
            return new Rect(panel.xMin + safeArea.xMin / screen.x * panel.width,
                panel.yMin + (1f - safeArea.yMax / screen.y) * panel.height,
                safeArea.width / screen.x * panel.width, safeArea.height / screen.y * panel.height);
        }
    }

    internal sealed class PlatformKitPanelOwner : MonoBehaviour
    {
        internal PanelSettings Panel;
        void OnDestroy()
        {
            if (Panel != null) Destroy(Panel);
        }
    }

    internal sealed class PlatformKitShadow : VisualElement
    {
        internal Color Color;
        internal float Radius;

        internal PlatformKitShadow()
        {
            name = "approximate-shadow";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.right = 0;
            style.top = 0;
            style.bottom = 0;
            generateVisualContent += context =>
            {
                var painter = context.painter2D;
                painter.strokeColor = Color;
                painter.lineWidth = 4;
                painter.BeginPath();
                RoundedRect(painter, new Rect(-2, 0, contentRect.width + 4, contentRect.height + 4), Radius + 2);
                painter.Stroke();
            };
        }

        static void RoundedRect(Painter2D painter, Rect rect, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) / 2);
            painter.MoveTo(new Vector2(rect.xMin + radius, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax - radius, rect.yMin));
            painter.ArcTo(new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMin + radius), radius);
            painter.LineTo(new Vector2(rect.xMax, rect.yMax - radius));
            painter.ArcTo(new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMax - radius, rect.yMax), radius);
            painter.LineTo(new Vector2(rect.xMin + radius, rect.yMax));
            painter.ArcTo(new Vector2(rect.xMin, rect.yMax), new Vector2(rect.xMin, rect.yMax - radius), radius);
            painter.LineTo(new Vector2(rect.xMin, rect.yMin + radius));
            painter.ArcTo(new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin + radius, rect.yMin), radius);
            painter.ClosePath();
        }
    }
}