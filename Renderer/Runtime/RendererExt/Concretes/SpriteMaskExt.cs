#if !UNITY_6000_7_OR_NEWER || RISEON_SPRITEMASK
using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace RiseOn.Core.Renderer {
    public class SpriteMaskExt : RendererExt<SpriteMask> {
        #region RENDERER PROPERTIES

        protected override Sprite GetSprite() => Rdr.sprite;
        protected override void SetSprite(Sprite value) => Rdr.sprite = value;
        protected override bool GetFlipX() => throw new Exception($"RiseOn {GetType().Name}: This function should never be called! (possibly logic error)");
        protected override void SetFlipX(bool value) => throw new Exception($"RiseOn {GetType().Name}: This function should never be called! (possibly logic error)");
        protected override bool GetFlipY() => throw new Exception($"RiseOn {GetType().Name}: This function should never be called! (possibly logic error)");
        protected override void SetFlipY(bool value) => throw new Exception($"RiseOn {GetType().Name}: This function should never be called! (possibly logic error)");

        #endregion

        [SerializeField, HideInInspector]
        private bool flipX, flipY;

        [ShowInInspector]
        public override bool FlipX {
            get => flipX;
            set {
                if (flipX == value) return;
                TryApplyRdrLocScaleToThis();
                this.RecordForUndo();
                flipX = value;
                ApplyFlip();
            }
        }

        [ShowInInspector]
        public override bool FlipY {
            get => flipY;
            set {
                if (flipY == value) return;
                TryApplyRdrLocScaleToThis();
                this.RecordForUndo();
                flipY = value;
                ApplyFlip();
            }
        }

        private void ApplyFlip() {
            this.MarkDirty();
            if (Rdr == null) return;

            Rdr.transform.RecordForUndo();
            Rdr.transform.localScale = RdrNomLocScale;
            UpdateRdrPosFromPivot();
            UndoUtility.MarkDirty(this, Rdr.transform);
        }

        protected override Vector3 RdrNomLocScale => new(
            FlipX ? -1 : 1
          , FlipY ? -1 : 1
          , 1
        );
    }
}
#endif