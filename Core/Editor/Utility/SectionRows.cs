using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor.SearchWindow;
using Sirenix.OdinInspector;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;


namespace RiseOn.Core.Editor {
    /// <summary>
    /// The items of a list as the rows of an unpadded <see cref="Section"/>, which draws the list's title bar and frame: every list of a RiseOn page or inspector draws with it.<br/>
    /// Items are striped, as Odin's lists are, and not lit under the pointer; an empty list shows a hint.<br/>
    /// A section inside an item keeps its own background: the item's stripe goes around it.<br/>
    /// An item that can move has a drag handle on its left, and one that can be removed an x on its right, in squares of one size mirrored at the bar's ends; both are level with the item's first row.<br/>
    /// A drag moves: the dragged item follows the pointer above the others, which glide aside to open the gap it will land in.<br/>
    /// A list that takes drops opens such a gap for objects dragged from elsewhere, such as assets from the Project window, and they land there: over the handle's column, the x's, the edge between two items, past the last item or in the gap itself.<br/>
    /// Over an item's content, the drag is left to its fields, so an object field under the pointer takes the objects itself, as in Unity's lists.<br/>
    /// An item's own drawer can lay out its first row with <see cref="MarkFirstRow(Rect)"/>, which keeps only that row clear of the handle and the x, the rows below starting under the handle's middle; otherwise the whole item keeps clear of them.<br/>
    /// The values line up with the page's fields either way.<br/>
    /// Moves and removals run after the list is drawn, so its items never change midway.<br/>
    /// One per list drawn, as it keeps the drag between events.
    /// </summary>
    /// <example><code>
    /// using (var section = Section.Foldout("MyPack.Items", "Items", buttons: 1, padded: false)) {
    ///     SectionRows.AddButton<object>(section, 0, "item", null, _ => Add());
    ///     if (section.Open) rows.Draw(items.Count, i => DrawItem(i), "No item yet.", Move, Remove);
    /// }
    /// </code></example>
    public sealed class SectionRows {
        /// <summary>Every other row is shaded, so a row reads across; false for rows that are sections of their own (see <see cref="RiseOn.Core.NoRowShadeAttribute"/>).</summary>
        public bool Shaded { get; set; } = true;

        // Where the rows below a first row marked by the item start: under the handle's middle; in a nested list, where the first row starts,
        // so a foldout below lines up with the item's own instead of standing out to its left.
        private const int BodyInset       = 1 + (int) Section.ButtonWidth / 2;
        private const int NestedBodyInset = 20;

        // How the other items glide to their place, as Unity's SmoothDamp: about the time to cover the way, easing in and out.
        private const float GlideTime = .03f;

        // The most of the glide a frame takes, in seconds. While something is dragged from another view, the editor draws only as the drag
        // moves, every 64 ms or so while the pointer rests: such a frame takes this much of the glide, a small step, rather than a leap to catch up.
        private const float GlideStepMax = .025f;

        // How long objects dragged from elsewhere stay over the list before it opens its gap: a pointer passing over the items on its way
        // crosses the edges between them, and would open and close the gap at each.
        private const float DropOpenDelay = .1f;

        // A row of one field, the height of the gap a drop opens, however many objects it holds.
        private static float RowHeight => EditorGUIUtility.singleLineHeight + 2 * Section.RowPadding;

        // An item, edge to edge, so what Odin draws along an item's edge, such as the bar of a right click, sits where it does on Odin's own items.
        private static readonly GUIStyle itemStyle = new(GUIStyle.none);

        // The items being drawn, the innermost list's on top; an item's drawer marks its first row on the top one.
        private static readonly Stack<Slot> slots = new();

        // The outermost list being drawn, which keeps the view being drawn for every list inside it.
        private static SectionRows root;

        private readonly List<Rect>  itemRects = new();
        private readonly List<float> offsets   = new();
        private readonly List<float> speeds    = new();

        // Fixed-height label lists opt in through DrawFixedScroll. Keep one range for the complete
        // Layout/input/Repaint cycle: changing the set of GUILayout groups halfway through it is invalid.
        private bool fixedScroll;
        private float fixedScrollY, fixedViewport;
        private readonly Dictionary<UnityEngine.EntityId, FixedRowsState> fixedViews = new();
        private FixedRowsState fixedRows;
        private sealed class FixedRowsState {
            internal int First, End, PressedControl;
        }

