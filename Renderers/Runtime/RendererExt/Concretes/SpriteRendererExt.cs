using UnityEngine;

namespace RiseOn.Utility.Renderers {
    public class SpriteRendererExt : RendererExt<SpriteRenderer> {
        #region RENDERER PROPERTIES

        protected override Sprite GetSprite() => Rdr.sprite;
        protected override void SetSprite(Sprite value) => Rdr.sprite = value;
        protected override bool GetFlipX() => Rdr.flipX;
        protected override void SetFlipX(bool value) => Rdr.flipX = value;
        protected override bool GetFlipY() => Rdr.flipY;
        protected override void SetFlipY(bool value) => Rdr.flipY = value;

        public SpriteDrawMode DrawMode {
            get => Rdr.drawMode;
            set {
                if (Rdr.drawMode == value) return;

                UndoUtility.RecordForUndo(transform, Rdr, Rdr.transform);

                Rdr.drawMode = value;

                TryApplyRdrLocScaleToThis();

                UndoUtility.MarkDirty(transform, Rdr, Rdr.transform);

                UpdateRdrPosFromPivot();
            }
        }

        private Vector2 GetSize() => Rdr.size;
        public Vector2 Size {
            get => GetSize();
            set {
                SetRdrPropThenUpdate(GetSize, value => SetSize(this, value), value);

                static void SetSize(SpriteRendererExt context, Vector2 value) {
                    context.Rdr.size = value;
                }
            }
        }

        #endregion
    }
}