using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility {
    /// <summary>A scalable vector mark tinted by style.color, with an optional circular background.</summary>
    [UxmlElement]
    public partial class IconElement : VisualElement {
        private IconShape shape;
        private Color diskColor;

        [UxmlAttribute]
        public IconShape Shape {
            get => shape;
            set { IconGeometry.Get(value); if (shape == value) return; shape = value; MarkDirtyRepaint(); }
        }

        /// <summary>A transparent color leaves only the mark.</summary>
        [UxmlAttribute]
        public Color DiskColor {
            get => diskColor;
            set { if (diskColor == value) return; diskColor = value; MarkDirtyRepaint(); }
        }

        public IconElement() : this(IconShape.Check) { }

        public IconElement(IconShape shape) {
            Shape = shape;
            pickingMode = PickingMode.Ignore;
            style.width = 24;
            style.height = 24;
            style.flexShrink = 0;
            generateVisualContent += generation => Draw(this, generation);

            static void Draw(IconElement context, MeshGenerationContext generation) {
                Rect square = IconGeometry.Fit(context.contentRect);
                if (square.width <= 0) return;
                var painter = generation.painter2D;
                bool disk = context.diskColor.a > 0;
                if (disk) {
                    painter.fillColor = context.diskColor;
                    painter.BeginPath();
                    painter.Arc(square.center, square.width * IconGeometry.DiskRadius, 0, 360);
                    painter.ClosePath();
                    painter.Fill();
                }
                painter.fillColor = context.resolvedStyle.color;
                float scale = square.width * (disk ? IconGeometry.DiskScale : 1);
                float halfStroke = scale * IconGeometry.Stroke * .5f;
                // One non-zero fill unions all stroke contours before applying tint alpha.
                painter.BeginPath();
                foreach (var path in IconGeometry.Get(context.shape)) {
                    if (path.radius > 0) {
                        Vector2 center = IconGeometry.Map(path.points[0], square, disk);
                        Circle(painter, center, scale * path.radius + halfStroke, false);
                        Circle(painter, center, scale * path.radius - halfStroke, true);
                    } else if (path.filled) {
                        painter.MoveTo(IconGeometry.Map(path.points[0], square, disk));
                        for (int i = 1; i < path.points.Length; i++) painter.LineTo(IconGeometry.Map(path.points[i], square, disk));
                        painter.ClosePath();
                    } else {
                        for (int i = 1; i < path.points.Length; i++) {
                            Vector2 a = IconGeometry.Map(path.points[i - 1], square, disk);
                            Vector2 b = IconGeometry.Map(path.points[i], square, disk);
                            Vector2 edge = b - a;
                            float angle = Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg;
                            Vector2 normal = new Vector2(edge.y, -edge.x).normalized * halfStroke;
                            painter.MoveTo(a + normal);
                            painter.LineTo(b + normal);
                            painter.Arc(b, halfStroke, angle - 90, angle + 90);
                            painter.LineTo(a - normal);
                            painter.Arc(a, halfStroke, angle + 90, angle + 270);
                            painter.ClosePath();
                        }
                    }
                }
                painter.Fill(FillRule.NonZero);

                static void Circle(Painter2D painter, Vector2 center, float radius, bool hole) {
                    painter.MoveTo(center + new Vector2(radius, 0));
                    painter.Arc(center, radius, 0, hole ? -360 : 360, hole ? ArcDirection.CounterClockwise : ArcDirection.Clockwise);
                    painter.ClosePath();
                }
            }
        }

    }
}