        /// <summary>
        /// A bounded scroll view for rows containing exactly one single-line label. Uses the same rows,
        /// selection, handles and remove buttons as <see cref="Draw"/>. Variable-height content and
        /// editable/focusable controls must use Draw instead. While a row is dragged or glides, all rows
        /// are laid out, retaining the existing drag animation and landing behavior.
        /// </summary>
        public void DrawFixedScroll(int count, ref Vector2 scroll, float maxHeight, Action<int> drawItem,
                                    string emptyHint = "None", Action<int, int> move = null, Action<int> remove = null,
                                    string removeTooltip = "Remove", Func<int, bool> isSelected = null,
                                    Action<int, EventModifiers> select = null) {
            var height = Mathf.Min(Mathf.Max(RowHeight, maxHeight), Mathf.Max(1, count) * RowHeight);
            // Filtering/deleting can shrink a long list while it is scrolled to the end.
            scroll.y = Mathf.Clamp(scroll.y, 0, Mathf.Max(0, count * RowHeight - height));
            scroll = EditorGUILayout.BeginScrollView(scroll, false, true, GUILayout.Height(height));
            fixedScroll = true;
            fixedScrollY = scroll.y;
            fixedViewport = height;
            var hotBefore = GUIUtility.hotControl;
            try {
                Draw(count, drawItem, emptyHint, move, remove, removeTooltip, isSelected: isSelected, select: select);
                // A remove button pressed before a wheel/filter event must retain its control ID
                // through MouseUp. Scrollbar controls are outside the row draw and are not pinned.
                if (GUIUtility.hotControl != hotBefore && GUIUtility.hotControl != 0 && GUIUtility.hotControl != listId)
                    fixedRows.PressedControl = GUIUtility.hotControl;
            } finally {
                fixedScroll = false;
                EditorGUILayout.EndScrollView();
            }
        }

        // One extra row at each end handles a fractional scroll offset and the viewport's border.
        internal static void FixedRange(int count, float scrollY, float height, float rowHeight, out int first, out int end) {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (!(rowHeight > 0) || float.IsInfinity(rowHeight)) throw new ArgumentOutOfRangeException(nameof(rowHeight));
            if (float.IsNaN(scrollY) || float.IsInfinity(scrollY)) scrollY = 0;
            if (float.IsNaN(height) || float.IsInfinity(height)) height = 0;
            var top = Mathf.Clamp(scrollY, 0, Mathf.Max(0, count * rowHeight - Mathf.Max(0, height)));
            first = Mathf.Clamp(Mathf.FloorToInt(top / rowHeight) - 1, 0, count);
            end = Mathf.Clamp(Mathf.CeilToInt((top + Mathf.Max(0, height)) / rowHeight) + 1, first, count);
        }

        // The whole drag belongs to one control of the list, so it holds while the dragged item is drawn out of its place.
        private int    listId;
        private int    dragIndex = -1;
        private int    landIndex;
        private float  pressY;
        private float  dragOffset;
        private double glideTime;
        private bool   isGliding;
        private float  gapSpeed;

        // When objects that the list takes came over it, while its gap is not open yet; negative while none are.
        private double dropComing = -1;

        // The objects dragged from elsewhere that the list takes, while they are over it, the gap the items open for them, and the list's rect, gap included.
        private readonly List<Object> dropping = new();
        private          float        gap;
        private          Rect         listRect;

        // Layout and the translated rows use whole points; the animation keeps its continuous state.
        private float GapHeight => Mathf.Round(gap);

        // Set for each draw: the columns the handle and the x keep, and how the content is padded.
        private float    handleColumn;
        private float    removeColumn;
        private int      bodyInset;
        private GUIStyle content;

        private Action<int>      drawItem;
        private Action<int, int> move;
        private Action<int>      remove;
        private string           removeTooltip;

        private Func<Object, bool>                  takes;
        private Action<int, IReadOnlyList<Object>> drop;

        private Func<int, bool>              isSelected;
        private Action<int, EventModifiers> select;

        // Unity's own for a selected row of a list, such as the Package Manager window's.
        private static Color Selected => EditorGUIUtility.isProSkin ? new Color32(0x2C, 0x5D, 0x87, 0xFF) : new Color32(0x3A, 0x72, 0xB0, 0xFF);

        // What a press on a handle or an x asked for, run once the list is drawn.
        private Action pending;

        // Kept on the outermost list: the view being drawn, as a list drawn in two views, such as two Project Settings windows, keeps the
        // frames of each.
        private UnityEngine.EntityId view;

        // For each view and each item, the frames of the sections in it on the last repaint: its stripe goes around them, as a section's
        // background is a faint white over what is under it, and would take the item's stripe. The item is striped before what is in it is
        // drawn, so the frames are the last repaint's, kept by their distance from the item's four edges: a section that grows as the view
        // narrows grows the item with it.
        private readonly Dictionary<(UnityEngine.EntityId View, int Index), List<FrameInset>> sectionFrames = new();

