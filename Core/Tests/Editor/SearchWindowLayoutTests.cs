using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Utility.Editor.SearchWindow;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Utility.Tests {
    // Run on a hidden desktop with a graphics device: these assertions use a real editor panel.
    [Category("SearchWindowUI")]
    public class SearchWindowLayoutTests {
        private SearchWindowTestHost window;
        private int picked;
        private const string LongName = "MemberWithAnExtremelyLongNameThatMustRemainReadableInATooltip";
        private const string RowClass = "search-window__row";

        [SetUp] public void Open() {
            window = ScriptableObject.CreateInstance<SearchWindowTestHost>();
            window.Open(new[] {
                new SearchChoice<int>(string.Concat(Enumerable.Repeat(LongName, 20)), 1, hasNextStep: true, tooltip: "Full.Name") { SecondaryLabel = "Vector3", BadgeLabel = "private" },
                new SearchChoice<int>("MemberShort", 2) { SecondaryLabel = "float", BadgeLabel = "internal" },
                new SearchChoice<int>("ZzzOnly", 3)
            }, value => picked = value);
            window.position = new Rect(40, 80, 320, 240);
            Render();
        }

        [TearDown] public void Close() {
            if (window != null) window.Close();
        }

        [Test] public void BrowseAndSearchEllipsizeNameAndKeepColumns() {
            Check(LongRow());
            window.rootVisualElement.Q<TextField>().value = "Member";
            Render();
            Check(LongRow());

            static void Check(VisualElement row) {
                var name = row.Q<Label>(className: "search-window__row-label");
                Assert.That(name.resolvedStyle.textOverflow, Is.EqualTo(TextOverflow.Ellipsis));
                Assert.That(name.isElided, Is.True);
                Assert.That(row.Q<Label>(className: "search-window__row-secondary").text, Is.EqualTo("Vector3"));
                Assert.That(row.Q<Label>(className: "search-window__row-badge").text, Is.EqualTo("private"));
                Assert.That(row[2].layout.width, Is.GreaterThan(20));
                Assert.That(row[3].layout.width, Is.GreaterThan(20));
                Assert.That(((Label)row[3]).isElided, Is.False);
                Assert.That(((Label)row[2]).enableRichText, Is.False);
                Assert.That(row[2].resolvedStyle.fontSize, Is.EqualTo(10));
                Assert.That(row[2].resolvedStyle.opacity, Is.EqualTo(row.ClassListContains("search-window__row--selected") ? 1f : .75f).Within(.01));
                Assert.That(row[3].resolvedStyle.opacity, Is.EqualTo(1));
                Assert.That(row[3].layout.height, Is.EqualTo(16).Within(1));
                Assert.That(row.Q<Label>(className: "search-window__row-badge").worldBound.xMax, Is.LessThanOrEqualTo(row.worldBound.xMax + 1));
            }
        }

        [Test] public void ColumnsAlignAcrossRowsAndSearch() {
            var before = Columns(Rows());
            AssertAlignment(before);
            window.rootVisualElement.Q<TextField>().value = "Member";
            Render();
            var after = Columns(Rows());
            AssertAlignment(after);
            for (var i = 0; i < after.Length; i++) Assert.That(after[i], Is.EqualTo(before[i]));

            static Rect[] Columns(VisualElement[] rows) => rows.SelectMany(row => new[] {
                row.Q<Label>(className: "search-window__row-secondary").layout,
                row.Q<Label>(className: "search-window__row-badge").layout
            }).ToArray();
            static void AssertAlignment(Rect[] columns) {
                for (var i = 2; i < columns.Length; i++) {
                    Assert.That(columns[i].x, Is.EqualTo(columns[i % 2].x).Within(1));
                    Assert.That(columns[i].width, Is.EqualTo(columns[i % 2].width).Within(1));
                }
            }
        }

        [Test] public void NameShrinksBeforeSecondaryAndBadgeStaysInside() {
            window.position = new Rect(40, 80, 700, 240);
            Render();
            var wide = Widths(LongRow());
            window.position = new Rect(40, 80, 320, 240);
            Render();
            var narrow = Widths(LongRow());
            Assert.That(narrow[0], Is.LessThan(wide[0]));
            Assert.That(narrow[1], Is.EqualTo(wide[1]).Within(1));
            Assert.That(narrow[2], Is.EqualTo(wide[2]).Within(1));

            var list = window.rootVisualElement.Q<ListView>();
            // Rebind the same realized rows with a wide type and badge, then constrain the viewport.
            var nodes = (System.Collections.Generic.List<SearchNode>)list.itemsSource;
            nodes[0].SecondaryLabel = new string('W', 100);
            window.rootVisualElement.Q<TextField>().value = "Member";
            Render();
            var secondary = LongRow().Q<Label>(className: "search-window__row-secondary");
            Assert.That(secondary.isElided, Is.True);
            Assert.That(secondary.resolvedStyle.textOverflow, Is.EqualTo(TextOverflow.Ellipsis));
            var badge = LongRow().Q<Label>(className: "search-window__row-badge");
            Assert.That(badge.worldBound.xMax, Is.LessThanOrEqualTo(LongRow().worldBound.xMax + 1));

            static float[] Widths(VisualElement row) => new[] { row[1].layout.width, row[2].layout.width, row[3].layout.width };
        }

        [Test] public void RecycledRowClearsMetadata() {
            var list = window.rootVisualElement.Q<ListView>();
            var row = Rows()[0];
            list.bindItem(row, 2);
            Assert.That(((Label)row[2]).text, Is.Empty);
            Assert.That(((Label)row[3]).text, Is.Empty);
            Assert.That(row[3].style.visibility.value, Is.EqualTo(Visibility.Hidden));
        }

        [Test] public void PlainPageReservesNoColumns() {
            window.rootVisualElement.Q<TextField>().value = "ZzzOnly";
            Render();
            Assert.That(Rows()[0][2].resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(Rows()[0][3].resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(Rows()[0][1].resolvedStyle.minWidth.value, Is.Zero);
        }

        [Test] public void PointerHoverDiffersFromKeyboardSelectionAndEnterPicks() {
            var row = Rows()[1];
            using (var evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = row.worldBound.center })) {
                evt.target = row;
                row.SendEvent(evt);
            }
            Render();
            row = Rows()[1];
            Assert.That(row.ClassListContains("search-window__row--hovered"), Is.True);
            Assert.That(row.ClassListContains("search-window__row--selected"), Is.False);
            var hover = row.resolvedStyle.backgroundColor;
            window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.DownArrow });
            Render();
            var selected = Rows().Single(r => r.ClassListContains("search-window__row--selected"));
            Assert.That(selected.ClassListContains("search-window__row--hovered"), Is.False);
            Assert.That(selected.resolvedStyle.backgroundColor, Is.Not.EqualTo(hover));
            window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
            Assert.That(picked, Is.EqualTo(3));
        }

        [Test] public void SubmenuUsesCenteredVectorAndPreservesRowTooltip() {
            var row = LongRow();
            Assert.That(row[4], Is.TypeOf<IconElement>());
            Assert.That(((IconElement)row[4]).Shape, Is.EqualTo(IconShape.TriangleRight));
            Assert.That(row[4].pickingMode, Is.EqualTo(PickingMode.Ignore));
            Assert.That(row[4].worldBound.center.y, Is.EqualTo(row.worldBound.center.y).Within(1));
            Assert.That(row[4].resolvedStyle.color, Is.EqualTo(row[1].resolvedStyle.color));
            Assert.That(row.tooltip, Is.EqualTo("Full.Name\nVector3\nprivate"));
        }

        [Test] public void RenderedTooltipIncludesFullNameTypeAndAccess() {
            Assert.That(LongRow().tooltip, Is.EqualTo("Full.Name\nVector3\nprivate"));
        }

        [Test] public void SecondaryShrinksAtMainMinimumBeforeBadgeOrEndControls() {
            var nodes = (System.Collections.Generic.List<SearchNode>)window.rootVisualElement.Q<ListView>().itemsSource;
            nodes[0].SecondaryLabel = new string('W', 100);
            nodes[0].ActionLabel = "Inspect member details";
            nodes[0].Action = static () => { };
            window.rootVisualElement.Q<TextField>().value = "Member";
            Render();
            var row = LongRow();
            Assert.That(row[1].layout.width, Is.EqualTo(48).Within(1));
            Assert.That(row[2].layout.width, Is.GreaterThan(0).And.LessThan(320 * .35f));
            Assert.That(((Label)row[2]).isElided, Is.True);
            Assert.That(((Label)row[3]).isElided, Is.False);
            Assert.That(row[5].worldBound.xMax, Is.LessThanOrEqualTo(row.worldBound.xMax + 1));
        }

        [TestCase(320, false)]
        [TestCase(320, true)]
        [TestCase(700, false)]
        [TestCase(700, true)]
        public void DropdownCapsLongNamesInBrowseAndSearch(float width, bool metadata) {
            window.Close();
            window = ScriptableObject.CreateInstance<SearchWindowTestHost>();
            window.Open(new[] {
                new SearchChoice<int>("Member" + new string('W', 2000), 1, hasNextStep: true) {
                    SecondaryLabel = metadata ? "Vector3" : null, BadgeLabel = metadata ? "private" : null
                }
            }, _ => { }, SearchWindowMode.DropDown, width);
            var bounds = RiseOn.Utility.Editor.BorderlessWindow.WorkAreaAtPoint(window.position.center,
                UnityEditorInternal.InternalEditorUtility.GetBoundsOfDesktopAtPoint(window.position.center));
            var cap = Mathf.Min(width * 2f, bounds.width);
            Check(window, cap, bounds, metadata);
            window.rootVisualElement.Q<TextField>().value = "Member";
            Check(window, cap, bounds, metadata);
            Assert.That(window.WidenToRows(), Is.False, "A capped dropdown must stop fitting instead of scheduling forever.");

            static void Check(SearchWindowTestHost window, float cap, Rect bounds, bool metadata) {
                var list = window.ShowRows();
                for (var i = 0; i < 4; i++) {
                    window.WidenToRows();
                    list = window.ShowRows();
                }
                Assert.That(window.position.width, Is.EqualTo(cap).Within(1));
                Assert.That(window.position.width, Is.LessThanOrEqualTo(cap + 1));
                Assert.That(list.position.width, Is.EqualTo(window.position.width).Within(1));
                Assert.That(window.position.xMin, Is.GreaterThanOrEqualTo(bounds.xMin - 1));
                Assert.That(window.position.xMax, Is.LessThanOrEqualTo(bounds.xMax + 1));
                var row = list.rootVisualElement.Q(className: RowClass);
                Assert.That(((Label)row[1]).isElided, Is.True);
                Assert.That(row[1].resolvedStyle.textOverflow, Is.EqualTo(TextOverflow.Ellipsis));
                if (metadata) {
                    Assert.That(((Label)row[2]).text, Is.EqualTo("Vector3"));
                    Assert.That(row[2].layout.width, Is.GreaterThan(20));
                    Assert.That(((Label)row[2]).isElided, Is.False);
                    Assert.That(((Label)row[3]).text, Is.EqualTo("private"));
                    Assert.That(((Label)row[3]).isElided, Is.False);
                    Assert.That(row[3].worldBound.xMax, Is.LessThanOrEqualTo(row.worldBound.xMax + 1));
                } else {
                    Assert.That(row[2].resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    Assert.That(row[3].resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                }
            }
        }

        [TestCase(320, false)]
        [TestCase(320, true)]
        [TestCase(700, false)]
        [TestCase(700, true)]
        public void DropdownShortNamesKeepOpeningWidth(float width, bool metadata) {
            window.Close();
            window = ScriptableObject.CreateInstance<SearchWindowTestHost>();
            window.Open(new[] {
                new SearchChoice<int>("Member", 1) { SecondaryLabel = metadata ? "float" : null, BadgeLabel = metadata ? "private" : null }
            }, _ => { }, SearchWindowMode.DropDown, width);
            Check(window, width);
            window.rootVisualElement.Q<TextField>().value = "Member";
            Check(window, width);

            static void Check(SearchWindowTestHost window, float width) {
                var before = window.position.width;
                var list = window.ShowRows();
                Assert.That(window.WidenToRows(), Is.False);
                Assert.That(window.position.width, Is.EqualTo(before));
                Assert.That(window.position.width, Is.EqualTo(width).Within(1));
                Assert.That(list.position.width, Is.EqualTo(before));
                Assert.That(((Label)list.rootVisualElement.Q(className: RowClass)[1]).isElided, Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DropdownStillFitsRowsBelowCap(bool metadata) {
            window.Close();
            window = ScriptableObject.CreateInstance<SearchWindowTestHost>();
            window.Open(new[] {
                new SearchChoice<int>("Member" + new string('W', 32), 1) {
                    SecondaryLabel = metadata ? "Vector3" : null, BadgeLabel = metadata ? "private" : null
                }
            }, _ => { }, SearchWindowMode.DropDown);
            var list = window.ShowRows();
            for (var i = 0; i < 4; i++) {
                window.WidenToRows();
                list = window.ShowRows();
            }
            Assert.That(window.position.width, Is.GreaterThan(320).And.LessThan(640));
            Assert.That(((Label)list.rootVisualElement.Q(className: RowClass)[1]).isElided, Is.False);
            Assert.That(window.WidenToRows(), Is.False);
        }

        [Test] public void DropdownOpeningFrameFitsWorkAreaEvenForAnOversizedHost() {
            window.Close();
            window = ScriptableObject.CreateInstance<SearchWindowTestHost>();
            var bounds = UnityEditorInternal.InternalEditorUtility.GetBoundsOfDesktopAtPoint(new Vector2(40, 40));
            window.Open(new[] { new SearchChoice<int>("Member", 1) }, _ => { }, SearchWindowMode.DropDown, bounds.width * 3f);
            Assert.That(window.position.width, Is.LessThanOrEqualTo(bounds.width + 1));
            Assert.That(window.ShowRows().position.width, Is.LessThanOrEqualTo(bounds.width + 1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ChangedMetadataRefreshesSearchTooltipAndRanking(bool secondary) {
            var nodes = (System.Collections.Generic.List<SearchNode>)window.rootVisualElement.Q<ListView>().itemsSource;
            var node = nodes[0];
            const string OldValue = "zzzzoldmetadata";
            if (secondary) node.SecondaryLabel = OldValue;
            else node.BadgeLabel = OldValue;
            const string NewValue = "qqqqnewmetadata";
            var query = window.rootVisualElement.Q<TextField>();
            query.value = OldValue;
            Render();
            Assert.That(Rows(), Has.Length.EqualTo(1));
            if (secondary) node.SecondaryLabel = NewValue;
            else node.BadgeLabel = NewValue;
            window.Refresh();
            query.value = NewValue;
            Render();
            var row = Rows().Single();
            Assert.That(((Label)row[secondary ? 2 : 3]).text, Is.EqualTo(NewValue));
            Assert.That(row.tooltip, Does.Contain(NewValue).And.Not.Contain(OldValue));
            Assert.That(node.matchIndices, Is.Empty);
            Assert.That(node.TryScore(new[] { NewValue }, out var metadataScore), Is.True);
            var named = new SearchNode { Label = NewValue };
            Assert.That(named.TryScore(new[] { NewValue }, out var nameScore), Is.True);
            Assert.That(nameScore, Is.GreaterThan(metadataScore));
            query.value = OldValue;
            Render();
            Assert.That(window.rootVisualElement.Q<ListView>().itemsSource, Is.Empty);
        }

        [Test] public void OpenOrderShowsAndHidesTheLastGripWhenToggled() {
            window.Close();
            var order = new System.Collections.Generic.List<int>();
            var picker = ChoiceSearchWindow.OpenOrder(new Rect(80, 80, 320, 20), "Grip", new[] {
                new SearchChoice<int>("Position", 1) { SecondaryLabel = "Vector3", BadgeLabel = "private" }
            }, () => order, value => order = value, SearchWindowMode.Window);
            try {
                Draw(picker);
                Assert.That(Grip(picker).resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                picker.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.DownArrow });
                picker.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
                Draw(picker);
                Assert.That(order, Is.EqualTo(new[] { 1 }));
                Assert.That(Grip(picker).resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(Grip(picker).layout.width, Is.GreaterThan(0));
                picker.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
                Draw(picker);
                Assert.That(order, Is.Empty);
                Assert.That(Grip(picker).resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            } finally { if (picker != null) picker.Close(); }

            static VisualElement Grip(EditorWindow picker) => picker.rootVisualElement.Q(className: RowClass)[6];
            static void Draw(EditorWindow picker) {
                picker.rootVisualElement.style.width = 320;
                picker.rootVisualElement.style.height = 240;
                for (var i = 0; i < 8; i++) SearchWindow.repaintNow(picker);
            }
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(false, true)]
        public void KeptQueryRefreshesMetadataMatchesAndSelection(bool secondary, bool dropdown) {
            window.Close();
            window = ScriptableObject.CreateInstance<SearchWindowTestHost>();
            window.Open(new[] {
                new SearchChoice<int>("First", 1),
                new SearchChoice<int>("Second", 2),
                new SearchChoice<int>("Third", 3)
            }, value => picked = value, dropdown ? SearchWindowMode.DropDown : SearchWindowMode.Window);
            window.position = new Rect(40, 80, 320, 240);
            var rowsWindow = dropdown ? window.ShowRows() : window;
            rowsWindow.rootVisualElement.style.width = 320;
            rowsWindow.rootVisualElement.style.height = 100;
            Draw(rowsWindow);
            var list = rowsWindow.rootVisualElement.Q<ListView>();
            var nodes = list.itemsSource.Cast<SearchNode>().ToArray();
            const string Query = "zzzzoldmetadata";
            const string Other = "qqqqnewmetadata";
            Set(nodes[0], Query, secondary);
            Set(nodes[1], Query, secondary);
            Set(nodes[2], Other, secondary);
            var query = window.rootVisualElement.Q<TextField>();
            query.value = Query;
            Draw(rowsWindow);
            Assert.That(list.itemsSource.Cast<SearchNode>(), Is.EqualTo(new[] { nodes[0], nodes[1] }));
            window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.DownArrow });
            Draw(rowsWindow);
            AssertSelection(list, nodes[1]);

            Set(nodes[0], Other, secondary);
            window.Refresh();
            Draw(rowsWindow);
            Assert.That(list.itemsSource.Cast<SearchNode>(), Is.EqualTo(new[] { nodes[1] }), "The old match must disappear without changing the query");
            AssertSelection(list, nodes[1]);
            Set(nodes[1], Other, secondary);
            window.Refresh();
            Draw(rowsWindow);
            Assert.That(list.itemsSource, Is.Empty);
            Assert.That(list.Query<VisualElement>(className: "search-window__row--selected").ToList(), Is.Empty);

            Set(nodes[2], Query, secondary);
            window.Refresh();
            Draw(rowsWindow);
            Assert.That(query.value, Is.EqualTo(Query));
            Assert.That(list.itemsSource.Cast<SearchNode>(), Is.EqualTo(new[] { nodes[2] }), "A new match must appear without changing the query");
            AssertSelection(list, nodes[2]);
            var row = list.Q(className: RowClass);
            Assert.That(((Label)row[secondary ? 2 : 3]).text, Is.EqualTo(Query));
            Assert.That(row.tooltip, Does.Contain(Query).And.Not.Contain(Other));
            Assert.That(nodes[2].matchIndices, Is.Empty);
            window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
            Assert.That(picked, Is.EqualTo(3), "Enter must pick the newly matched node");

            static void Set(SearchNode node, string value, bool secondary) {
                if (secondary) node.SecondaryLabel = value;
                else node.BadgeLabel = value;
            }
            static void AssertSelection(ListView list, SearchNode expected) {
                var selected = list.Query<VisualElement>(className: "search-window__row--selected").ToList().Single();
                Assert.That(list.itemsSource[(int)selected.userData], Is.SameAs(expected));
            }
            static void Draw(EditorWindow target) {
                for (var i = 0; i < 8; i++) SearchWindow.repaintNow(target);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SecondaryHasFullContrastOnHoverAndSelection(bool selected) {
            var row = Rows()[1];
            if (selected) {
                window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.DownArrow });
                window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.DownArrow });
            } else {
                using var evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = row.worldBound.center });
                evt.target = row;
                row.SendEvent(evt);
            }
            for (var i = 0; i < 6; i++) SearchWindow.repaintNow(window);
            Assert.That(row.ClassListContains(selected ? "search-window__row--selected" : "search-window__row--hovered"), Is.True);
            Assert.That(row[2].resolvedStyle.opacity, Is.EqualTo(1));
            if (selected) Assert.That(row[2].resolvedStyle.color, Is.EqualTo(Color.white));
            Assert.That(row[2].resolvedStyle.fontSize, Is.EqualTo(10));
            Assert.That(row[2].resolvedStyle.unityFontStyleAndWeight, Is.EqualTo(FontStyle.Normal));
            Assert.That(row[2].layout.width, Is.LessThanOrEqualTo(320 * .35f));
            Assert.That(row[3].resolvedStyle.opacity, Is.EqualTo(1));
        }

        private VisualElement LongRow() {
            var nodes = window.rootVisualElement.Q<ListView>().itemsSource;
            return Rows().Single(row => ((SearchNode)nodes[(int)row.userData]).Data is 1);
        }

        private VisualElement[] Rows() => window.rootVisualElement.Query<VisualElement>(className: RowClass).ToList().OrderBy(row => (int)row.userData).ToArray();

        private void Render() {
            Assert.That(window != null, Is.True);
            window.rootVisualElement.style.width = window.position.width;
            window.rootVisualElement.style.height = window.position.height;
            for (var i = 0; i < 6; i++) {
                window.Refresh();
                SearchWindow.repaintNow(window);
            }
        }
    }

    // Use the production tree and renderer with a predictable fixture tree.
    internal sealed class SearchWindowTestHost : SearchWindow {
        private SearchNode tree;
        private static int anchorIndex;

        internal void Open(System.Collections.Generic.IEnumerable<SearchChoice<int>> choices, Action<int> picked, SearchWindowMode mode = SearchWindowMode.Window, float width = 320) {
            tree = ChoiceSearchWindow.BuildTree("Metadata", choices);
            Show(new Rect(40 + 8 * anchorIndex++, 40, width, 20), "Metadata", node => picked((int)node.Data), new Vector2(320, 240), mode: mode);
        }

        internal EditorWindow ShowRows() {
            var list = Resources.FindObjectsOfTypeAll<EditorWindow>().Single(item => item.GetType().Name == "SearchListWindow");
            list.position = new Rect(list.position.x, list.position.y, position.width, 100);
            list.rootVisualElement.style.width = position.width;
            list.rootVisualElement.style.height = 100;
            list.rootVisualElement.Q(className: "search-window__content").style.height = 100;
            for (var i = 0; i < 6; i++) {
                RefreshRows();
                SearchWindow.repaintNow(list);
            }
            return list;
        }

        internal void Refresh() => RefreshRows();

        protected override void RegisterSections() => AddSection("Metadata", context => context.Complete(tree));

        private void OnLostFocus() { }
    }
}