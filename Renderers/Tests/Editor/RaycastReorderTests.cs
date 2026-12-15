using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RiseOn.Utility.Renderers.Tests {
    internal sealed class RaycastReorderTests {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void ReorderingRequiresDestinationPriorityKeys(bool rewritePriority, bool sameSortingOrder) {
            var host = new GameObject("Raycast camera", typeof(Camera));
            var events = new GameObject("Raycast events", typeof(EventSystem));
            var frontOrder = sameSortingOrder ? 0 : 10;
            var front = Hit("Front", frontOrder, 0);
            var back = Hit("Back", 0, 1);
            try {
                var camera = host.GetComponent<Camera>();
                camera.orthographic = true;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.pixelRect = new Rect(0, 0, 320, 240);
                var raycaster = host.AddComponent<ReorderRaycaster>();
                raycaster.rewritePriority = rewritePriority;
                Physics2D.SyncTransforms();
                var data = new PointerEventData(events.GetComponent<EventSystem>()) { position = camera.WorldToScreenPoint(Vector3.zero) };
                var ray = camera.ScreenPointToRay(data.position);
                Debug.Log($"Raycast fixture: rect={camera.pixelRect}, point={data.position}, ray={ray}, collider={front.GetComponent<BoxCollider2D>().size}/{front.GetComponent<BoxCollider2D>().bounds}, hits={Physics2D.GetRayIntersectionAll(ray).Length}");
                var results = new List<RaycastResult>();
                events.GetComponent<EventSystem>().RaycastAll(data, results);
                Assert.That(results.Count, Is.EqualTo(2));
                Assert.That(results[0].gameObject, Is.SameAs(rewritePriority ? back : front));
                Assert.That(results[0].sortingOrder, Is.EqualTo(frontOrder));
                Assert.That(results[0].depth, Is.EqualTo(2));
                Assert.That(results[0].distance, Is.EqualTo(-camera.ScreenPointToRay(data.position).origin.z).Within(0.01f));
                Assert.That(results[0].worldPosition.z, Is.EqualTo(rewritePriority ? 1 : 0).Within(0.01f));
            } finally {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(events);
                Object.DestroyImmediate(front);
                Object.DestroyImmediate(back);
            }

            static GameObject Hit(string name, int order, float z) {
                var value = new GameObject(name, typeof(SpriteRenderer), typeof(BoxCollider2D));
                value.transform.position = new Vector3(0, 0, z);
                value.GetComponent<SpriteRenderer>().sortingOrder = order;
                value.GetComponent<BoxCollider2D>().size = Vector2.one;
                return value;
            }
        }
    }

    [ExecuteAlways]
    internal sealed class ReorderRaycaster : RenderOrder2DRaycaster {
        internal bool rewritePriority;
        public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList) {
            var start = resultAppendList.Count;
            base.Raycast(eventData, resultAppendList);
            Assert.That(resultAppendList.Count - start, Is.EqualTo(2));
            var first = resultAppendList[start];
            var second = resultAppendList[start + 1];
            resultAppendList[start] = Move(second, first, rewritePriority);
            resultAppendList[start + 1] = Move(first, second, rewritePriority);

            static RaycastResult Move(RaycastResult hit, RaycastResult destination, bool rewritePriority) {
                hit.index = destination.index;
                if (rewritePriority) {
                    hit.depth = destination.depth;
                    hit.sortingLayer = destination.sortingLayer;
                    hit.sortingOrder = destination.sortingOrder;
                    hit.distance = destination.distance;
                }
                return hit;
            }
        }
    }
}