        /// <param name="drawItem">Lays out one item with GUILayout, with the label column set so its values line up with the page's.</param>
        /// <param name="emptyHint">Shown grayed out while the list has no item, such as what + adds.</param>
        /// <param name="move">Moves the item at the first index to the second, as the list reads after it left its place; null for a list whose order is not the user's.</param>
        /// <param name="remove">Removes the item at the index; null for a list nothing leaves.</param>
        /// <param name="removeTooltip">The x's tooltip, such as "Remove the device".</param>
        /// <param name="marksFirstRow">Every item's drawer calls <see cref="MarkFirstRow(Rect)"/>, so only that row keeps clear of the handle and the x.</param>
        /// <param name="takes">Whether the list takes an object dragged from elsewhere; only with <paramref name="drop"/>.</param>
        /// <param name="drop">Inserts the objects let go over the list that it takes, in the order they were dragged, from the index where they landed; null for a list that takes no drop.</param>
        /// <param name="isSelected">Whether the item at the index is selected, which colors it as a selected row; null for a list with no selection.</param>
        /// <param name="select">Called for a press on an item that no control in it took, with the press's modifiers, such as Ctrl to add to the selection.</param>
        public void Draw(int count, Action<int> drawItem, string emptyHint = "None", Action<int, int> move = null, Action<int> remove = null, string removeTooltip = "Remove", bool marksFirstRow = false,
                         Func<Object, bool> takes = null, Action<int, IReadOnlyList<Object>> drop = null, Func<int, bool> isSelected = null, Action<int, EventModifiers> select = null) {
            this.isSelected    = isSelected;
            this.select        = select;
            this.drawItem      = drawItem;
            this.move          = move;
            this.remove        = remove;
            this.removeTooltip = removeTooltip;
            this.takes         = GUI.enabled && drop != null ? takes : null;
            this.drop          = GUI.enabled ? drop : null;
            if (!GUI.enabled) {
                CancelDrop(this);
                pending = null;
            }
            var type = Event.current.type;
            if (dropping.Count > 0 && HasDragEnded(type)) {
                dropping.Clear();
                isGliding = true;
                glideTime = EditorApplication.timeSinceStartup;
                RepaintView();
            }

            // In an item of another list, which gives it its inset; a section drawn in the item between them frames it anew, so it takes its own.
            var isNested = slots.Count > 0 && slots.Peek().Sections == Section.Depth;
            if (!isNested) {
                root = this;
                view = CurrentView();
            }
            if (fixedScroll && !fixedViews.TryGetValue(root.view, out fixedRows))
                fixedViews.Add(root.view, fixedRows = new FixedRowsState());

            handleColumn = move == null ? (isNested ? 0 : Section.Inset) : Section.ButtonWidth + 1;
            removeColumn = remove == null ? Section.Inset : Section.ButtonWidth + 1;
            bodyInset    = marksFirstRow && move != null ? (isNested ? NestedBodyInset : BodyInset) : (int) handleColumn;
            var right = marksFirstRow ? Section.Inset : (int) removeColumn;
            // The padding is the content's, where a field's own margin merges into it instead of adding to it, so the rows keep the page's height.
            content = new GUIStyle { padding = new RectOffset(bodyInset, right, (int) Section.RowPadding, (int) Section.RowPadding) };

            listId = GUIUtility.GetControlID(FocusType.Passive);
            if (move == null || dragIndex >= count) dragIndex = -1;
            if (!GUI.enabled && GUIUtility.hotControl == listId) {
                GUIUtility.hotControl = 0;
                dragIndex = -1;
                Settle();
            }
            HandleDrag(this, count);

            while (itemRects.Count < count) itemRects.Add(default);
            while (offsets.Count < count) offsets.Add(0);
            while (speeds.Count < count) speeds.Add(0);
            Glide(this, count);

            if (fixedScroll && Event.current.type is EventType.Layout) {
                if (fixedRows.PressedControl != 0 && GUIUtility.hotControl == fixedRows.PressedControl) { }
                else if (dragIndex < 0 && !isGliding && dropping.Count == 0) {
                    FixedRange(count, fixedScrollY, fixedViewport, RowHeight, out fixedRows.First, out fixedRows.End);
                    // IMGUI assigns IDs in draw order. Keep a constant number of slots across all
                    // offsets, including partially clipped rows and the two scroll boundaries.
                    var slots = Mathf.Min(count, Mathf.CeilToInt(fixedViewport / RowHeight) + 3);
                    fixedRows.First = Mathf.Min(fixedRows.First, count - slots);
                    fixedRows.End = fixedRows.First + slots;
                }
                else { fixedRows.First = 0; fixedRows.End = count; }
            }

            // Cleared while the items are drawn, so a field or a list inside an item that takes the drag shows by setting it again.
            var isDragOver = IsDragOver(this, type, count);
            var modeBefore = DragAndDrop.visualMode;
            if (isDragOver) DragAndDrop.visualMode = DragAndDropVisualMode.None;

            SirenixEditorGUI.BeginVerticalList(false, false);

            if (count == 0) {
                // Where an item's first row would start.
                var empty = BeginItem(this, 0);
                GUILayout.BeginVertical(content);
                var hint = EditorGUILayout.GetControlRect();
                hint.xMin = empty.x + handleColumn;
                if (dropping.Count == 0) GUI.Label(hint, SettingsLabels.Fit(new GUIContent(emptyHint), hint.width, SirenixGUIStyles.LeftAlignedGreyMiniLabel), SirenixGUIStyles.LeftAlignedGreyMiniLabel);
                GUILayout.EndVertical();
                EndItem(this);
                EndFrame(this);
                HandleDrop(this, type, count, isDragOver, modeBefore);
                DrawGap(this, count);
                RunPending(this);
                return;
            }

            for (var i = 0; i < count; i++) {
                // Consume a single fixed-height spacer per invisible block. Draw the visible rows
                // unchanged, including their original absolute index (stripe/selection/removal).
                if (fixedScroll && (i < fixedRows.First || i >= fixedRows.End)) {
                    var end = i < fixedRows.First ? Mathf.Min(fixedRows.First, count) : count;
                    GUILayoutUtility.GetRect(0, (end - i) * RowHeight, GUIStyle.none);
                    i = end - 1;
                    continue;
                }
                if (i == dragIndex) {
                    // The dragged item's place stays laid out but empty; the item is drawn over the list below.
                    SirenixEditorGUI.BeginListItem(false, itemStyle, Color.clear, Color.clear, Color.clear, Color.clear);
                    GUILayoutUtility.GetRect(0, itemRects[i].height);
                    SirenixEditorGUI.EndListItem();
                    continue;
                }

                var matrix = GUI.matrix;
                if (offsets[i] != 0) GUI.matrix = Matrix4x4.Translate(new Vector3(0, Mathf.Round(offsets[i]), 0)) * matrix;

                var itemRect = BeginItem(this, i);
                DrawItem(this, new Slot(this, itemRect, i), isNested);
                EndItem(this);
                Select(this, i, itemRect);

                GUI.matrix = matrix;
                if (Event.current.type is EventType.Repaint && dragIndex < 0) itemRects[i] = itemRect;
            }

            EndFrame(this);
            if (fixedScroll && Event.current.type is EventType.Repaint) {
                // Drag landing uses every row, including rows which have never been in view. These
                // label rows have the same height; keep their content-space rects exact after resize.
                for (var i = 0; i < count; i++) itemRects[i] = new Rect(listRect.x, listRect.y + i * RowHeight, listRect.width, RowHeight);
            }
            HandleDrop(this, type, count, isDragOver, modeBefore);
            DrawGap(this, count);
            DrawDragged(this, isNested);
            RunPending(this);

            static UnityEngine.EntityId CurrentView() {
                return GUIHelper.CurrentWindow is { } window ? window.GetEntityId() : default;
            }

            // The stripe, or the selection's color, drawn on whole pixels so items meet edge to edge.
            static Rect BeginItem(SectionRows context, int index) {
                var rect = SirenixEditorGUI.BeginListItem(false, itemStyle, Color.clear, Color.clear, Color.clear, Color.clear);
                if (Event.current.type is not EventType.Repaint) return rect;

                var snapped = PixelUtility.Snap(rect);
                context.sectionFrames.TryGetValue((root.view, index), out var frames);
                if (context.isSelected?.Invoke(index) is true) FillAround(snapped, frames, Selected);
                else if (context.Shaded && index % 2 is 1) FillAround(snapped, frames, Section.Shade);

                return rect;

                // The rect but for the frames: in bands between the frames' tops and bottoms, each filled beside the frames across it.
                static void FillAround(Rect rect, List<FrameInset> frames, Color color) {
                    if (frames is not { Count: > 0 }) {
                        EditorGUI.DrawRect(rect, color);
                        return;
                    }

                    var holes = frames.Select(frame => PixelUtility.Snap(frame.In(rect))).Where(hole => hole.Overlaps(rect)).ToList();
                    var edges = holes.SelectMany(hole => new[] { hole.yMin, hole.yMax }).Where(y => y > rect.yMin && y < rect.yMax).Append(rect.yMin).Append(rect.yMax).Distinct().OrderBy(y => y).ToList();
                    for (var i = 0; i + 1 < edges.Count; i++) {
                        var top    = edges[i];
                        var bottom = edges[i + 1];
                        var x      = rect.xMin;
                        foreach (var hole in holes.Where(hole => hole.yMin < bottom && hole.yMax > top).OrderBy(hole => hole.xMin)) {
                            if (hole.xMin > x) EditorGUI.DrawRect(Rect.MinMaxRect(x, top, Mathf.Min(hole.xMin, rect.xMax), bottom), color);
                            x = Mathf.Max(x, hole.xMax);
                        }

                        if (x < rect.xMax) EditorGUI.DrawRect(Rect.MinMaxRect(x, top, rect.xMax, bottom), color);
                    }
                }
            }

            // A press on the item that its controls left: the controls drew first, and one that took the press used it.
            static void Select(SectionRows context, int index, Rect itemRect) {
                var current = Event.current;
                if (!GUI.enabled || context.select == null || current.type is not EventType.MouseDown || current.button is not 0 || !itemRect.Contains(current.mousePosition)) return;

                context.select(index, current.modifiers);
                current.Use();
                RepaintView();
            }

            static void EndItem(SectionRows context) {
                SirenixEditorGUI.EndListItem();
            }

            // The gap a drop opens grows the list at its end, while the items from where the objects land glide down over it.
            // It is laid out on every event, if only as nothing, so the layout and the events after it always agree on the list's rows.
            static void EndFrame(SectionRows context) {
                GUILayoutUtility.GetRect(0, context.GapHeight);
                SirenixEditorGUI.EndVerticalList();
                if (Event.current.type is not EventType.Layout) context.listRect = GUILayoutUtility.GetLastRect();
            }

            // The dragged item over the list, where the pointer has taken it, in an area of its own drawn after every other item.
            static void DrawDragged(SectionRows context, bool isNested) {
                if (context.dragIndex < 0) return;

                var place = context.itemRects[context.dragIndex];
                var rect  = new Rect(place.x, place.y + context.dragOffset, place.width, place.height);
                GUILayout.BeginArea(rect);
                SirenixEditorGUI.BeginVerticalList(false, true);
                var itemRect = SirenixEditorGUI.BeginListItem(false, itemStyle);
                DrawItem(                context, new Slot(context, itemRect, context.dragIndex), isNested);
                SirenixEditorGUI.EndListItem();
                SirenixEditorGUI.EndVerticalList();
                GUILayout.EndArea();

                Section.DrawDragFrame(rect, false);
            }

            // Pressing a handle starts the drag; dragging moves the item with the pointer and picks where it lands; letting go moves it there.
            static void HandleDrag(SectionRows context, int count) {
                var current = Event.current;
                switch (current.GetTypeForControl(context.listId)) {
                    case EventType.MouseDrag when GUIUtility.hotControl == context.listId && context.dragIndex >= 0:
                        // Kept within the list: past its ends, the item would be drawn over the fields around it, or cut off by them.
                        var place = context.itemRects[context.dragIndex];
                        context.dragOffset = Mathf.Clamp(current.mousePosition.y - context.pressY, context.itemRects[0].yMin - place.yMin, context.itemRects[count - 1].yMax - place.yMax);
                        context.landIndex  = FindLanding(context, count);
                        current.Use();
                        break;
                    case EventType.MouseUp when GUIUtility.hotControl == context.listId:
                        GUIUtility.hotControl = 0;
                        var from = context.dragIndex;
                        var to   = context.landIndex;
                        context.dragIndex = -1;
                        context.Settle();
                        if (from >= 0 && to != from) context.Later(() => context.move(from, to));
                        current.Use();
                        break;
                }

                // Where the dragged item lands: after every item above it whose middle its top edge has not passed, and every item below it
                // whose middle its bottom edge has. Its edges rather than its middle, so an item taller than the others still passes them
                // while the list's ends hold it.
                static int FindLanding(SectionRows context, int count) {
                    var moved  = context.itemRects[context.dragIndex];
                    var top    = moved.yMin + context.dragOffset;
                    var bottom = moved.yMax + context.dragOffset;
                    var index  = 0;
                    for (var i = 0; i < count; i++) {
                        if (i != context.dragIndex && context.itemRects[i].center.y < (i < context.dragIndex ? top : bottom)) index++;
                    }

                    return index;
                }
            }

            // Each other item eases toward where it sits once what is dragged lands: for a move, a step up or down by the dragged item's height, or back home;
            // for a drop, down by the gap from where the objects land. The gap eases open with them, and both ease back once a drop leaves the list.
            // A step is taken as the frame is laid out, so the gap laid out and the items drawn over it in that frame are at the same point of the glide.
            static void Glide(SectionRows context, int count) {
                if (Event.current.type is not EventType.Layout || (context.dragIndex < 0 && context.dropping.Count == 0 && !context.isGliding)) return;

                var now   = EditorApplication.timeSinceStartup;
                var delta = Mathf.Clamp((float) (now - context.glideTime), 0, GlideStepMax);
                context.glideTime = now;

                var height    = context.dragIndex >= 0 ? context.itemRects[context.dragIndex].height : 0;
                var opened    = OpenedGap(context, count);
                var isSettled = true;
                context.gap       =  Damp(context.gap, opened, ref context.gapSpeed, delta);
                isSettled &= context.gap == opened;
                for (var i = 0; i < count; i++) {
                    if (i == context.dragIndex) continue;

                    var target = context.dragIndex >= 0
                        ? i > context.dragIndex && i <= context.landIndex ? -height : i < context.dragIndex && i >= context.landIndex ? height : 0
                        : i >= context.landIndex ? opened : 0;
                    var speed = context.speeds[i];
                    context.offsets[i] =  Damp(context.offsets[i], target, ref speed, delta);
                    context.speeds[i]  =  speed;
                    isSettled  &= context.offsets[i] == target;
                }

                context.isGliding = !isSettled;
                if (context.isGliding) RepaintView();

                static float Damp(float from, float to, ref float speed, float delta) {
                    var value = Mathf.SmoothDamp(from, to, ref speed, GlideTime, Mathf.Infinity, delta);
                    if (Mathf.Abs(to - value) >= .5f || Mathf.Abs(speed) >= 10) return value;

                    speed = 0;
                    return to;
                }
            }

            // A drag from elsewhere over a list that takes drops, and not over an item's content, which is its fields'.
            // The rects are the last event's, as the list is not laid out yet; an item is where it settles for the drop.
            static bool IsDragOver(SectionRows context, EventType type, int count) {
                var pointer = Event.current.mousePosition;
                if (!GUI.enabled || context.takes == null || type is not (EventType.DragUpdated or EventType.DragPerform) || !context.listRect.Contains(pointer)) return false;

                for (var i = 0; i < count && i < context.itemRects.Count; i++) {
                    var item    = context.itemRects[i];
                    var offset  = DropOffset(context, i, count);
                    var content = Rect.MinMaxRect(item.xMin + context.handleColumn, item.yMin + offset + Section.RowPadding, item.xMax - context.removeColumn, item.yMax + offset - Section.RowPadding);
                    if (content.Contains(pointer)) return false;
                }

                return true;
            }

            // Once the items are drawn, so a field or a list inside an item takes the drag first: one that did set the visual mode or used the event,
            // and this list closes its gap. Otherwise, the objects land after every item whose middle is above the pointer;
            // let go, they are inserted there and the gap is gone at once, the items taking its place.
            static void HandleDrop(SectionRows context, EventType type, int count, bool isDragOver, DragAndDropVisualMode modeBefore) {
                if (!GUI.enabled) {
                    CancelDrop(                    context);
                    return;
                }
                if (context.takes == null) return;
                if (type is not (EventType.DragUpdated or EventType.DragPerform or EventType.DragExited)) return;

                var current   = Event.current;
                var isClaimed = current.type is EventType.Used || DragAndDrop.visualMode is not DragAndDropVisualMode.None;
                var taken     = !isDragOver || isClaimed ? null : DragAndDrop.objectReferences.Where(context.takes).ToList();
                if (isDragOver && !isClaimed && taken.Count == 0) DragAndDrop.visualMode = modeBefore;
                if (!context.isGliding) context.glideTime = EditorApplication.timeSinceStartup;
                if (taken is not { Count: > 0 }) {
                    context.dropComing = -1;
                    if (context.dropping.Count == 0) return;

                    context.dropping.Clear();
                    context.isGliding = true;
                    RepaintView();
                    return;
                }

                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

                // Read against where the items settle for the gap as it is, so the pointer in the gap keeps it where it is.
                var landing = 0;
                for (var i = 0; i < count; i++) {
                    if (context.itemRects[i].center.y + DropOffset(context, i, count) < current.mousePosition.y) landing++;
                }

                context.landIndex = landing;

                var isOpen = context.dropping.Count > 0;
                var now    = EditorApplication.timeSinceStartup;
                if (!isOpen && context.dropComing < 0) context.dropComing = now;
                context.dropping.Clear();
                if (type is EventType.DragPerform) {
                    DragAndDrop.AcceptDrag();
                    context.dropComing = -1;
                    context.Settle();
                    context.drop(context.landIndex, taken);
                } else if (isOpen || now - context.dropComing >= DropOpenDelay) {
                    context.dropComing = -1;
                    context.dropping.AddRange(taken);
                }

                current.Use();
                RepaintView();
            }

            // The gap, outlined as a dragged item is, naming the first object that lands in it and how many more follow; a drop on an empty list takes its one row.
            static void DrawGap(SectionRows context, int count) {
                if (context.dropping.Count == 0 || Event.current.type is not EventType.Repaint) return;

                var rect = count == 0 ? context.listRect : new Rect(context.listRect.x, context.landIndex < count ? context.itemRects[context.landIndex].yMin : context.listRect.yMax - context.GapHeight, context.listRect.width, context.GapHeight);
                if (rect.height < 1) return;

                Section.DrawDragFrame(rect, true);
                var row = new Rect(rect.x + context.handleColumn, rect.y + Section.RowPadding, rect.width - context.handleColumn - context.removeColumn, EditorGUIUtility.singleLineHeight);
                if (row.yMax <= rect.yMax + .5f) {
                    var first = new GUIContent(EditorGUIUtility.ObjectContent(context.dropping[0], context.dropping[0].GetType()));
                    if (context.dropping.Count > 1) first.text += $"  +{context.dropping.Count - 1}";
                    using (new EditorGUIUtility.IconSizeScope(new Vector2(EditorGUIUtility.singleLineHeight - 2, EditorGUIUtility.singleLineHeight - 2))) {
                        GUI.Label(row, first, SirenixGUIStyles.LeftAlignedGreyMiniLabel);
                    }
                }
            }

            // On the repaint, once every item is drawn.
            static void RunPending(SectionRows context) {
                if (!GUI.enabled) {
                    context.pending = null;
                    return;
                }
                if (context.pending == null || Event.current.type is not EventType.Repaint) return;

                var run = context.pending;
                context.pending = null;
                run();
                RepaintUtility.Request();
                InternalEditorUtility.RepaintAllViews();
            }

            // As Odin draws its items: out of hierarchy mode, so a foldout's arrow stays inside the item instead of in the margin.
            // The label column loses the content's inset, less the section's own that it already lost, so the values line up with the page's.
            static void DrawItem(SectionRows context, Slot slot, bool isNested) {
                var isRepaint = Event.current.type is EventType.Repaint;
                slots.Push(slot);
                // A child can end the GUI event while opening an object picker. Restore the row context as it unwinds.
                try {
                    using var layout = InspectorLayoutScope.Narrow(isNested ? context.bodyInset : context.bodyInset - Section.Inset);
                    GUILayout.BeginVertical(context.content);
                    context.drawItem(slot.Index);
                    GUILayout.EndVertical();
                } finally {
                    slots.Pop();
                    if (isRepaint) context.sectionFrames[(root.view, slot.Index)] = slot.Frames;
                }

                if (!slot.IsMarked) slot.Mark(new Rect(slot.ItemRect.x, slot.ItemRect.y + Section.RowPadding, slot.ItemRect.width, EditorGUIUtility.singleLineHeight));
            }

            // Where an item settles for the drop as it is now, down by the gap from where the objects land.
            // What the pointer is over is read against it, not against the items gliding there: read midway, an item gliding away
            // would hand the pointer to the gap and back, opening and closing it at every step along their edge.
            static float DropOffset(SectionRows context, int index, int count) {
                return index >= context.landIndex ? OpenedGap(context, count) : 0;
            }

            static void CancelDrop(SectionRows context) {
                var changed = context.dropping.Count > 0 || context.dropComing >= 0 || context.gap != 0;
                context.dropping.Clear();
                context.dropComing = -1;
                context.Settle();
                if (changed) RepaintView();
            }

            // The view the list is in, alone: every view of the editor at each frame of a glide would slow the glide itself.
            static void RepaintView() {
                var window = GUIHelper.CurrentWindow;
                if (window) window.Repaint();
                else InternalEditorUtility.RepaintAllViews();
            }

            // The gap a drop opens once settled: a row, or none on an empty list, whose hint row is the gap.
            static float OpenedGap(SectionRows context, int count) {
                return context.dropping.Count == 0 || count == 0 ? 0 : RowHeight;
            }
        }

