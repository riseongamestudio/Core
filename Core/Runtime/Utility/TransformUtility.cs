using UnityEngine;

namespace RiseOn.Utility {
    public static partial class TransformUtility {
        public static void ResetLocalValues(this Transform target) {
            target.localPosition = Vector3.zero;
            target.localRotation = Quaternion.identity;
            target.localScale    = Vector3.one;
        }
    }
}