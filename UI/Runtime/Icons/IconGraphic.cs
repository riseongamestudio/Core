using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Utility.UI {
    /// <summary>A uGUI vector mark using Core icon paths and derivative antialiasing.</summary>
    [AddComponentMenu("RiseOn/UI/Icon"), DisallowMultipleComponent]
    public class IconGraphic : MaskableGraphic {
        [SerializeField] private IconShape shape;
        [SerializeField] private Color diskColor = Color.clear;
        private Material iconMaterial;
        private readonly Vector4[] segments = new Vector4[12];

        public IconShape Shape {
            get => shape;
            set { IconGeometry.Get(value); if (shape == value) return; shape = value; SetMaterialDirty(); }
        }

        /// <summary>A transparent color leaves only the mark.</summary>
        public Color DiskColor {
            get => diskColor;
            set { if (diskColor == value) return; diskColor = value; SetMaterialDirty(); }
        }

        public override Material defaultMaterial {
            get {
                if (iconMaterial == null) iconMaterial = new Material(Resources.Load<Shader>("RiseOnIcon")) { hideFlags = HideFlags.HideAndDontSave };
                return iconMaterial;
            }
        }

        protected override void UpdateMaterial() {
            // Configure before MaskableGraphic copies the material for its stencil state.
            var target = defaultMaterial;
            System.Array.Clear(segments, 0, segments.Length);
            int count = 0;
            Vector4 circle = Vector4.zero;
            bool polygon = false;
            foreach (var path in IconGeometry.Get(shape)) {
                if (path.radius > 0) {
                    circle = new Vector4(path.points[0].x, path.points[0].y, path.radius, 1);
                    continue;
                }
                polygon |= path.filled;
                for (int i = 0; i < (path.filled ? path.points.Length : path.points.Length - 1); i++) {
                    Vector2 a = path.points[i], b = path.points[(i + 1) % path.points.Length];
                    segments[count++] = new Vector4(a.x, a.y, b.x, b.y);
                }
            }
            Configure(target, segments, count, circle, polygon, diskColor);
            base.UpdateMaterial();
            var rendered = materialForRendering;
            if (rendered != target && material == target) Configure(rendered, segments, count, circle, polygon, diskColor);

            static void Configure(Material target, Vector4[] segments, int count, Vector4 circle, bool polygon, Color diskColor) {
                target.SetVectorArray("_Segments", segments);
                target.SetInt("_SegmentCount", count);
                target.SetVector("_Circle", circle);
                target.SetFloat("_Polygon", polygon ? 1 : 0);
                target.SetFloat("_Stroke", IconGeometry.Stroke);
                target.SetFloat("_DiskRadius", IconGeometry.DiskRadius);
                target.SetFloat("_DiskScale", diskColor.a > 0 ? IconGeometry.DiskScale : 1);
                target.SetColor("_DiskColor", diskColor);
            }
        }

        protected override void OnPopulateMesh(VertexHelper helper) {
            helper.Clear();
            Rect square = IconGeometry.Fit(GetPixelAdjustedRect());
            helper.AddVert(new Vector3(square.xMin, square.yMin), color, new Vector2(-.5f, .5f));
            helper.AddVert(new Vector3(square.xMin, square.yMax), color, new Vector2(-.5f, -.5f));
            helper.AddVert(new Vector3(square.xMax, square.yMax), color, new Vector2(.5f, -.5f));
            helper.AddVert(new Vector3(square.xMax, square.yMin), color, new Vector2(.5f, .5f));
            helper.AddTriangle(0, 1, 2);
            helper.AddTriangle(2, 3, 0);
        }

        protected override void OnDisable() {
            base.OnDisable();
            ReleaseMaterial();
        }

        protected override void OnDestroy() {
            base.OnDestroy();
            ReleaseMaterial();
        }

        private void ReleaseMaterial() {
            if (iconMaterial == null) return;
            if (Application.isPlaying) Destroy(iconMaterial);
            else DestroyImmediate(iconMaterial);
            iconMaterial = null;
        }
    }
}