        /// <summary>Called by a section as it draws its frame on a repaint, so the item it is in leaves the frame out of its stripe.</summary>
        internal static void NoteSectionFrame(Rect frame) {
            if (slots.Count is 0 || Event.current.type is not EventType.Repaint) return;

            // Only the outermost section in the item: one inside it is inside its frame already.
            var slot   = slots.Peek();
            var inset  = new FrameInset(frame, slot.ItemRect);
            if (slot.Frames.Any(outer => outer.Contains(frame, slot.ItemRect))) return;

            slot.Frames.Add(inset);
        }

        // A section's frame by its distance from the item's four edges.
        private readonly struct FrameInset {
            private readonly float left;
            private readonly float top;
            private readonly float right;
            private readonly float bottom;

            public FrameInset(Rect frame, Rect item) {
                left   = frame.xMin - item.xMin;
                top    = frame.yMin - item.yMin;
                right  = item.xMax - frame.xMax;
                bottom = item.yMax - frame.yMax;
            }

            public Rect In(Rect item) {
                return Rect.MinMaxRect(item.xMin + left, item.yMin + top, item.xMax - right, item.yMax - bottom);
            }

            public bool Contains(Rect frame, Rect item) {
                var own = In(item);
                return own.xMin <= frame.xMin && own.yMin <= frame.yMin && own.xMax >= frame.xMax && own.yMax >= frame.yMax;
            }
        }

