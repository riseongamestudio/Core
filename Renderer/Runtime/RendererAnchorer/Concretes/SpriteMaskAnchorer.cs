#if !UNITY_6000_7_OR_NEWER || RISEON_SPRITEMASK
using UnityEngine;

namespace RiseOn.Core.Renderer {
    public class SpriteMaskAnchorer : RendererAnchorer<SpriteMask> {
        protected override Matrix4x4 GetTargetL2WMatrix() {
            if (Target == null) return Matrix4x4.identity;

            return
                Target.transform.localToWorldMatrix
              * Matrix4x4.Translate(Target.localBounds.min.With(2, 0));
        }

        protected override Vector2 GetTargetSize() {
            if (Target == null) return Vector2.zero;

            return Target.localBounds.size;
        }
    }
}
#endif