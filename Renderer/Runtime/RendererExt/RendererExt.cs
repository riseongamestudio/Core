using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using RiseOn.Core;
using Sirenix.OdinInspector;
using Debug = UnityEngine.Debug;

namespace RiseOn.Core.Renderer {
    [ExecuteAlways]
    [HideMonoScript]
    public abstract partial class RendererExt<TRenderer> : MonoBehaviour where TRenderer : UnityEngine.Renderer {
        #region CREATE & SETUP RENDERER

        protected virtual Vector3 RdrNomLocScale => Vector3.one;

        private void CreateRenderer() {
            Rdr = UndoUtility.CreateGameObjectUndo(nameof(UnityEngine.Renderer)).AddComponentUndo<TRenderer>();

            SetParentRdrThenUpdate(resetScale: true);
        }

        private void SetParentRdrThenUpdate(bool resetScale) {
            Rdr.transform.RecordForUndo();

            Rdr.transform.SetParentUndo(transform);
            if (resetScale) Rdr.transform.localScale = Vector3.one;

            Rdr.transform.MarkDirty();

            UpdateRdrPosFromPivot();
        }

        private bool IsNeedApplyRdrLocScaleToThis() {
            return Rdr != null
                && Rdr.transform.parent == transform
                && Rdr.transform.localScale != RdrNomLocScale;
        }

        protected void TryApplyRdrLocScaleToThis() {
            if (IsNeedApplyRdrLocScaleToThis()) {
                UndoUtility.RecordForUndo(transform, Rdr.transform);

                transform.localScale     = Vector3.Scale(transform.localScale, Rdr.transform.localScale.Div(RdrNomLocScale));
                Rdr.transform.localScale = RdrNomLocScale;

                UndoUtility.MarkDirty(transform, Rdr.transform);
            }
        }

        protected virtual void Reset() {
            if (null == Rdr
             && null == (Rdr = transform.Find(nameof(UnityEngine.Renderer))?.GetComponent<TRenderer>())) {
                CreateRenderer();
            }
        }

        #endregion

        #region PROPERTIES

        [SerializeField, SectionGroup("Renderer"), OnValueChanged(nameof(UpdateRdrPosFromPivot)), OnValueChanged(nameof(TryBlockRdrTransEditor))]
        private TRenderer rdr;

        public TRenderer Rdr {
            get => rdr;
            set {
                SetThisPropThenUpdate(ref rdr, value);
                TryBlockRdrTransEditor();
            }
        }

        [SerializeField, SectionGroup("Renderer"), OnValueChanged(nameof(UpdateRdrPosFromPivot))]
        private PivotOverrideMode pivot;

        public PivotOverrideMode Pivot { get => pivot; set => SetThisPropThenUpdate(ref pivot, value); }

        [HideLabel, Indent, ShowIf(nameof(Pivot), PivotOverrideMode.Custom)]
        [SerializeField, SectionGroup("Renderer"), OnValueChanged(nameof(UpdateRdrPosFromPivot))]
        private Vector2 customPivot = new(0.5f, 0.5f);

        public Vector2 CustomPivot { get => customPivot; set => SetThisPropThenUpdate(ref customPivot, value); }

        protected void SetThisPropThenUpdate<T>(ref T orgVal, T newVal) {
            if (EqualityComparer<T>.Default.Equals(orgVal, newVal)) return;

            this.RecordForUndo();
            orgVal = newVal;
            this.MarkDirty();

            UpdateRdrPosFromPivot();
        }

        #endregion

        #region RENDERER PROPERTIES

        protected abstract Sprite GetSprite();
        protected abstract void SetSprite(Sprite value);
        public Sprite Sprite { get => GetSprite(); set => SetRdrPropThenUpdate(GetSprite, SetSprite, value); }

        protected abstract bool GetFlipX();
        protected abstract void SetFlipX(bool value);
        public virtual bool FlipX { get => GetFlipX(); set => SetRdrPropThenUpdate(GetFlipX, SetFlipX, value); }

        protected abstract bool GetFlipY();
        protected abstract void SetFlipY(bool value);
        public virtual bool FlipY { get => GetFlipY(); set => SetRdrPropThenUpdate(GetFlipY, SetFlipY, value); }

        protected void SetRdrPropThenUpdate<T>(Func<T> getter, Action<T> setter, T newVal) {
            if (EqualityComparer<T>.Default.Equals(getter(), newVal)) return;

            Rdr.RecordForUndo();
            setter(newVal);
            Rdr.MarkDirty();

            UpdateRdrPosFromPivot();
        }