        /// <summary>
        /// Puts the drag handle and the x of the item being drawn level with <paramref name="row"/>, its first row, and returns the row clear of them; an item's drawer calls it with its first row.<br/>
        /// Outside a list, or for any later row, it returns the row as it is.<br/>
        /// The row is placed across by the item, not by the layout: Unity's groups with no style, such as Odin's around each property, take the smallest margin of what they hold, so a field row would sit a margin further in once its item opens on a list, which has none.
        /// </summary>
        public static Rect MarkFirstRow(Rect row) {
            if (slots.Count is 0 || slots.Peek().IsMarked) return row;

            var slot = slots.Peek();
            row = slot.Span(row);
            slot.Mark(row);
            return slot.Clear(row);
        }

        /// <summary>
        /// <see cref="MarkFirstRow(Rect)"/> for a row laid out as a field: split into the label column, returned as <paramref name="prefix"/>, and the value column, returned; split where the rows below split, so the value columns line up, then each kept clear of the handle and the x.
        /// </summary>
        public static Rect MarkFirstRow(Rect row, out Rect prefix) {
            if (slots.Count is 0 || slots.Peek().IsMarked) return SirenixEditorGUI.PrefixRect(row, out prefix);

            var slot = slots.Peek();
            row = slot.Span(row);
            var value = SirenixEditorGUI.PrefixRect(row, out prefix);
            slot.Mark(row);
            prefix = slot.Clear(prefix);
            return slot.Clear(value);
        }

