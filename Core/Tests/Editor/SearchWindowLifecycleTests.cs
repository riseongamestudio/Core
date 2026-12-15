using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using RiseOn.Utility.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Tests {
    internal sealed class SearchWindowLifecycleTests {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private LifecycleHost host;
        private ChoiceSearchWindow picker;
        private int picked;

        [SetUp]
        public void SetUp() {
            host = ScriptableObject.CreateInstance<LifecycleHost>();
            host.position = new Rect(-10000, -10000, 340, 200);
            host.ShowUtility();
            picked = 0;
        }

        [TearDown]
        public void TearDown() {
            if (picker) picker.Close();
            if (host) host.Close();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SelectionAtOpeningSettlingCloses(bool finishOpeningFirst) {
            Open();
            Draw();
            var opening = BeginOpening();
            Assert.That(opening, Is.Not.Null);
            Thread.Sleep(180);
            opening(); // Final frame; its settling repaint is still pending.
            if (finishOpeningFirst) opening();

            Pick();
            var closing = Callback("moving");
            Assert.That(closing, Is.Not.Null);
            if (!finishOpeningFirst) opening(); // A captured invocation can outlive its subscription.
            Assert.That(Callback("moving"), Is.SameAs(closing));
            FinishClose();
        }

        [Test]
        public void SelectionReentersSettlingRepaint() {
            Open();
            Draw();
            var opening = BeginOpening();
            Thread.Sleep(180);
            opening();
            var armed = false;
            picker.rootVisualElement.Add(new IMGUIContainer(() => {
                if (!armed || Event.current.type != EventType.Repaint) return;
                armed = false;
                Pick();
            }) { style = { height = 20 } });
            Draw();
            armed = true;
            opening();
            Assert.That(armed, Is.False, "Selection must run inside the synchronous settling repaint.");
            Assert.That(picked, Is.EqualTo(1));
            Assert.That(Callback("moving"), Is.Not.Null);
            FinishClose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeferredOpeningCannotReplaceClose(bool duringFitting) {
            var before = EditorApplication.delayCall?.GetInvocationList() ?? Array.Empty<Delegate>();
            Open(); // Show runs in OnGUI and queues Unfold.
            var deferred = (EditorApplication.delayCall?.GetInvocationList() ?? Array.Empty<Delegate>()).Except(before).ToArray();
            Assert.That(deferred, Is.Not.Empty);
            Draw();
            var partial = BeginOpening();
            Thread.Sleep(10);
            partial();
            var fit = Callback("fitting");
            Assert.That(fit, Is.Not.Null);
            if (duringFitting) {
                var armed = true;
                picker.rootVisualElement.Add(new IMGUIContainer(() => {
                    if (!armed || Event.current.type != EventType.Repaint) return;
                    armed = false;
                    Pick();
                }) { style = { height = 20 } });
                fit();
                Assert.That(armed, Is.False);
            } else Pick();

            var closing = Callback("moving");
            foreach (var callback in deferred) ((EditorApplication.CallbackFunction)callback)();
            fit();
            Assert.That(Callback("moving"), Is.SameAs(closing));
            Assert.That(Callback("fitting"), Is.Null);
            FinishClose();
            foreach (var callback in deferred) ((EditorApplication.CallbackFunction)callback)();
            fit(); // A captured callback also stays inert after native destruction.
        }

        [Test]
        public void ReplacedMoveDoesNotComplete() {
            Open();
            Draw();
            var completed = 0;
            var move = typeof(SearchWindow).GetMethod("MoveTo", Private);
            move.Invoke(picker, new object[] { 100f, 40f, 80f, .001, (Action)(() => completed++) });
            var stale = Callback("moving");
            Thread.Sleep(5);
            stale();
            Pick();
            stale();
            Assert.That(completed, Is.Zero);
            FinishClose();
        }

        [Test]
        public void PendingCancelKeepsReentrantRequest() {
            var first = ScriptableObject.CreateInstance<ChoiceSearchWindow>();
            var second = ScriptableObject.CreateInstance<ChoiceSearchWindow>();
            var third = ScriptableObject.CreateInstance<ChoiceSearchWindow>();
            var calls = new System.Collections.Generic.List<int>();
            var flush = typeof(SearchWindow).GetMethod("RunPendingCancel", BindingFlags.Static | BindingFlags.NonPublic);
            try {
                flush.Invoke(null, null);
                Queue(first, () => { calls.Add(1); Queue(third, () => calls.Add(3)); });
                Queue(second, () => calls.Add(2));
                flush.Invoke(null, null);
                Assert.That(calls, Is.EqualTo(new[] { 1, 2, 3 }));
            } finally {
                foreach (var target in new[] { first, second, third }) UnityEngine.Object.DestroyImmediate(target);
                flush.Invoke(null, null);
            }

            static void Queue(SearchWindow target, Action canceled) {
                typeof(SearchWindow).GetField("mode", Private).SetValue(target, SearchWindowMode.DropDown);
                typeof(SearchWindow).GetField("onCanceled", Private).SetValue(target, canceled);
                typeof(SearchWindow).GetMethod("Cancel", Private).Invoke(target, new object[] { true });
            }
        }

        [Test]
        public void ReplacedFitCannotDrainOrStopNewFit() {
            Open();
            Draw();
            var stale = Callback("fitting");
            Assert.That(stale, Is.Not.Null);
            typeof(SearchWindow).GetMethod("StopFitting", Private).Invoke(picker, new object[] { stale });
            typeof(SearchWindow).GetMethod("RefreshView", Private).Invoke(picker, new object[] { false });
            var current = Callback("fitting");
            Assert.That(current, Is.Not.Null.And.Not.SameAs(stale));
            var after = (System.Collections.Generic.List<Action>)typeof(SearchWindow).GetField("afterFitting", Private).GetValue(picker);
            var completed = 0;
            after.Add(() => completed++);
            stale();
            Assert.That(Callback("fitting"), Is.SameAs(current));
            Assert.That(completed, Is.Zero);
            Pick();
            FinishClose();
        }

        [Test]
        public void FittingContinuationKeepsNewLayoutRequest() {
            Open();
            Draw();
            var fit = Callback("fitting");
            Assert.That(fit, Is.Not.Null);
            var after = (System.Collections.Generic.List<Action>)typeof(SearchWindow).GetField("afterFitting", Private).GetValue(picker);
            var queued = false;
            var completed = 0;
            after.Clear();
            after.Add(() => {
                queued = true;
                typeof(SearchWindow).GetMethod("RefreshView", Private).Invoke(picker, new object[] { false });
                after.Add(() => completed++);
            });
            for (var i = 0; i < 20 && !queued; i++) fit();
            Assert.That(queued, Is.True);
            Assert.That(Callback("fitting"), Is.SameAs(fit), "A new layout request must keep its worker alive.");
            Assert.That(completed, Is.Zero);
            for (var i = 0; i < 20 && Callback("fitting") != null; i++) fit();
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(Callback("fitting"), Is.Null);
            Pick();
            FinishClose();
        }

        private void Open() {
            host.Draw = () => {
                host.Draw = null;
                picker = ChoiceSearchWindow.Open(new Rect(10, 10, 300, 20), "Lifecycle",
                    new[] { new SearchChoice<int>("First", 1), new SearchChoice<int>("Second", 2) },
                    (int _) => picked++, selected: 1);
            };
            SearchWindow.repaintNow(host);
            Assert.That(picker, Is.Not.Null);
        }

        private void Draw() {
            SearchWindow.repaintNow(picker);
            foreach (var list in Resources.FindObjectsOfTypeAll<EditorWindow>().Where(item => item.GetType().Name == "SearchListWindow")) SearchWindow.repaintNow(list);
        }

        private void Pick() {
            using var key = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
            picker.rootVisualElement.SendEvent(key);
            Assert.That(picked, Is.EqualTo(1));
        }

        private EditorApplication.CallbackFunction Callback(string name) => (EditorApplication.CallbackFunction)typeof(SearchWindow).GetField(name, Private).GetValue(picker);

        private EditorApplication.CallbackFunction BeginOpening() {
            var anchor = (float)typeof(SearchWindow).GetField("anchor", Private).GetValue(picker);
            typeof(SearchWindow).GetMethod("MoveTo", Private).Invoke(picker, new object[] { anchor + 20f, 60f, 80f, .15, null });
            return Callback("moving");
        }

        private void FinishClose() {
            if (picker == null) {
                Assert.That(picked, Is.EqualTo(1));
                return;
            }
            Thread.Sleep(120);
            var closing = Callback("moving");
            Assert.That(closing, Is.Not.Null);
            closing();
            if (picker) closing();
            Assert.That(picker == null, Is.True, "The selected popup must close after its own final repaint.");
            Assert.That(picked, Is.EqualTo(1));
        }
    }

    internal sealed class LifecycleHost : EditorWindow {
        internal Action Draw;
        private void OnGUI() => Draw?.Invoke();
    }
}