        #endregion

        #region TRACK RENDERER PROPS IN EDITOR

        #if UNITY_EDITOR

        private Vector2 prevPivotEditor;
        private float prevPpuEditor;

        #endif

        protected virtual void LateUpdate() {
            #if UNITY_EDITOR

            if (IsNeedUpdateRdrTrackingProps(this)) {
                UpdateRdrPosFromPivot();
                UpdateRdrTrackingProps(this);
            }

            static bool IsNeedUpdateRdrTrackingProps(RendererExt<TRenderer> context) {
                if (context.Rdr == null) return false;

                if (context.Rdr.transform.hasChanged) return true;
                if (context.Rdr.transform.localRotation != Quaternion.identity) return true;
                if (context.IsNeedApplyRdrLocScaleToThis()) return true;

                if (context.Sprite == null) return false;

                if (context.Sprite.pivot != context.prevPivotEditor) return true;
                if (!Mathf.Approximately(context.Sprite.pixelsPerUnit, context.prevPpuEditor)) return true;

                return false;
            }

            static void UpdateRdrTrackingProps(RendererExt<TRenderer> context) {
                if (context.Sprite != null) {
                    context.prevPivotEditor = context.Sprite.pivot;
                    context.prevPpuEditor   = context.Sprite.pixelsPerUnit;
                }

                context.Rdr.transform.hasChanged = false;
            }
            #endif
        }

        #endregion

        protected virtual void OnEnable() {
            if (this.IsPlaying()) UpdateRdrPosFromPivot();
            else TryBlockRdrTransEditor();
        }

        protected virtual void OnDisable() {
            #if UNITY_EDITOR

            RestoreRdrFlags();
            if (rdrEditor != null) {
                DestroyImmediate(rdrEditor);
                rdrEditor = null;
            }

            #endif
        }

        [Button]
        public void UpdateRdrPosFromPivot() {
            if (Rdr == null) return;

            if (Rdr.transform.localRotation != Quaternion.identity) {
                Rdr.transform.RecordForUndo();
                Rdr.transform.localRotation = Quaternion.identity;
                Rdr.transform.MarkDirty();
            }

            TryApplyRdrLocScaleToThis();

            if (Sprite == null) return;

            if (Pivot is PivotOverrideMode.Unchanged) {
                SetRdrLocPos(Rdr, Vector3.zero);
                return;
            }

            var locPos = Rdr.localBounds.size * (Sprite.pivot / Sprite.bounds.size / Sprite.pixelsPerUnit - Pivot switch {
                PivotOverrideMode.Center      => new(0.5f, 0.5f)
              , PivotOverrideMode.TopLeft     => new(0f, 1f)
              , PivotOverrideMode.Top         => new(0.5f, 1f)
              , PivotOverrideMode.TopRight    => new(1f, 1f)
              , PivotOverrideMode.Left        => new(0f, 0.5f)
              , PivotOverrideMode.Right       => new(1f, 0.5f)
              , PivotOverrideMode.BottomLeft  => new(0f, 0f)
              , PivotOverrideMode.Bottom      => new(0.5f, 0f)
              , PivotOverrideMode.BottomRight => new(1f, 0f)
              , PivotOverrideMode.Custom      => CustomPivot

              , _ => throw new ArgumentOutOfRangeException()
            });

            if (FlipX) locPos.x = -locPos.x;
            if (FlipY) locPos.y = -locPos.y;

            SetRdrLocPos(Rdr, locPos);

            static void SetRdrLocPos(TRenderer renderer, Vector3 rdrLocPos) {
                if (renderer.transform.localPosition == rdrLocPos) return;

                renderer.transform.RecordForUndo();
                renderer.transform.localPosition = rdrLocPos;
                renderer.transform.MarkDirty();
            }
        }

        [Conditional("UNITY_EDITOR")]
        private void TryBlockRdrTransEditor() {
            #if UNITY_EDITOR

            if (!isActiveAndEnabled || Application.isPlaying) {
                RestoreRdrFlags();
                return;
            }

            if (blockedRenderer != Rdr) RestoreRdrFlags();
            if (Rdr != null && blockedRenderer == null) {
                blockedRenderer = Rdr;
                addedTransformFlags = HideFlags.NotEditable & ~Rdr.transform.hideFlags;
                addedRendererFlags = HideFlags.HideInInspector & ~Rdr.hideFlags;
                Rdr.transform.hideFlags |= addedTransformFlags;
                Rdr.hideFlags |= addedRendererFlags;
            }

            #endif
        }
    }
}