        // Every item home at once, as when a move or a drop has just landed, so the items take the new order where they stand.
        private void Settle() {
            gap       = 0;
            gapSpeed  = 0;
            isGliding = false;
            for (var i = 0; i < offsets.Count; i++) offsets[i] = 0;
            for (var i = 0; i < speeds.Count; i++) speeds[i] = 0;
        }

        /// <summary>
        /// Whether a drag from elsewhere is over, as far as an event of this view tells: a drag that ends in another view, or is given up there, sends this one nothing more, so a list or section lit for it learns from the pointer's next plain event, or a repaint once the drag holds nothing.
        /// </summary>
        public static bool HasDragEnded(EventType type) {
            return type is EventType.MouseMove or EventType.MouseDown or EventType.MouseUp or EventType.MouseLeaveWindow
                || type is EventType.Repaint && DragAndDrop.objectReferences.Length == 0;
        }

        private void Later(Action action) {
            pending += action;
            InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>
        /// The section's + in <paramref name="slot"/>: with <paramref name="choices"/>, a drop-down of them, which the caller keeps to what the list lacks, the button off once none is left; without, <paramref name="add"/> runs with default.<br/>
        /// The pick arrives after the window drew, so the window repaints for it to show; <paramref name="add"/> opens a folded section if it should.
        /// </summary>
        /// <param name="what">The item as the tooltips name it, such as "format".</param>
        public static void AddButton<T>(Section section, int slot, string what, IReadOnlyCollection<SearchChoice<T>> choices, Action<T> add) {
            if (!AddButtonPressed(section, slot, what, choices is { Count: 0 })) return;
            if (choices == null) add(default);
            else OpenChoices(section, slot, choices, add);
        }

        /// <summary>The existing + picker, with choices materialized only when pressed. Availability is checked by the caller against current targets.</summary>
        public static void AddButton<T>(Section section, int slot, string what, bool hasChoices, Func<IReadOnlyCollection<SearchChoice<T>>> choices, Action<T> add) {
            if (!AddButtonPressed(section, slot, what, !hasChoices)) return;
            OpenChoices(section, slot, choices(), add);
        }

        private static void OpenChoices<T>(Section section, int slot, IReadOnlyCollection<SearchChoice<T>> choices, Action<T> add) {
            var window = GUIHelper.CurrentWindow;
            ChoiceSearchWindow.Open(section.ButtonRect(slot), "", choices, value => {
                add(value);
                if (window) window.Repaint();
            }, search: choices.Count > 12);
        }

        private static bool AddButtonPressed(Section section, int slot, string what, bool none) {
            using (new EditorGUI.DisabledScope(none)) {
                return section.Button(slot, SdfIconType.Plus, none ? $"Add is off.\nEvery {what} is in the list already." : $"Add {Article(what)} {what}");
            }

            static string Article(string word) {
                return word.Length > 0 && "aeiouAEIOU".IndexOf(word[0]) >= 0 ? "an" : "a";
            }
        }

        private sealed class Slot {
            public readonly SectionRows Owner;
            public readonly Rect        ItemRect;
            public readonly int         Index;
            public          bool        IsMarked;

            // How many sections were open as the item began.
            public readonly int Sections = Section.Depth;

            // The frames of the sections drawn in the item on this repaint.
            public readonly List<FrameInset> Frames = new();

            public Slot(SectionRows owner, Rect itemRect, int index) {
                Owner    = owner;
                ItemRect = itemRect;
                Index    = index;
            }

            // The first row across the item, from where its body starts to its inset on the right, as a field row sits in it with nothing else beside.
            public Rect Span(Rect row) {
                row.xMin = ItemRect.x + Owner.bodyInset;
                row.xMax = ItemRect.xMax - Section.Inset;
                return row;
            }

            // A part of the first row, kept clear of the handle's column and the x's.
            public Rect Clear(Rect part) {
                part.xMin = Mathf.Max(part.xMin, ItemRect.x + Owner.handleColumn);
                part.xMax = Mathf.Min(part.xMax, ItemRect.xMax - Owner.removeColumn);
                return part;
            }

            // The handle and the x sit in squares of one size at the item's two ends, centered on the row, in line with the bar's buttons.
            public void Mark(Rect row) {
                IsMarked = true;

                var line = new Rect(ItemRect.x, row.center.y - Section.Height / 2, ItemRect.width, Section.Height);
                if (Owner.move != null) {
                    var handle  = Section.RowHandle(line);
                    var lit     = HoverUtility.Track(handle) && GUI.enabled;
                    var current = Event.current;
                    if (GUI.enabled && current.type is EventType.MouseDown && current.button is 0 && handle.Contains(current.mousePosition)) StartDrag(Owner, Index);
                    if (current.type is EventType.Repaint) {
                        EditorGUIUtility.AddCursorRect(handle, MouseCursor.Pan);
                        Section.Icon(handle, SdfIconType.List, lit || Owner.dragIndex == Index);
                    }
                }

                if (Owner.remove == null) return;

                var button = Section.RowButton(line, 0);
                var owner  = Owner;
                var at     = Index;
                if (Section.IconButton(button, SdfIconType.X, Owner.removeTooltip)) owner.Later(() => owner.remove(at));

                static void StartDrag(SectionRows context, int index) {
                    GUIUtility.hotControl = context.listId;
                    context.dragIndex  = context.landIndex = index;
                    context.pressY     = Event.current.mousePosition.y;
                    context.dragOffset = 0;
                    context.Settle();
                    context.glideTime  = EditorApplication.timeSinceStartup;
                    Event.current.Use();
                }
            }
        }
    }
}