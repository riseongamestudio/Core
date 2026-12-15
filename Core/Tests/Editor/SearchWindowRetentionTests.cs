using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RiseOn.Utility.Editor.SearchWindow;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Tests {
    internal sealed class SearchWindowRetentionTests {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private LifecycleHost host;
        private SearchWindow picker;

        [SetUp]
        public void SetUp() {
            host = ScriptableObject.CreateInstance<LifecycleHost>();
            host.position = new Rect(-10000, -10000, 340, 200);
            host.ShowUtility();
        }

        [TearDown]
        public void TearDown() {
            if (picker) Invoke("Dismiss", false);
            if (picker) picker.Close();
            if (host) host.Close();
        }

        [TestCase(SearchWindowMode.Window)]
        [TestCase(SearchWindowMode.DropDown)]
        public void NavigationReleasesDiscardedPages(SearchWindowMode mode) {
            Open(() => ChoiceSearchWindow.Open(new Rect(10, 10, 300, 20), "Retention", Choices(0), (int _) => { }, mode: mode));
            var old = new List<WeakReference>();
            for (var cycle = 0; cycle < 20; cycle++) {
                Navigate(this, old);
                Render();
                AssertLiveSchedules();
            }
            AssertCollected(old, "navigation");

            [MethodImpl(MethodImplOptions.NoInlining)]
            static void Navigate(SearchWindowRetentionTests context, List<WeakReference> old) {
                var page = context.Field<object>("page");
                old.Add(new WeakReference(page));
                context.QueueDelayedWork(page);
                var items = (List<SearchNode>)page.GetType().GetField("Items").GetValue(page);
                context.Invoke("NavigateInto", items.Single(item => item.HasChildren));
                context.Invoke("FinishAnimation");
                context.Invoke("NavigateBack");
                context.Invoke("FinishAnimation");
                context.AssertReleased(page);
            }
        }

        [Test]
        public void TabChangesReleaseDiscardedPages() {
            Open(() => RetentionTabsWindow.Open());
            var old = new List<WeakReference>();
            for (var cycle = 0; cycle < 40; cycle++) {
                SwitchTab(this, old, 1 - Field<int>("activeSectionIndex"));
                Render();
                AssertLiveSchedules();
            }
            AssertCollected(old, "tabs");

            [MethodImpl(MethodImplOptions.NoInlining)]
            static void SwitchTab(SearchWindowRetentionTests context, List<WeakReference> old, int index) {
                var page = context.Field<object>("page");
                old.Add(new WeakReference(page));
                context.QueueDelayedWork(page);
                context.Field<List<ToolbarToggle>>("tabs")[index].value = true;
                context.Invoke("FinishAnimation");
                context.AssertReleased(page);
            }
        }

        [TestCase(SearchWindowMode.Window)]
        [TestCase(SearchWindowMode.DropDown)]
        public void PresentReleasesDiscardedContent(SearchWindowMode mode) {
            Open(() => ChoiceSearchWindow.Open(new Rect(10, 10, 300, 20), "Retention", Choices(0), (int _) => { }, mode: mode));
            var old = new List<WeakReference>();
            for (var cycle = 0; cycle < 40; cycle++) {
                Present(this, old, cycle);
                Render();
                AssertLiveSchedules();
                Assert.That(Field<Dictionary<VisualElement, IVisualElementScheduledItem>>("fades").Count, Is.LessThanOrEqualTo(4));
            }
            // The immediately outgoing content still fades on screen; earlier generations must be gone.
            if (mode is SearchWindowMode.DropDown) old.RemoveRange(old.Count - 2, 2);
            AssertCollected(old, "Present");

            [MethodImpl(MethodImplOptions.NoInlining)]
            static void Present(SearchWindowRetentionTests context, List<WeakReference> old, int cycle) {
                var page = context.Field<object>("page");
                old.Add(new WeakReference(page));
                old.Add(new WeakReference(context.Field<VisualElement>("controls")));
                context.QueueDelayedWork(page);
                ((ChoiceSearchWindow)context.picker).Present("Step " + cycle, Choices(cycle + 1), (int _) => { });
                context.AssertReleased(page);
            }
        }

        private void Open(Func<SearchWindow> open) {
            host.Draw = () => {
                host.Draw = null;
                picker = open();
            };
            SearchWindow.repaintNow(host);
            Assert.That((bool)picker, Is.True);
            Render();
        }

        private void Render() {
            SearchWindow.repaintNow(picker);
            var list = Field<EditorWindow>("listWindow");
            if (list) SearchWindow.repaintNow(list);
        }

        private void QueueDelayedWork(object page) {
            var list = (ListView)page.GetType().GetField("List").GetValue(page);
            var retry = (IVisualElementScheduledItem)Invoke("Schedule", list, (Action)(() => GC.KeepAlive(page)), false);
            retry.StartingIn(60000);
            page.GetType().GetField("ColumnRetry").SetValue(page, retry);
        }

        private void AssertReleased(object page) {
            var root = (VisualElement)page.GetType().GetField("Root").GetValue(page);
            Assert.That(Field<HashSet<IVisualElementScheduledItem>>("scheduled").Any(item => item.element == root || root.Contains(item.element)), Is.False, "Discarded pages must release repeating and pending one-shot work.");
            Assert.That(page.GetType().GetField("ColumnRetry").GetValue(page), Is.Null);
            Assert.That(Field<List<Action>>("afterFitting").Any(action => References(action, page)), Is.False);
            // Geometry or input delivered during the outgoing fade must not restart page work.
            typeof(SearchWindow).GetMethod("UpdateColumns", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { page });
            Assert.That(Field<HashSet<IVisualElementScheduledItem>>("scheduled").Any(item => item.element == root || root.Contains(item.element)), Is.False);

            static bool References(Action action, object page) {
                return action.Target != null && action.Target.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Any(field => ReferenceEquals(field.GetValue(action.Target), page));
            }
        }

        private void AssertLiveSchedules() {
            Assert.That((bool)picker, Is.True, "The picker must stay open throughout the retention check.");
            var scheduled = Field<HashSet<IVisualElementScheduledItem>>("scheduled");
            Assert.That(scheduled.Count(item => item.element.panel == null), Is.Zero);
            Assert.That(scheduled.Count, Is.LessThanOrEqualTo(12), "Only live content and its outgoing fade may own work.");
        }

        private void AssertCollected(List<WeakReference> old, string operation) {
            // Move focus to live content before checking the old controls' lifetime.
            picker.rootVisualElement.Focus();
            Render();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var alive = old.Count(reference => reference.IsAlive);
            Debug.Log($"POPFIX_RETENTION {operation}: alive={alive}/{old.Count}; retained={string.Join(",", old.Select((reference, index) => reference.IsAlive ? index + ":" + reference.Target.GetType().Name : null).Where(name => name != null))}");
            Assert.That(alive, Is.Zero, "Discarded pages and content must be collectible while the picker stays open.");
        }

        private T Field<T>(string name) => (T)typeof(SearchWindow).GetField(name, Private).GetValue(picker);
        private object Invoke(string name, params object[] args) => typeof(SearchWindow).GetMethod(name, Private).Invoke(picker, args);

        private static SearchChoice<int>[] Choices(int value) => new[] {
            new SearchChoice<int>("Folder/First", value), new SearchChoice<int>("Folder/Second", value + 1), new SearchChoice<int>("Leaf", value + 2)
        };
    }

    internal sealed class RetentionTabsWindow : SearchWindow {
        internal static RetentionTabsWindow Open() {
            var window = CreateInstance<RetentionTabsWindow>();
            window.Show(new Rect(10, 10, 300, 20), "Tabs", _ => { }, new Vector2(320, 240), mode: SearchWindowMode.Window);
            return window;
        }

        protected override void RegisterSections() {
            AddSection("First", ctx => ctx.Complete(Tree("First")));
            AddSection("Second", ctx => ctx.Complete(Tree("Second")));

            static SearchNode Tree(string label) {
                var root = new SearchNode { Label = label };
                root.AddInFolder(string.Empty, new SearchNode { Label = "Leaf" });
                return root;
            }
        }

    }
}