using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Utility.UI {
    [RequireComponent(typeof(RectTransform))]
    public class RebuildLayoutFixer : MonoBehaviour {
        protected virtual void Update() {
            Fix();
            enabled = false;
        }

        [Button]
        public void Fix() {
            LayoutRebuilder.ForceRebuildLayoutImmediate(GetComponent<RectTransform>());
        }
    }
}