using System;
using UnityEngine;

namespace RiseOn.Utility {
    internal static class IconGeometry {
        internal const float Stroke = .09f;
        internal const float DiskRadius = .46f;
        internal const float DiskScale = .7f;

        internal sealed class Path {
            internal readonly Vector2[] points;
            internal readonly bool filled;
            internal readonly float radius;

            internal Path(bool filled, float radius, params Vector2[] points) {
                this.filled = filled;
                this.radius = radius;
                this.points = points;
            }
        }

        private static readonly Path[][] paths = {
            new[] { Line(-.3f, -.02f, -.09f, .21f, .3f, -.21f) },
            new[] { Line(-.23f, -.23f, .23f, .23f), Line(-.23f, .23f, .23f, -.23f) },
            new[] { new Path(false, .32f, Vector2.zero), Line(0, -.19f, 0, 0, .15f, .09f) },
            new[] { Line(-.12f, -.25f, .12f, 0, -.12f, .25f) },
            new[] { Line(.12f, -.25f, -.12f, 0, .12f, .25f) },
            new[] { Line(0, .29f, 0, -.29f), Line(-.2f, -.09f, 0, -.29f, .2f, -.09f) },
            new[] { Line(0, -.29f, 0, .29f), Line(-.2f, .09f, 0, .29f, .2f, .09f) },
            new[] { Line(-.29f, 0, .29f, 0), Line(.09f, -.2f, .29f, 0, .09f, .2f) },
            new[] { Line(0, -.29f, 0, .29f), Line(-.2f, -.09f, 0, -.29f, .2f, -.09f), Line(-.2f, .09f, 0, .29f, .2f, .09f) },
            new[] { new Path(true, 0, new Vector2(-.16f, -.28f), new Vector2(.32f, 0), new Vector2(-.16f, .28f)) },
            new[] { new Path(true, 0, new Vector2(-.28f, -.16f), new Vector2(.28f, -.16f), new Vector2(0, .32f)) }
        };

        internal static Path[] Get(IconShape shape) {
            if ((uint)shape >= paths.Length) throw new ArgumentOutOfRangeException(nameof(shape));
            return paths[(int)shape];
        }

        internal static Rect Fit(Rect rect) {
            float side = Mathf.Max(0, Mathf.Min(rect.width, rect.height));
            return new Rect(rect.center - Vector2.one * (side * .5f), Vector2.one * side);
        }

        internal static Vector2 Map(Vector2 point, Rect square, bool disk) {
            return square.center + point * (square.width * (disk ? DiskScale : 1));
        }

        // The GPU evaluates the union, so translucent crossing strokes do not darken twice.
        internal static float Distance(Vector2 point, IconShape shape) {
            float result = float.PositiveInfinity;
            foreach (var path in Get(shape)) {
                if (path.radius > 0) {
                    result = Mathf.Min(result, Mathf.Abs((point - path.points[0]).magnitude - path.radius) - Stroke * .5f);
                    continue;
                }
                float distance = float.PositiveInfinity;
                bool inside = false;
                int count = path.points.Length;
                for (int i = 0; i < (path.filled ? count : count - 1); i++) {
                    Vector2 a = path.points[i], b = path.points[(i + 1) % count];
                    Vector2 edge = b - a, delta = point - a;
                    float along = Mathf.Clamp01(Vector2.Dot(delta, edge) / edge.sqrMagnitude);
                    distance = Mathf.Min(distance, (delta - edge * along).magnitude);
                    if (path.filled && (a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                }
                result = Mathf.Min(result, path.filled ? (inside ? -distance : distance) : distance - Stroke * .5f);
            }
            return result;
        }

        private static Path Line(params float[] coordinates) {
            var points = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]);
            return new Path(false, 0, points);
        }
    }
}