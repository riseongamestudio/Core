using System;
using LitMotion;
using UnityEngine;

namespace RiseOn.Utility.LitMotion {
    /// <summary>
    /// An <see cref="Ease"/> of LitMotion, or a curve drawn by hand when it is <see cref="Ease.CustomAnimationCurve"/>.
    /// </summary>
    [Serializable]
    public struct EaseExt {
        [SerializeField]
        internal Ease ease;

        [SerializeField]
        internal AnimationCurve curve;

        internal bool IsCustom => ease is Ease.CustomAnimationCurve;

        /// <summary>
        /// The ease, with an <see cref="AnimationCurve.EaseInOut"/> curve from (0, 0) to (1, 1) used when the ease is <see cref="Ease.CustomAnimationCurve"/>.
        /// </summary>
        public EaseExt(Ease ease) : this(ease, AnimationCurve.EaseInOut(0f, 0f, 1f, 1f)) { }

        /// <summary>
        /// The ease, and the curve used when the ease is <see cref="Ease.CustomAnimationCurve"/>.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="curve"/> is null.</exception>
        public EaseExt(Ease ease, AnimationCurve curve) {
            this.ease  = ease;
            this.curve = curve ?? throw new ArgumentNullException(nameof(curve));
        }

        public float Evaluate(float t) {
            return IsCustom ? curve.Evaluate(t) : EaseUtility.Evaluate(t, ease);
        }
    }
}