using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Core.Editor.SearchWindow {
    /// <summary>
    /// Window that browses and searches trees of <see cref="SearchNode"/>, one tab per section.<br/>
    /// Built with UI Toolkit: the list only creates rows for what is on screen, so long lists stay fast.<br/>
    /// Opens as a <see cref="SearchWindowMode"/>: a window like Unity's own object picker, or a drop-down under the field like Odin's selectors.<br/>
    /// Subclasses add sections in <see cref="RegisterSections"/> and open the window with <see cref="Show"/>.
    /// </summary>
    public abstract partial class SearchWindow : EditorWindow {
        private const float  ItemHeight        = 20f;
        private const double AnimationDuration = 0.4;
        private const string StyleSheetPath    = "SearchWindow/SearchWindow.uss"; // relative to this assembly's asmdef

        // The height of a drop-down's body while its first section builds, and the height a drop-down stops growing at.
        private const float DropDownLoadingHeight = 80f;

        // Allow useful row fitting without letting one name turn a field-sized picker into a screen-wide menu.
        private const float DropDownWidthFactor = 2f;

        // The height of a page's breadcrumb.
        private const float BreadcrumbHeight = 22f;

        // How long a drop-down takes to reach a new size, to fold back to its button as it closes, and a list to fade in once built.
        private const double ResizeDuration = 0.15;
        private const double CloseDuration  = 0.1;
        private const double FadeDuration   = 0.15;

        // A list that takes longer than this to build shows the loading view, and then for at least the minimum, so it never flashes.
        // A faster one shows at once, with no loading view, as anything under a tenth of a second or so reads as instant.
        private const long LoadingDelayMs   = 250;
        private const long LoadingMinimumMs = 400;

        private static readonly Vector2 minWindowSize = new(250f, 200f);

        private static Texture2D  cachedNoneIcon;
        private static StyleSheet cachedStyleSheet;

        // Unity's own, internal, reached as Odin reaches it; should a version of Unity drop one, the public stand-in does, a little less well.
        // Draws a window at once, in the same tick as it changes size, where it would be drawn a frame later, its new edge showing nothing for that frame.
        internal static readonly Action<EditorWindow> repaintNow = FindInternal("RepaintImmediately", window => window.Repaint());

        // Shows a popup without taking the focus from the window that has it: a drop-down's list beside its search field.
        private static readonly Action<EditorWindow> showWithoutFocus = FindShowWithoutFocus();

        // Lowers the floor Unity holds a new window's frame to, 80 high whatever the window asks for, so a drop-down shows as the line it opens from.
        private static readonly Action<EditorWindow, Vector2> setFrameFloor = FindSetFrameFloor();

        // Brings a window over the others without the focus: a click on another window raises that one over the drop-down, which then folds behind it.
        private static readonly Action<EditorWindow> bringToFront = FindBringToFront();

        // How tall the controls of the last drop-down were, for the next one to know where it opens before its layout has run.
        private static float lastControlsHeight;

        // A drop-down a click outside closed, whose cancel, if any, waits for that click to end: a click on the very button that opened it
        // closes it as it lands, then has the button open it again, on press or on release. That opening finds the click here and is dropped with the cancel,
        // so the button works as a toggle; a click anywhere else lets the cancel run once it ends. The wait is at least this long.
        private const double CancelWait = 0.05;
        private static bool   isClickPending;

        // The drop-down open now, if any. Unity tells a popup it lost the focus only after the click that took it is handled,
        // so a click on the button that opened it would open a second one: opening it again from its button closes it instead, as a toggle,
        // and opening another closes it first.
        private static SearchWindow openDropDown;

        /// <summary>Whether a drop-down is open, one that may be making edit after edit, as one that toggles or orders does.</summary>
        internal static bool IsDropDownOpen => openDropDown != null;
        private static Action pendingCancel;
        private static Rect   pendingButton;
        private static double pendingSince;

        private readonly List<SectionState>  sections        = new();
        private readonly List<ToolbarToggle> tabs            = new();
        private readonly List<VisualElement> tabProgressBars = new();
        private readonly List<ScoredNode>    scoredNodes     = new();

        private SearchWindowMode   mode;
        private Rect               button;
        private string             headerText;
        private bool               isShowingNext;
        private bool               isKeptOpen;
        private bool               isClosing;

        internal bool IsOpen => this != null && !isClosing;
        internal bool CanBuild(SectionState state) => IsOpen && sections.Contains(state) && state.IsBuilding;
        private readonly HashSet<IVisualElementScheduledItem> scheduled = new();
        private readonly Dictionary<VisualElement, IVisualElementScheduledItem> fades = new();
        private bool               isTakingFocusBack;
        private bool               isLoadingShown;
        private double             loadingShownAt;

        private readonly List<Action> pendingBuilds = new();
        private Action             onCanceled;
        private bool               isPicked;
        private int                activeSectionIndex;
        private string             searchText = string.Empty;
        private Action<SearchNode> onItemSelected;
        private bool               isInSearchMode;

        // What to highlight when the window opens: the value the field holds now (null highlights None).
        private object initialData;
        private bool   isInitialDataPending;

        // Set once the user types, switches tab or moves through the tree; a section that finishes building later no
        // longer pulls the window over to show the initial value.
        private bool userTookOver;

        // Where the pointer last was, in panel space, so a scroll can move the highlight to the row now under it.
        private Vector2 lastPointerPosition;
        private bool    isPointerInside;

        // A drop-down is two windows against each other: the controls, the title, the search field and the tabs, against the edge it opens from,
        // its anchor, and the list beside them, on the far side. The controls never change size; the list grows and shrinks by its far edge,
        // what it shows hanging from its top: the screen moves a window by its top left corner a frame before the editor draws it there,
        // so what hangs from that corner moves with it in step, and nothing has to stay put on screen while that corner moves.
        // The anchor stays where it opened as the list changes size, and moves only when the list needs more room than its side has, staying where it moved to.
        private SearchListWindow listWindow;
        private VisualElement    controls;
        private VisualElement    outgoingControls;
        private VisualElement    outgoingContent;
        private float            controlsHeight;
        private float            controlsShown;
        private float            listShown;
        private float            contentHeight;
        private float            listHeight;

        // Which side of its button a drop-down opens to, decided when the first window of a chain opens and kept by the others:
        // under it, the controls on top, or above it, turned over, the controls at the bottom next to the button.
        // With room on neither side, it opens over the field, as under it but centered on the field.
        private DropDownSide side;
        private float        anchor;
        private float?       openingAnchor;
        private float        frameX;
        private float        frameWidth;
        private Rect         dropDownBounds;
        private bool         showsSearch = true;

        private Label              header;
        private ToolbarSearchField searchField;
        private VisualElement      content;
        private ProgressBar        buildProgressBar;
        private Page               page;

        private bool                        isAnimating;
        private Page                        outgoingPage;
        private IVisualElementScheduledItem animation;
        // The move of a drop-down's list under way, run on each editor update: out of the panel's own scheduler, whose loop drawing the window at once would run again inside itself.
        private EditorApplication.CallbackFunction moving;
        private Vector3                            movingTo;

        // The fit of a drop-down under way, waiting for the layout, and what runs once it has.
        private EditorApplication.CallbackFunction fitting;
        private readonly List<Action>              afterFitting = new();
        private bool                               isFramed;
        private IVisualElementScheduledItem loadingTimer;

        private SectionState ActiveSection => activeSectionIndex < sections.Count ? sections[activeSectionIndex] : null;

        private string SizePrefKey => $"RiseOn.SearchWindow.{GetType().Name}";
        private string TabPrefKey  => $"RiseOn.SearchWindow.{StateKey}.Tab";

        /// <summary>Key the last open tab is remembered under. Override to remember it per filter, for example.</summary>
        protected virtual string StateKey => GetType().Name;

        protected abstract void RegisterSections();

        /// <summary>
        /// Highlights the node whose <see cref="SearchNode.Data"/> equals <paramref name="data"/> once its section is built, opening the folders above it and switching to its tab.<br/>
        /// Null highlights the None row.<br/>
        /// Call before <see cref="Show"/>.
        /// </summary>
        protected void PreselectOnOpen(object data) {
            initialData          = data;
            isInitialDataPending = true;
        }

        /// <param name="btnRect">The button or field the window opens under, in the current GUI space; call it while the GUI draws.</param>
        /// <param name="onCanceled">
        /// Runs when the window closes with nothing picked: Escape, a click elsewhere, or its close button; for a click, once it ends.<br/>
        /// A click on the button that opened a drop-down only closes it, as a toggle, and runs nothing.
        /// </param>
        /// <param name="search">False for a short list that shows whole: no search field, the keys still move through it.</param>
        /// <param name="defaultSize">
        /// Size of the first open of a <see cref="SearchWindowMode.Window"/>; later opens reuse whatever size it was left at.<br/>
        /// A <see cref="SearchWindowMode.DropDown"/> is as wide as <paramref name="btnRect"/>, widens for its longest row within the host work area, allowing at least 180 points for choices opened by icons, and fits its height to its rows.
        /// </param>
        protected void Show(
            Rect btnRect
          , string headerText
          , Action<SearchNode> onItemSelected
          , Vector2 defaultSize
          , string searchText = ""
          , SearchWindowMode mode = SearchWindowMode.Window
          , Action onCanceled = null
          , bool search = true) {
            if (ClaimClosingClick(GUIUtility.GUIToScreenRect(btnRect)) || ToggleOpenDropDown(GUIUtility.GUIToScreenRect(btnRect))) {
                DestroyImmediate(this);
                return;
            }

            this.onItemSelected = onItemSelected;
            this.onCanceled     = onCanceled;
            this.searchText     = searchText ?? string.Empty;
            this.mode           = mode;
            this.headerText     = headerText;
            button              = GUIUtility.GUIToScreenRect(btnRect);
            showsSearch         = search;

            sections.Clear();
            RegisterSections();

            var lastTab = EditorPrefs.GetString(TabPrefKey, null);
            activeSectionIndex = Math.Max(0, sections.FindIndex(section => section.Label == lastTab));
            Build();

            titleContent = new GUIContent(headerText);
            if (mode is SearchWindowMode.DropDown) {
                // Resolve at the opening field, so a floating host uses its own monitor rather than the primary desktop.
                var bounds = dropDownBounds = BorderlessWindow.WorkAreaAtPoint(button.center, InternalEditorUtility.GetBoundsOfDesktopAtPoint(button.center));
                frameWidth = Mathf.Min(button.width, bounds.width);
                frameX     = Mathf.Clamp(button.x, bounds.x, Mathf.Max(bounds.x, bounds.xMax - frameWidth));
                openDropDown = this;
                Place(this);

                // Folded to a line at its anchor until the layout knows its controls and its list, then it unfolds from there.
                // A popup, not a drop-down: Unity closes a drop-down as soon as it loses the focus, as it does to its list on a click.
                // Sized again once shown, as showing it gives it a size of its own.
                var folded = GetFrames(anchor, 0f, 0f).Controls;
                Frame(this, folded);
                BorderlessWindow.Show(this, ShowPopup);
                BorderlessWindow.KeepOnTop(this);
                setFrameFloor(this, folded.size);
                Frame(this, folded);
                ShapeCorners();

                // Out of the draw of the view that opened it, when that view is drawing: a window drawn in the middle of another's draw leaves
                // that one's layout groups unbalanced, and it logs "EndLayoutGroup: BeginLayoutGroup must be called first".
                if (Event.current != null) EditorApplication.delayCall += () => Unfold(this);
                else Unfold(this);
                return;
            }

            minSize  = minWindowSize;
            position = PlaceUnderButton(button, LoadSize(this, defaultSize));
            ShowAuxWindow();

            // As wide as its rows before it unfolds, not widened midway: the folded windows, drawn here, lay the rows out to measure. Then it
            // unfolds at once to the height it is likely to take, with no pause while the layout runs; the fit then corrects the move where the
            // layout says otherwise, which a list of plain rows never does.
            static void Unfold(SearchWindow context) {
                if (!context.IsOpen) return;

                repaintNow(context);
                if (!context.IsOpen) return;
                if (context.listWindow != null) repaintNow(context.listWindow);
                if (!context.IsOpen) return;
                context.WidenToRows();
                if (!context.IsOpen) return;

                var likely = Mathf.Min(GetLikelyRowsHeight(context), context.GetMaxListHeight());
                context.MoveTo(context.GetAnchor(context.openingAnchor ?? context.anchor, likely), context.GetControlsFrameHeight(), likely + context.ListBorder);
            }

            // True when the window about to open is the one the click in progress just closed: the cancel is dropped, and nothing opens.
            static bool ClaimClosingClick(Rect screenButton) {
                if (!isClickPending) return false;

                var isSame = IsSameButton(screenButton, pendingButton);
                if (isSame) {
                    isClickPending = false;
                    pendingCancel  = null;
                } else {
                    RunPendingCancel();
                }

                return isSame;
            }

            // True when the drop-down open now is the one the button opens, which then only closes, picking and canceling nothing;
            // false when there is none, or when another button opens a new one, which closes the one open as a click elsewhere would.
            static bool ToggleOpenDropDown(Rect screenButton) {
                var open = openDropDown;
                if (open == null || open.isClosing) return false;

                if (!IsSameButton(screenButton, open.button)) {
                    open.Dismiss(isByClick: true);
                    return false;
                }

                open.onCanceled = null;
                open.Dismiss();
                return true;
            }

            /// <summary>
            /// Under the button, or above it when there is no room below.<br/>
            /// Kept inside the main editor window only when the button is in it: Unity exposes no bounds for a floating window on another display.
            /// </summary>
            static Rect PlaceUnderButton(Rect button, Vector2 size) {
                var rect   = new Rect(button.x, button.yMax, size.x, size.y);
                var bounds = EditorGUIUtility.GetMainWindowPosition();
                if (!bounds.Contains(button.center)) return rect;

                if (rect.yMax > bounds.yMax && button.y - size.y >= bounds.y) rect.y = button.y - size.y;
                rect.x = Mathf.Clamp(rect.x, bounds.x, Mathf.Max(bounds.x, bounds.xMax - size.x));
                return rect;
            }

            static Vector2 LoadSize(SearchWindow context, Vector2 defaultSize) {
                var size = new Vector2(
                    EditorPrefs.GetFloat($"{context.SizePrefKey}.Width", defaultSize.x),
                    EditorPrefs.GetFloat($"{context.SizePrefKey}.Height", defaultSize.y));

                return Vector2.Max(size, minWindowSize);
            }

            /// <summary>
            /// Decides the side a drop-down opens to, before it shows, from the height it is likely to take: its controls as tall as the last drop-down's, its list as tall as the rows of its tab, when built.<br/>
            /// Under its button when it fits there, else above it, turned over, else over the field, as under it, centered on the field and unfolding from its middle.
            /// </summary>
            static void Place(SearchWindow context) {
                context.controlsHeight = lastControlsHeight > 0f ? lastControlsHeight : 2f * ItemHeight;

                var bounds = context.dropDownBounds;
                var total  = context.GetControlsFrameHeight() + Mathf.Min(GetLikelyRowsHeight(context), context.GetMaxListHeight()) + context.ListBorder;
                // As far from the button as two fields are from each other.
                var gap = EditorGUIUtility.standardVerticalSpacing;
                if (total + gap <= bounds.yMax - context.button.yMax) {
                    context.side   = DropDownSide.Below;
                    context.anchor = context.button.yMax + gap;
                } else if (total + gap <= context.button.y - bounds.y) {
                    context.side   = DropDownSide.Above;
                    context.anchor = context.button.y - gap;
                } else {
                    context.side          = DropDownSide.Below;
                    context.anchor        = context.button.center.y;
                    context.openingAnchor = Mathf.Clamp(context.button.center.y - total / 2f, bounds.y, Mathf.Max(bounds.y, bounds.yMax - total));
                }
            }

            static bool IsSameButton(Rect a, Rect b) {
                return Vector2.Distance(a.position, b.position) < 1f && Vector2.Distance(a.size, b.size) < 1f;
            }

            // As tall as the rows of the open tab, when built, are likely to be, before the layout knows.
            static float GetLikelyRowsHeight(SearchWindow context) {
                var section = context.ActiveSection;
                return section is { IsBuilding: false }
                    ? (section.NavigationStack.Count > 1 ? BreadcrumbHeight : 0f) + Mathf.Max(1, section.CurrentItems.Count) * ItemHeight
                    : DropDownLoadingHeight;
            }
        }

        /// <summary>
        /// Lists new sections in place of the current ones, in the same window, for a pick made in steps: called from the callback of one step, the window stays open on the next instead of closing.<br/>
        /// <see cref="RegisterSections"/> runs again, so set up what it adds before calling this.
        /// </summary>
        protected void ShowNext(string headerText, Action<SearchNode> onItemSelected) {
            if (!IsOpen) return;
            this.onItemSelected = onItemSelected;
            this.headerText     = headerText;
            titleContent        = new GUIContent(headerText);
            isShowingNext       = true;

            FinishAnimation();
            ReleasePage(page);
            ReleaseScheduled(controls);
            ReleaseScheduled(content);
            searchText           = string.Empty;
            isInSearchMode       = false;
            userTookOver         = false;
            isInitialDataPending = false;
            activeSectionIndex   = 0;

            // The old content goes first, so a section that builds at once lands in the new one. A drop-down keeps the old controls and list where they are,
            // fading them out as the new ones fade in over them; the list then eases to the new one's size.
            if (mode is SearchWindowMode.DropDown && controls != null) {
                RemoveContent(this, outgoingControls);
                RemoveContent(this, outgoingContent);
                outgoingControls = controls;
                outgoingContent  = content;
                foreach (var old in new[] { controls, content }) Fade(old, 1f, 0f, () => RemoveContent(this, old));
            } else {
                // Move keyboard focus off the outgoing search box before detaching its visual tree.
                rootVisualElement.Focus();
                rootVisualElement.Clear();
            }

            tabs.Clear();
            tabProgressBars.Clear();
            content = null;

            sections.Clear();
            RegisterSections();
            Build();
            BuildUI();
            if (ActiveSection is not { IsBuilding: false }) return;

            if (mode is SearchWindowMode.DropDown) {
                Fade(controls, 0f, 1f);
                Fade(content, 0f, 1f);
            } else {
                Fade(page.Root, 0f, 1f);
            }

            static void RemoveContent(SearchWindow context, VisualElement old) {
                if (old == null) return;
                context.ReleaseScheduled(old);
                old.RemoveFromHierarchy();
                if (context.outgoingControls == old) context.outgoingControls = null;
                if (context.outgoingContent == old) context.outgoingContent = null;
            }
        }

        // Builds every section now, once the tab to open on is known; a section that builds in steps reports when it is done.
        private void Build() {
            var builds = new List<Action>(pendingBuilds);
            pendingBuilds.Clear();
            foreach (var build in builds) build();
        }

        /// <summary>
        /// Adds a tab, built right after <see cref="RegisterSections"/>: the builder completes the section at once, or reports progress and completes later.
        /// </summary>
        protected void AddSection(string label, Action<SectionBuildContext> builder) {
            var state = new SectionState { Label = label };
            sections.Add(state);
            pendingBuilds.Add(() => builder(new SectionBuildContext(state, this)));
        }

        public static SearchNode ConstructNoneNode(string label = "None") {
            if (cachedNoneIcon == null) {
                cachedNoneIcon = new Texture2D(16, 16) { hideFlags = HideFlags.HideAndDontSave };
                var pixels = new Color32[16 * 16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

                for (int i = 3; i < 13; i++) {
                    int i17 = i * 17;
                    pixels[i17]     = new Color32(180, 180, 180, 255);
                    pixels[i17 + 1] = new Color32(180, 180, 180, 200);
                    pixels[i17 - 1] = new Color32(180, 180, 180, 200);

                    int i15p15 = i * 15 + 15;
                    pixels[i15p15]     = new Color32(180, 180, 180, 255);
                    pixels[i15p15 + 1] = new Color32(180, 180, 180, 200);
                    pixels[i15p15 - 1] = new Color32(180, 180, 180, 200);
                }

                cachedNoneIcon.SetPixels32(pixels);
                cachedNoneIcon.Apply();
            }

            return new SearchNode { Label = label, Icon = cachedNoneIcon };
        }

        // Clicking anywhere else closes it, so a pick never lands on an object the Inspector has stopped showing; a click on a drop-down's own list
        // takes the focus for a moment, and the list hands it back. Moving and resizing through the title bar and edges keep the focus.
        private void OnLostFocus() {
            // Over the list, the focus is going to it, unless it is going elsewhere, to another application say: told once it has gone.
            if (listWindow != null && mouseOverWindow == listWindow) {
                EditorApplication.delayCall += DismissUnlessFocused;
                return;
            }

            Dismiss(isByClick: true);
        }

        private void DismissUnlessFocused() {
            if (this == null || isClosing) return;
            if (InternalEditorUtility.isApplicationActive && (focusedWindow == this || focusedWindow == listWindow && listWindow != null)) return;

            Dismiss(isByClick: true);
        }

        // The list holds the focus after a click on it, until it hands it back: the focus leaving it for anywhere else closes the drop-down,
        // as it leaving the search field would.
        internal void OnListLostFocus() {
            if (isClosing || isTakingFocusBack) return;

            // Over the search field, the focus is going to it, unless it is going elsewhere: told once it has gone.
            if (mouseOverWindow == this) {
                EditorApplication.delayCall += DismissUnlessFocused;
                return;
            }

            Dismiss(isByClick: true);
        }

        private void OnFocus() {
            isTakingFocusBack = false;
        }

        internal void OnListClosed() {
            listWindow = null;
            if (!isClosing) Dismiss();
        }

        // The pick or the cancel takes effect at once, but for the cancel of a click outside a drop-down, which waits for the click to end.
        // A drop-down then rolls back up under its button before it closes; a window closes at once.
        private void Dismiss(bool isByClick = false) {
            if (isClosing) return;

            isClosing = true;
            StopOpening();
            Cancel(isByClick);
            if (this == null) return;

            PauseScheduled(loadingTimer);
            if (mode is not SearchWindowMode.DropDown) {
                Close();
                return;
            }

            // Now and once the click has raised the window it landed on; the list under the controls, as it opened.
            RaiseDropDown(this);
            EditorApplication.delayCall += () => RaiseDropDown(this);
            MoveTo(anchor, 0f, 0f, CloseDuration, Close);

            static void RaiseDropDown(SearchWindow context) {
                if (context == null) return;

                if (context.listWindow != null) bringToFront(context.listWindow);
                bringToFront(context);
            }
        }

        /// <summary>Releases resources owned by a window when Unity closes it; overrides call base.</summary>
        protected virtual void OnDestroy() {
            // Closed by Unity with no word to it first, as a drop-down can be on a click elsewhere.
            var wasClosing = isClosing;
            isClosing = true;
            StopOpening();
            Cancel(isByClick: !wasClosing);

            if (mode is SearchWindowMode.Window) SaveSize(this);
            if (sections.Count > 1 && ActiveSection != null) EditorPrefs.SetString(TabPrefKey, ActiveSection.Label);

            if (openDropDown == this) openDropDown = null;

            animation?.Pause();
            StopMoving();
            StopFitting();
            PauseScheduled(loadingTimer);

            if (listWindow == null) return;

            var list = listWindow;
            listWindow = null;
            list.owner = null;
            list.Close();

            static void SaveSize(SearchWindow context) {
                if (context.position.width <= 0f || context.position.height <= 0f) return;

                EditorPrefs.SetFloat($"{context.SizePrefKey}.Width", context.position.width);
                EditorPrefs.SetFloat($"{context.SizePrefKey}.Height", context.position.height);
            }
        }

        private void Cancel(bool isByClick) {
            var cancel = onCanceled;
            onCanceled = null;
            if (isPicked) return;

            if (!isByClick || mode is not SearchWindowMode.DropDown) {
                cancel?.Invoke();
                return;
            }

            var previous = pendingCancel;
            isClickPending = true;
            pendingCancel  = cancel;
            pendingButton = button;
            pendingSince  = EditorApplication.timeSinceStartup;
            EditorApplication.update -= ResolvePendingCancel;
            EditorApplication.update += ResolvePendingCancel;
            previous?.Invoke();

            // The click has ended once no control holds the mouse; the button that opened the window holds it until released, and reopens it then.
            static void ResolvePendingCancel() {
                if (isClickPending && (EditorApplication.timeSinceStartup - pendingSince < CancelWait || GUIUtility.hotControl != 0)) return;

                EditorApplication.update -= ResolvePendingCancel;
                RunPendingCancel();
            }
        }

        private static void RunPendingCancel() {
            var cancel = pendingCancel;
            isClickPending = false;
            pendingCancel  = null;
            cancel?.Invoke();
        }

        #region Placement

        // Widens both windows for the longest row, within the opening field or icon budget and the work area; true when it did,
        // so the fit waits for the layout of the new width.
        internal bool WidenToRows() {
            if (!IsOpen || page == null) return false;
            var bounds   = dropDownBounds;
            // A narrow icon button must still be able to show a complete choice.
            var maxWidth = Mathf.Min(Mathf.Max(180f, button.width * DropDownWidthFactor), bounds.width);
            if (frameWidth >= maxWidth || page.List.Q(className: Uss.Row) is not { } row) return false;

            var label  = (Label) row[1];
            UpdateColumns(page);
            var arrow  = row[4].resolvedStyle.width;
            var room   = label.contentRect.width + (row[4].resolvedStyle.display is DisplayStyle.Flex ? arrow : 0f);
            var needed = 0f;
            foreach (var item in page.Items) {
                var text = label.MeasureTextSize(RowText(page, item), 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                needed = Mathf.Max(needed, text + (item.HasChildren || item.HasNextStep ? arrow : 0f));
            }

            var secondary = Mathf.Min(page.SecondaryWidth, page.List.Q<ScrollView>().contentViewport.resolvedStyle.width * SecondaryFraction);
            needed += secondary + page.BadgeWidth - row[2].resolvedStyle.width - row[3].resolvedStyle.width;

            var pixels = EditorGUIUtility.pixelsPerPoint;
            var extra  = Mathf.Ceil((needed - room) * pixels) / pixels;
            if (extra <= 0f) return false;

            frameWidth = Mathf.Min(frameWidth + extra, maxWidth);
            frameX     = Mathf.Clamp(button.x, bounds.x, Mathf.Max(bounds.x, bounds.xMax - frameWidth));
            Frame(this, new Rect(frameX, position.y, frameWidth, position.height));
            if (listWindow != null) Frame(listWindow, new Rect(frameX, listWindow.position.y, frameWidth, listWindow.position.height));
            return true;
        }

        private bool StopFitting(EditorApplication.CallbackFunction expected = null) {
            var callback = expected ?? fitting;
            if (callback != null) EditorApplication.update -= callback;
            if (fitting != callback) return false;

            fitting = null;
            return true;
        }

        private void PauseScheduled(IVisualElementScheduledItem item) {
            if (item == null) return;

            item.Pause();
            scheduled.Remove(item);
        }

        // Detached panels stop ticking, but the window must also stop owning their callbacks.
        private void ReleaseScheduled(VisualElement root) {
            if (root == null) return;
            foreach (var item in scheduled.Where(item => item.element == root || root.Contains(item.element)).ToArray()) PauseScheduled(item);
            foreach (var element in fades.Keys.Where(element => element == root || root.Contains(element)).ToArray()) fades.Remove(element);
        }

        private void ReleasePage(Page old) {
            if (old == null || old.IsReleased) return;
            old.IsReleased = true;
            ReleaseScheduled(old.Root);
            old.ColumnRetry = null;
            foreach (var after in old.AfterFitting) afterFitting.Remove(after);
            old.AfterFitting.Clear();
            if (slides.Count > 0 || pressed != null) {
                var retained = page != old && page != null ? new HashSet<SearchNode>(page.Items) : null;
                foreach (var node in old.Items) {
                    if (retained != null && retained.Contains(node)) continue;
                    slides.Remove(node);
                    if (pressed != node) continue;
                    pressed = null;
                    isDragging = false;
                }
            }
            if (slides.Count == 0 && !isDragging) {
                PauseScheduled(slider);
                slider = null;
            }
        }

        private void StopOpening() {
            StopFitting();
            afterFitting.Clear();
            FinishAnimation();
            ReleasePage(page);
            slider?.Pause();
            slider = null;
            slides.Clear();
            foreach (var item in scheduled) item.Pause();
            scheduled.Clear();
            fades.Clear();
            loadingTimer = null;
        }

        // A paused item may already be dispatched by the panel's scheduler.
        private IVisualElementScheduledItem Schedule(VisualElement element, Action action, bool repeat = false) {
            IVisualElementScheduledItem item = null;
            item = element.schedule.Execute(() => {
                if (!IsOpen || !scheduled.Contains(item)) return;

                if (!repeat) scheduled.Remove(item);
                action();
            });
            if (IsOpen) scheduled.Add(item);
            else item.Pause();
            return item;
        }

        private bool IsTyping => isInSearchMode && listShown > 0f;

        // Rows the list cannot show once settled scroll, the scroll bar showing as the list stops growing: while it grows, the rows come out with it.
        private void UpdateScroller() {
            if (mode is not SearchWindowMode.DropDown || page == null) return;

            page.ShowsScroller = contentHeight > listHeight + .5f && listShown - ListBorder >= listHeight - .5f;
        }

        // Without controls, their window is a line: cut away where windows can be cut, the list's window then drawing the edge all round;
        // elsewhere the line is the drop-down's edge on that side.
        private float GetControlsFrameHeight() {
            return HasNoControls ? DropDownBorder : controlsHeight + 2f * DropDownBorder;
        }

        private bool HidesControls => HasNoControls && BorderlessWindow.IsSupported;

        // The list's edges: the far one, and the near one too when the controls' window is cut away.
        private float ListBorder => HidesControls ? 2f * DropDownBorder : DropDownBorder;

        // The edge a drop-down draws, 1px as SearchWindow.uss sets it: Unity lays a border out a whole number of the screen's pixels thick.
        // Before the window shows, it is on no panel yet: from the scale of the screen it opens on, which its panel then takes.
        private float DropDownBorder => rootVisualElement.panel != null ? rootVisualElement.RoundToPanelPixelSize(1f) : Mathf.Max(1f, Mathf.Round(EditorGUIUtility.pixelsPerPoint)) / EditorGUIUtility.pixelsPerPoint;

        // The two windows round as one: the edge where they meet is square, the controls' far one and the list's near one; without controls,
        // the list rounds all four.
        private void ShapeCorners() {
            if (mode is not SearchWindowMode.DropDown) return;

            var near = side is DropDownSide.Above ? BorderlessWindow.Corners.Bottom : BorderlessWindow.Corners.Top;
            var far  = side is DropDownSide.Above ? BorderlessWindow.Corners.Top : BorderlessWindow.Corners.Bottom;
            BorderlessWindow.Square(this, far, hidden: HidesControls);
            RaiseEdge(rootVisualElement);
            if (listWindow == null) return;

            listWindow.rootVisualElement.EnableInClassList(Uss.NoControls, HidesControls);
            BorderlessWindow.Square(listWindow, HidesControls ? BorderlessWindow.Corners.None : near);
            RaiseEdge(listWindow.rootVisualElement);

            // The window's edge over all it holds, rounded as its root is; content added since goes under it.
            static void RaiseEdge(VisualElement root) {
                var edge = root.Q(className: Uss.Edge);
                if (edge == null) {
                    edge = new VisualElement { pickingMode = PickingMode.Ignore };
                    edge.AddToClassList(Uss.Edge);
                    root.Add(edge);
                }

                edge.BringToFront();
                // Unity has a window's root clip what it holds to inside its border, where the edge would be cut away.
                root.style.overflow                = Overflow.Visible;
                edge.style.borderTopLeftRadius     = root.style.borderTopLeftRadius;
                edge.style.borderTopRightRadius    = root.style.borderTopRightRadius;
                edge.style.borderBottomLeftRadius  = root.style.borderBottomLeftRadius;
                edge.style.borderBottomRightRadius = root.style.borderBottomRightRadius;
            }
        }

        // No title, search field or tabs: known before the controls are built, for the side the drop-down opens to.
        private bool HasNoControls => string.IsNullOrEmpty(headerText) && !showsSearch && sections.Count <= 1;

        // As tall as a list goes: the screen's height; the anchor moves to give it room.
        private float GetMaxListHeight() {
            return dropDownBounds.height - GetControlsFrameHeight() - ListBorder;
        }

        // Where the anchor goes for a list of the given height: where it is, unless the list needs more room than its side has;
        // then it moves just far enough, away from the list, and stays there.
        private float GetAnchor(float from, float height) {
            var bounds = dropDownBounds;
            var total  = GetControlsFrameHeight() + height + ListBorder;
            return side is DropDownSide.Below
                ? Mathf.Max(bounds.y, Mathf.Min(from, bounds.yMax - total))
                : Mathf.Min(bounds.yMax, Mathf.Max(from, bounds.y + total));
        }

        /// <summary>
        /// Eases a drop-down to <paramref name="toControls"/> of controls and <paramref name="toList"/> of list shown, both window heights, its anchor to <paramref name="toAnchor"/>, from wherever they are, even midway through an earlier move, then runs <paramref name="onDone"/>.<br/>
        /// Unfolding and folding run as one block: the controls come out of the anchor and, once whole, the list out of them; folding, the other way round.<br/>
        /// Each step moves the windows and draws them; the move ends a tick after its last step, drawn again at its final frames.
        /// </summary>
        private void MoveTo(float toAnchor, float toControls, float toList, double duration = ResizeDuration, Action onDone = null) {
            if (this == null || isClosing && onDone == null) return;
            // Already on its way there, as a drop-down is from its opening: it keeps its pace.
            if (moving != null && onDone == null && Mathf.Abs(toAnchor - movingTo.x) < .5f && Mathf.Abs(toControls - movingTo.y) < .5f && Mathf.Abs(toList - movingTo.z) < .5f) return;

            StopMoving();
            movingTo = new Vector3(toAnchor, toControls, toList);

            var fromAnchor   = anchor;
            var fromControls = controlsShown;
            var fromList     = listShown;
            var isFolding    = fromControls <= 0f || toControls <= 0f;
            var wholeControls = Mathf.Max(fromControls, toControls);

            // A window's new frame reaches the screen only after the tick that sets it, so a window drawn in that tick is drawn at its old size:
            // both are drawn every tick, at the frame the tick before set, and once more after the last step, so the last frame is drawn whole.
            var start = EditorApplication.timeSinceStartup;
            var isSettling = false;
            EditorApplication.CallbackFunction move = null;
            move = () => {
                if (this == null || moving != move) {
                    StopMoving(move);
                    return;
                }

                if (isSettling) {
                    if (listWindow != null) repaintNow(listWindow);
                    if (this == null || moving != move) return;
                    repaintNow(this);
                    if (this == null || moving != move) return;
                    if (StopMoving(move)) onDone?.Invoke();
                    return;
                }

                var progress = Mathf.Clamp01((float)((EditorApplication.timeSinceStartup - start) / duration));
                var eased    = 1f - Mathf.Pow(1f - progress, 3f);
                float shownControls, shownList;
                if (isFolding) {
                    var shown = Mathf.Lerp(fromControls + fromList, toControls + toList, eased);
                    shownControls = Mathf.Min(shown, wholeControls);
                    shownList     = shown - shownControls;
                } else {
                    shownControls = Mathf.Lerp(fromControls, toControls, eased);
                    shownList     = Mathf.Lerp(fromList, toList, eased);
                }

                SetFrames(this, Mathf.Lerp(fromAnchor, toAnchor, eased), shownControls, shownList);
                if (this == null || moving != move) return;
                if (listWindow != null) repaintNow(listWindow);
                if (this == null || moving != move) return;
                repaintNow(this);
                if (this == null || moving != move) return;

                isSettling = progress >= 1f;
            };
            moving = move;
            if (Mathf.Abs(fromAnchor - toAnchor) < .5f && Mathf.Abs(fromControls - toControls) < .5f && Mathf.Abs(fromList - toList) < .5f) {
                SetFrames(this, toAnchor, toControls, toList);
                if (this != null && moving == move && StopMoving(move)) onDone?.Invoke();
                return;
            }

            EditorApplication.update += move;

            // Puts the controls against the anchor and the list against them, on the far side; the controls' window is only framed again when it moved or changed size.
            static void SetFrames(SearchWindow context, float anchorAt, float shownControls, float shownList) {
                var isControlsMoved = !context.isFramed || Mathf.Abs(anchorAt - context.anchor) >= .01f || Mathf.Abs(shownControls - context.controlsShown) >= .01f;
                context.anchor        = anchorAt;
                context.controlsShown = shownControls;
                context.listShown     = shownList;
                context.isFramed      = true;

                var frames = context.GetFrames(anchorAt, shownControls, shownList);
                if (isControlsMoved) Frame(context, frames.Controls);
                if (context.listWindow != null) Frame(context.listWindow, frames.List);
                context.UpdateScroller();
            }
        }

        // The controls' window against the anchor and the list's against it, on the far side, each at least a line, its edge.
        private (Rect Controls, Rect List) GetFrames(float anchorAt, float shownControls, float shownList) {
            var controlsFrame = Mathf.Max(DropDownBorder, shownControls);
            var listFrame     = Mathf.Max(DropDownBorder, shownList);
            var controlsTop   = side is DropDownSide.Above ? anchorAt - controlsFrame : anchorAt;
            var listTop       = side is DropDownSide.Above ? controlsTop - listFrame : controlsTop + controlsFrame;
            return (new Rect(frameX, controlsTop, frameWidth, controlsFrame), new Rect(frameX, listTop, frameWidth, listFrame));
        }

        // Each window is held to its size through its min and max size, so those change with it. Changed alone, they would resize the window
        // where it is, its top-left kept, before it moves: one moved by its top, the list above its button, would show a gap at its bottom.
        // So they first let both sizes through, the window then moves and resizes in one step, and they hold it at its new size.
        private static void Frame(EditorWindow window, Rect rect) {
            window.minSize  = Vector2.Min(window.minSize, rect.size);
            window.maxSize  = Vector2.Max(window.maxSize, rect.size);
            window.position = rect;
            window.minSize  = window.maxSize = rect.size;
        }

        private bool StopMoving(EditorApplication.CallbackFunction expected = null) {
            var callback = expected ?? moving;
            if (callback != null) EditorApplication.update -= callback;
            if (moving != callback) return false;

            moving = null;
            return true;
        }

        private static Action<EditorWindow, Vector2> FindSetFrameFloor() {
            const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var parent    = typeof(EditorWindow).GetField("m_Parent", Members);
            var container = parent?.FieldType.GetProperty("window", Members);
            var setSizes  = container?.PropertyType.GetMethod("SetMinMaxSizes", Members, null, new[] { typeof(Vector2), typeof(Vector2) }, null);
            if (setSizes != null) return (window, size) => setSizes.Invoke(container.GetValue(parent.GetValue(window)), new object[] { size, size });

            Debug.LogWarning($"[{nameof(SearchWindow)}] ContainerWindow.SetMinMaxSizes is gone from this version of Unity: a drop-down may show taller for a moment as it opens.");
            return (_, _) => { };
        }

        private static Action<EditorWindow> FindBringToFront() {
            const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var parent    = typeof(EditorWindow).GetField("m_Parent", Members);
            var container = parent?.FieldType.GetProperty("window", Members);
            var bringLive = container?.PropertyType.GetMethod("Internal_BringLiveAfterCreation", Members, null, new[] { typeof(bool), typeof(bool), typeof(bool) }, null);
            if (bringLive != null) {
                return window => {
                    var host = parent.GetValue(window);
                    var shown = host == null ? null : container.GetValue(host);
                    if (shown != null) bringLive.Invoke(shown, new object[] { true, false, false });
                };
            }

            Debug.LogWarning($"[{nameof(SearchWindow)}] ContainerWindow.Internal_BringLiveAfterCreation is gone from this version of Unity: a drop-down closed by a click on another window folds behind it.");
            return _ => { };
        }

        private static Action<EditorWindow> FindShowWithoutFocus() {
            var showMode = typeof(EditorWindow).Assembly.GetType("UnityEditor.ShowMode");
            var method   = showMode == null ? null : typeof(EditorWindow).GetMethod("ShowPopupWithMode", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { showMode, typeof(bool) }, null);
            if (method != null) {
                var popupMenu = Enum.Parse(showMode, "PopupMenu");
                return window => method.Invoke(window, new[] { popupMenu, false });
            }

            Debug.LogWarning($"[{nameof(SearchWindow)}] EditorWindow.ShowPopupWithMode is gone from this version of Unity: a drop-down's list takes the focus as it shows.");
            return window => window.ShowPopup();
        }

        private static Action<EditorWindow> FindInternal(string name, Action<EditorWindow> fallback) {
            var method = typeof(EditorWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (method != null) return (Action<EditorWindow>)Delegate.CreateDelegate(typeof(Action<EditorWindow>), method);

            Debug.LogWarning($"[{nameof(SearchWindow)}] EditorWindow.{name} is gone from this version of Unity: a drop-down's list may show a little less smoothly.");
            return fallback;
        }

        /// <summary>Takes <paramref name="element"/> from one opacity to another, in place of switching it on or off at once, then runs <paramref name="onDone"/>.</summary>
        private void Fade(VisualElement element, float from, float to, Action onDone = null) {
            if (!IsOpen) return;
            if (fades.TryGetValue(element, out var previous)) PauseScheduled(previous);
            element.style.opacity = from;

            var start = EditorApplication.timeSinceStartup;
            IVisualElementScheduledItem fade = null;
            fade = Schedule(element, () => {
                if (!fades.TryGetValue(element, out var current) || current != fade) return;
                var progress = Mathf.Clamp01((float)((EditorApplication.timeSinceStartup - start) / FadeDuration));
                element.style.opacity = Mathf.Lerp(from, to, progress);
                if (progress < 1f) return;

                fade.Pause();
                scheduled.Remove(fade);
                fades.Remove(element);
                onDone?.Invoke();
            }, repeat: true).Every(10);
            fades[element] = fade;
        }

        #endregion

        #region Sections

        internal void OnSectionProgress(SectionState state) {
            if (!IsOpen || !sections.Contains(state) || content == null) return;

            UpdateTabs();
            if (state == ActiveSection) buildProgressBar.value = state.BuildProgress;
        }

        internal void OnSectionReady(SectionState state) {
            if (!IsOpen || !sections.Contains(state)) return;
            state.NavigationStack.Clear();
            if (state.Root != null) state.NavigationStack.Push(state.Root);

            RefreshSection(state);

            state.PickableCount = 0;
            foreach (var node in state.AllFlattened) {
                if (node.Data != null && node.DisabledReason == null) state.PickableCount++;
            }

            // A real object pulls the window over to its tab. None sits in every tab, so it is highlighted in each and
            // moves nothing.
            if (isInitialDataPending && RevealInitialData(this, state) && initialData != null) {
                isInitialDataPending = false;
                if (!userTookOver) activeSectionIndex = sections.IndexOf(state);
            }

            // The window may not have built its UI yet; CreateGUI shows the section then.
            if (content == null) return;

            if (state != ActiveSection) {
                UpdateTabs();
                return;
            }

            // Shown before the loading view was due: the list appears as it is. Shown after: it fades in once the view has been up long enough.
            PauseScheduled(loadingTimer);
            if (!isLoadingShown) {
                Reveal(this, false);
                return;
            }

            var wait = LoadingMinimumMs - (long)((EditorApplication.timeSinceStartup - loadingShownAt) * 1000.0);
            if (wait <= 0) Reveal(this, true);
            else Schedule(content, () => {
                if (state == ActiveSection) Reveal(this, true);
            }).StartingIn(wait);

            static void Reveal(SearchWindow context, bool fade) {
                if (!context.IsOpen) return;
                context.isLoadingShown = false;
                if (context.content == null || context.ActiveSection is not { IsBuilding: false }) return;

                context.ApplyFilter();
                context.RefreshView(restoreScroll: true);
                if (fade) context.Fade(context.page.Root, 0f, 1f);
            }

            /// <summary>Opens the folders above the initial value in this section and selects it; false when it is not here.</summary>
            static bool RevealInitialData(SearchWindow context, SectionState state) {
                if (state.Root == null || !string.IsNullOrWhiteSpace(context.searchText)) return false;

                var ancestors = new List<SearchNode>();
                if (!FindLeaf(state.Root, context.initialData, ancestors, out var index)) return false;

                foreach (var ancestor in ancestors) state.NavigationStack.Push(ancestor);
                RefreshSection(state);
                state.SelectedIndex = index;
                state.ScrollOffset  = 0f;
                state.RevealPending = true;
                return true;

                static bool FindLeaf(SearchNode parent, object data, List<SearchNode> ancestors, out int index) {
                    index = -1;
                    var children = parent.Children;
                    if (children == null) return false;

                    for (var i = 0; i < children.Count; i++) {
                        var child = children[i];
                        if (child == null) continue;

                        if (!child.HasChildren) {
                            if (data == null ? child.Data == null : Equals(child.Data, data)) {
                                index = i;
                                return true;
                            }

                            continue;
                        }

                        // None sits at the top level, so there is nothing to look for inside folders.
                        if (data == null) continue;

                        ancestors.Add(child);
                        if (FindLeaf(child, data, ancestors, out index)) return true;

                        ancestors.RemoveAt(ancestors.Count - 1);
                    }

                    return false;
                }
            }
        }

        private static void RefreshSection(SectionState state) {
            state.CurrentItems.Clear();
            if (state.NavigationStack.Count > 0) {
                var current = state.NavigationStack.Peek();
                if (current.Children != null) state.CurrentItems.AddRange(current.Children);
            }

            // A search always covers the whole tree, whatever level is open.
            state.AllFlattened.Clear();
            if (state.Root != null) FlattenTree(state.Root, state.AllFlattened);

            // Each node also learns its folder and the path of folders above it, for a search across the whole tree.
            static void FlattenTree(SearchNode node, List<SearchNode> result, string path = "") {
                if (node?.Children == null) return;

                foreach (var child in node.Children) {
                    if (child == null) continue;

                    child.parent = node;
                    child.path   = path;
                    result.Add(child);
                    if (child.HasChildren) FlattenTree(child, result, path.Length == 0 ? child.PlainLabel : $"{path}/{child.PlainLabel}");
                }
            }
        }

        #endregion

        #region Search and navigation

        private void ApplyFilter() {
            var section = ActiveSection;
            if (section == null || section.IsBuilding) return;

            section.FilteredItems.Clear();
            if (string.IsNullOrWhiteSpace(searchText)) {
                isInSearchMode = false;
                section.FilteredItems.AddRange(section.CurrentItems);
                return;
            }

            isInSearchMode = true;
            var terms = searchText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            scoredNodes.Clear();
            foreach (var node in section.AllFlattened) {
                if (node.TryScore(terms, out var score)) scoredNodes.Add(new ScoredNode(node, score, scoredNodes.Count));
            }

            scoredNodes.Sort(ScoredNode.Comparison);
            foreach (var scored in scoredNodes) section.FilteredItems.Add(scored.Node);

            if (section.FilteredItems.Count > 0 && section.SelectedIndex < 0) {
                section.SelectedIndex = 0;
            } else if (section.SelectedIndex >= section.FilteredItems.Count) {
                section.SelectedIndex = section.FilteredItems.Count - 1;
            }
        }

        private void SelectItem(SearchNode item) {
            if (item.DisabledReason != null || isClosing) return;

            isShowingNext = false;
            isKeptOpen    = false;
            onItemSelected?.Invoke(item);
            if (isShowingNext || isKeptOpen) return;

            isPicked = true;
            Dismiss();
        }

        /// <summary>
        /// Keeps the window open after the pick being handled, for a pick that toggles something and may be followed by more: call it from the pick's callback.
        /// </summary>
        protected void KeepOpen() {
            isKeptOpen = true;
        }

        /// <summary>
        /// Refreshes the visible rows and reapplies an active search when their metadata changes.
        /// </summary>
        protected void RefreshRows() {
            if (page == null) return;

            if (isInSearchMode) {
                ApplyFilter();
                RefreshView();
                return;
            }

            InvalidateColumns(page);
            UpdateColumns(page);
            page.List.RefreshItems();
        }

        private void NavigateInto(SearchNode item) {
            var section = ActiveSection;
            if (section == null || !item.HasChildren) return;

            userTookOver = true;
            SaveLevelState(section);
            var previousPage = page;
            section.NavigationStack.Push(item);
            OpenLevel(section, previousPage, forward: true);
        }

        /// <summary>Leaves the results for <paramref name="folder"/>, wherever it is in the tree, sliding in as when entering it step by step.</summary>
        private void OpenFolder(SearchNode folder) {
            var section = ActiveSection;
            if (section?.Root == null) return;

            var chain = new List<SearchNode>();
            for (var node = folder; node != null && node != section.Root; node = node.parent) chain.Add(node);
            chain.Reverse();

            userTookOver = true;
            section.NavigationStack.Clear();
            section.NavigationStack.Push(section.Root);
            foreach (var node in chain) section.NavigationStack.Push(node);
            OpenLevel(section, page, forward: true);
        }

        private void NavigateBack() {
            var section = ActiveSection;
            if (section == null || section.NavigationStack.Count <= 1) return;

            userTookOver = true;
            SaveLevelState(section);
            var previousPage = page;
            section.NavigationStack.Pop();
            OpenLevel(section, previousPage, forward: false);
        }

        private void OpenLevel(SectionState section, Page previousPage, bool forward) {
            searchText = string.Empty;
            searchField.SetValueWithoutNotify(string.Empty);

            RefreshSection(section);
            RestoreLevelState(section);
            ApplyFilter();

            FinishAnimation();
            page = CreatePage();
            content.Add(page.Root);
            RefreshView(restoreScroll: true);
            StartAnimation(previousPage, forward);

            static void RestoreLevelState(SectionState section) {
                var current = section.NavigationStack.Peek();
                if (section.LevelStates.TryGetValue(current, out var state)) {
                    section.ScrollOffset  = state.ScrollOffset;
                    section.SelectedIndex = state.SelectedIndex;
                } else {
                    section.ScrollOffset  = 0f;
                    section.SelectedIndex = -1;
                }
            }
        }

        private void SaveLevelState(SectionState section) {
            if (section.NavigationStack.Count == 0) return;

            var current = section.NavigationStack.Peek();
            if (!section.LevelStates.TryGetValue(current, out var state)) {
                state                        = new LevelState();
                section.LevelStates[current] = state;
            }

            state.ScrollOffset  = page.ScrollFromStart;
            state.SelectedIndex = section.SelectedIndex;
        }

        private bool TryGetSelected(out SearchNode item) {
            var index = page.SelectedIndex;
            item = index >= 0 && index < page.Items.Count ? page.Items[index] : null;
            return item != null;
        }

        private void Select(int index, bool scrollTo, bool pointer = false) {
            var previous = page.SelectedIndex;
            page.PointerSelection = pointer;
            page.HoveredIndex = pointer ? index : -1;
            page.SelectedIndex = index;
            if (ActiveSection != null) ActiveSection.SelectedIndex = index;

            if (previous != index && previous >= 0 && previous < page.Items.Count) page.List.RefreshItem(page.VisualOf(previous));
            if (index < 0 || index >= page.Items.Count) return;

            page.List.RefreshItem(page.VisualOf(index));
            if (scrollTo) page.List.ScrollToItem(page.VisualOf(index));
        }

        #endregion

        #region UI

        private void CreateGUI() {
            // A domain reload recreates the window without its callback, so there is nothing to pick for.
            if (onItemSelected == null) {
                Close();
                return;
            }

            var root = rootVisualElement;
            root.AddToClassList(Uss.Root);

            var styleSheet = LoadStyleSheet();
            if (styleSheet != null) root.styleSheets.Add(styleSheet);

            // Focusable for the keys to reach it when there is no search field to hold the focus.
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>((argument0) => OnKeyDown(this, argument0), TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationMoveEvent>((argument0) => IgnoreNavigation(this, argument0), TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>((argument0) => IgnoreNavigation(this, argument0), TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationCancelEvent>((argument0) => IgnoreNavigation(this, argument0), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(_ => FocusSearchField());
            if (mode is SearchWindowMode.Window) TrackPointer(root);

            BuildUI();

            static void OnKeyDown(SearchWindow context, KeyDownEvent evt) {
                if (evt.keyCode is KeyCode.Escape) {
                    Consume(                    context, evt);
                    context.Dismiss();
                    return;
                }

                var section = context.ActiveSection;
                if (context.isAnimating || section == null || section.IsBuilding) {
                    if (evt.keyCode is KeyCode.UpArrow or KeyCode.DownArrow or KeyCode.Return or KeyCode.KeypadEnter) Consume(context, evt);
                    return;
                }

                switch (evt.keyCode) {
                    case KeyCode.UpArrow:
                    case KeyCode.DownArrow:
                        context.userTookOver = true;
                        Step(context, evt.keyCode is KeyCode.UpArrow ? -1 : 1);
                        Consume(                        context, evt);
                        break;
                    case KeyCode.Return:
                    case KeyCode.KeypadEnter:
                        Consume(                        context, evt);
                        if (!context.TryGetSelected(out var chosen)) break;

                        if (!chosen.HasChildren) context.SelectItem(chosen);
                        else if (context.isInSearchMode) context.OpenFolder(chosen);
                        else context.NavigateInto(chosen);
                        break;
                    case KeyCode.Backspace:
                    case KeyCode.LeftArrow:
                        if (!string.IsNullOrEmpty(context.searchText)) break;

                        Consume(
                        context, evt);
                        context.NavigateBack();
                        break;
                    case KeyCode.RightArrow:
                        if (!string.IsNullOrEmpty(context.searchText) || !context.TryGetSelected(out var folder)) break;

                        if (folder.HasChildren) {
                            Consume(                            context, evt);
                            context.NavigateInto(folder);
                        } else if (folder.HasNextStep) {
                            Consume(                            context, evt);
                            context.SelectItem(folder);
                        }

                        break;
                }

                // Moves the highlight a row up or down on screen, wrapping around; with none, from the top or the bottom.
                static void Step(SearchWindow context, int rows) {
                    var count = context.page.Items.Count;
                    if (count is 0) return;

                    var row = context.page.SelectedIndex < 0 ? (rows > 0 ? -1 : count) : context.page.VisualOf(context.page.SelectedIndex);
                    context.Select(context.page.VisualOf((row + rows + count) % count), scrollTo: true);
                }
            }

            /// <summary>Keeps arrow keys and Enter from moving focus out of the search field.</summary>
            static void IgnoreNavigation(SearchWindow context, EventBase evt) {
                Consume(                context, evt);
            }

            static void Consume(SearchWindow context, EventBase evt) {
                evt.StopImmediatePropagation();
                context.rootVisualElement.focusController?.IgnoreEvent(evt);
            }
        }

        // Where the pointer is over the list, for a scroll to move the highlight to the row now under it.
        private void TrackPointer(VisualElement root) {
            root.RegisterCallback<PointerMoveEvent>(evt => {
                lastPointerPosition = evt.position;
                isPointerInside     = true;
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerLeaveEvent>(_ => isPointerInside = false);
        }

        /// <summary>
        /// The window's content under the root: the controls, a title in a drop-down, which has no title bar to carry it, the search field and the tabs, then the list; in a drop-down, the list in a window of its own.
        /// </summary>
        private void BuildUI() {
            var root = rootVisualElement;
            root.EnableInClassList(Uss.DropDown, mode is SearchWindowMode.DropDown);
            root.EnableInClassList(Uss.Above, mode is SearchWindowMode.DropDown && side is DropDownSide.Above);
            root.EnableInClassList(Uss.NoControls, mode is SearchWindowMode.DropDown && HidesControls);
            root.EnableInClassList(Uss.EdgeOnly, mode is SearchWindowMode.DropDown && HasNoControls && !HidesControls);

            controls = new VisualElement();
            controls.AddToClassList(Uss.Controls);
            root.Add(controls);

            header = null;
            if (mode is SearchWindowMode.DropDown && !string.IsNullOrEmpty(headerText)) {
                header = new Label(headerText);
                header.AddToClassList(Uss.Header);
                controls.Add(header);
            }

            searchField = new ToolbarSearchField();
            searchField.AddToClassList(Uss.Search);
            searchField.SetValueWithoutNotify(searchText);
            searchField.RegisterValueChangedCallback(evt => OnSearchChanged(this, evt.newValue));
            searchField.style.display = showsSearch ? DisplayStyle.Flex : DisplayStyle.None;
            controls.Add(searchField);

            if (sections.Count > 1) controls.Add(CreateTabBar(this));

            content = new VisualElement();
            content.AddToClassList(Uss.Content);
            if (mode is SearchWindowMode.DropDown) {
                // The list's window shows after this one, so this one takes the focus back for the keys to reach the search field.
                // On a next step picked with a click, the list holds the focus: it leaves the list for this window, not for elsewhere.
                OpenListWindow(this);
                listWindow.rootVisualElement.Add(content);
                isTakingFocusBack = true;
                Focus();
            } else {
                root.Add(content);
            }

            buildProgressBar = new ProgressBar { title = "Building...", lowValue = 0f, highValue = 1f };
            buildProgressBar.AddToClassList(Uss.BuildProgress);
            content.Add(buildProgressBar);

            page = CreatePage();
            content.Add(page.Root);
            ScheduleLoading(this);

            ApplyFilter();
            RefreshView(restoreScroll: true);
            FocusSearchField();
            // A next step may come with controls of its own, or none.
            ShapeCorners();

            // The list's window, shown beside the controls without taking their focus; it holds the content.
            static void OpenListWindow(SearchWindow context) {
                if (context.listWindow != null) return;

                context.listWindow = CreateInstance<SearchListWindow>();
                context.listWindow.owner = context;

                var root = context.listWindow.rootVisualElement;
                root.AddToClassList(Uss.Root);
                root.AddToClassList(Uss.DropDown);
                root.AddToClassList(Uss.ListFrame);
                root.EnableInClassList(Uss.Above, context.side is DropDownSide.Above);
                var styleSheet = LoadStyleSheet();
                if (styleSheet != null) root.styleSheets.Add(styleSheet);
                context.TrackPointer(root);
                // A click ends with the pointer's release, a drag of the scroll bar with the bar letting go of the pointer, wherever it is released:
                // the bar holds the pointer while dragged and keeps the release to itself.
                root.RegisterCallback<PointerUpEvent>(_ => context.Schedule(root, () => TakeFocusBack(context)), TrickleDown.TrickleDown);
                root.RegisterCallback<PointerCaptureOutEvent>(_ => context.Schedule(root, () => TakeFocusBack(context)), TrickleDown.TrickleDown);

                // Sized again once shown, as showing it gives it a size of its own.
                var folded = context.GetFrames(context.anchor, 0f, 0f).List;
                Frame(context.listWindow, folded);
                BorderlessWindow.Show(context.listWindow, () => showWithoutFocus(context.listWindow));
                BorderlessWindow.KeepOnTop(context.listWindow);
                setFrameFloor(context.listWindow, folded.size);
                Frame(context.listWindow, folded);

                // The list keeps the focus while the click on it lasts, and gives it back once it ends: taken back at once, the list would lose the press itself.
                static void TakeFocusBack(SearchWindow context) {
                    if (!context.IsOpen || context.listWindow == null || focusedWindow != context.listWindow) return;

                    context.isTakingFocusBack = true;
                    context.Focus();
                    context.FocusSearchField();
                }
            }

            // The loading view waits before it shows, so a section built quickly never flashes it.
            static void ScheduleLoading(SearchWindow context) {
                context.PauseScheduled(context.loadingTimer);
                if (!context.IsOpen) return;
                context.isLoadingShown = false;
                if (context.ActiveSection is not { IsBuilding: true }) return;

                var section = context.ActiveSection;
                IVisualElementScheduledItem timer = null;
                timer = context.Schedule(context.rootVisualElement, () => {
                    if (context.loadingTimer != timer || context.ActiveSection != section || section is not { IsBuilding: true }) return;

                    context.isLoadingShown = true;
                    context.loadingShownAt = EditorApplication.timeSinceStartup;
                    context.RefreshView();
                }).StartingIn(LoadingDelayMs);
                context.loadingTimer = timer;
            }

            static void OnSearchChanged(SearchWindow context, string text) {
                context.searchText   = text ?? string.Empty;
                context.userTookOver = true;

                // Start from the top so the best match is the one highlighted.
                if (context.ActiveSection != null) context.ActiveSection.SelectedIndex = -1;

                context.FinishAnimation();
                context.ApplyFilter();
                context.RefreshView();
            }

            static VisualElement CreateTabBar(SearchWindow context) {
                var bar = new Toolbar();
                bar.AddToClassList(Uss.TabBar);

                for (var i = 0; i < context.sections.Count; i++) {
                    var index = i;
                    var tab   = new ToolbarToggle();
                    tab.AddToClassList(Uss.Tab);
                    tab.RegisterValueChangedCallback(evt => {
                        if (evt.newValue) SwitchSection(context, index);
                        tab.SetValueWithoutNotify(index == context.activeSectionIndex);
                    });

                    var progress = new VisualElement { pickingMode = PickingMode.Ignore };
                    progress.AddToClassList(Uss.TabProgress);
                    tab.Add(progress);

                    context.tabs.Add(tab);
                    context.tabProgressBars.Add(progress);
                    bar.Add(tab);
                }

                return bar;

                // The new tab slides in from the side it sits on, as a deeper level does.
                static void SwitchSection(SearchWindow context, int index) {
                    if (index == context.activeSectionIndex || context.sections[index].IsBuilding) return;

                    context.userTookOver = true;
                    context.FinishAnimation();
                    if (context.ActiveSection != null) context.ActiveSection.ScrollOffset = context.page.ScrollFromStart;

                    var forward = index > context.activeSectionIndex;
                    context.activeSectionIndex = index;
                    context.ApplyFilter();

                    var previousPage = context.page;
                    context.page = context.CreatePage();
                    context.content.Add(context.page.Root);
                    context.RefreshView(restoreScroll: true);
                    context.StartAnimation(previousPage, forward);
                }
            }
        }

        /// <summary>
        /// The stylesheet sits next to this script.<br/>
        /// It is found through this assembly's asmdef rather than a fixed "Packages/..." path, so it still loads when the package is renamed or embedded under Assets.
        /// </summary>
        private static StyleSheet LoadStyleSheet() {
            if (cachedStyleSheet != null) return cachedStyleSheet;

            var assemblyName = typeof(SearchWindow).Assembly.GetName().Name;
            var asmdefPath   = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assemblyName);
            if (string.IsNullOrEmpty(asmdefPath)) return null;

            var path = $"{Path.GetDirectoryName(asmdefPath)?.Replace('\\', '/')}/{StyleSheetPath}";
            cachedStyleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            if (cachedStyleSheet == null) Debug.LogWarning($"[{nameof(SearchWindow)}] No stylesheet at {path}");

            return cachedStyleSheet;
        }

        private void UpdateTabs() {
            for (var i = 0; i < tabs.Count; i++) {
                var section = sections[i];
                tabs[i].text = section.IsBuilding
                    ? $"{section.Label}  {section.BuildProgress:P0}"
                    : $"{section.Label} ({section.PickableCount})";
                tabs[i].SetValueWithoutNotify(i == activeSectionIndex);
                tabs[i].SetEnabled(!section.IsBuilding);

                tabProgressBars[i].style.display = section.IsBuilding ? DisplayStyle.Flex : DisplayStyle.None;
                tabProgressBars[i].style.width   = Length.Percent(section.BuildProgress * 100f);
            }
        }

        /// <param name="restoreScroll">
        /// True when the list shows another level or tab, so it goes back to where that one was scrolled.<br/>
        /// Typing keeps the current scroll and only brings the selected row into view.
        /// </param>
        private void RefreshView(bool restoreScroll = false) {
            if (!IsOpen) return;
            if (content == null) return;

            UpdateTabs();

            var section    = ActiveSection;
            var isBuilding = section == null || section.IsBuilding;
            buildProgressBar.style.display = isBuilding && isLoadingShown ? DisplayStyle.Flex : DisplayStyle.None;
            page.Root.style.display        = isBuilding ? DisplayStyle.None : DisplayStyle.Flex;
            if (isBuilding) {
                buildProgressBar.value = section?.BuildProgress ?? 0f;

                // A drop-down opens on the loading view only once it is due, folded until then.
                if (mode is SearchWindowMode.DropDown && isLoadingShown) {
                    contentHeight = DropDownLoadingHeight;
                    FitDropDown(this);
                }

                return;
            }

            page.IsInSearchMode = isInSearchMode;
            page.SelectedIndex  = section.SelectedIndex;
            page.Items.Clear();
            page.Items.AddRange(section.FilteredItems);
            page.ShowsIcons = page.Items.Exists(item => item.HasIcon);
            page.PointerSelection = false;
            page.HoveredIndex = -1;
            InvalidateColumns(page);

            var hasBreadcrumb = section.NavigationStack.Count > 1;
            page.Breadcrumb.style.display = hasBreadcrumb ? DisplayStyle.Flex : DisplayStyle.None;
            page.BreadcrumbLabel.text     = hasBreadcrumb ? section.NavigationStack.Peek().Label ?? string.Empty : string.Empty;

            // A drop-down's list is as tall as its rows, up to what the screen allows; told before the rows change, so the scroll bar
            // does not show for rows the list is about to grow to.
            if (mode is SearchWindowMode.DropDown) {
                contentHeight = (hasBreadcrumb ? BreadcrumbHeight : 0f) + Mathf.Max(1, page.Items.Count) * ItemHeight;
                listHeight    = GetListHeight(this);
                UpdateScroller();
            }

            UpdateColumns(page);
            page.List.RefreshItems();
            var measuredPage = page;
            Schedule(measuredPage.List, () => UpdateColumns(measuredPage));

            // Search results and a value revealed on open both bring the selected row into view.
            var scrollToSelection = isInSearchMode || section.RevealPending;
            section.RevealPending = false;

            // The scroll view clamps offsets until it has a size, so both run once the layout has run: in a drop-down, once it has placed itself, which may turn the list over.
            var scrollOffset = section.ScrollOffset;
            var boundPage    = page;
            if (mode is SearchWindowMode.DropDown) {
                Action afterLayout = null;
                afterLayout = () => {
                    boundPage.AfterFitting.Remove(afterLayout);
                    if (!boundPage.IsReleased) Scroll(restoreScroll, boundPage, scrollOffset, scrollToSelection);
                };
                boundPage.AfterFitting.Add(afterLayout);
                FitDropDown(this, afterLayout);
            } else Schedule(boundPage.List, () => Scroll(restoreScroll, boundPage, scrollOffset, scrollToSelection));

            static void Scroll(bool restoreScroll, Page boundPage, float scrollOffset, bool scrollToSelection) {
                if (restoreScroll) boundPage.ScrollFromStart = scrollOffset;
                if (scrollToSelection && boundPage.SelectedIndex >= 0) boundPage.List.ScrollToItem(boundPage.VisualOf(boundPage.SelectedIndex));
            }

            /// <summary>
            /// Fits a drop-down to its controls and its rows once the layout knows them, then runs <paramref name="afterLayout"/>, as a scroll needs the layout too.<br/>
            /// The first fit unfolds it.<br/>
            /// While searching the list fits the results by its far edge alone, the controls staying where they are: rows its side has no room for scroll, where any other change of size moves the anchor to make room.
            /// </summary>
            static void FitDropDown(SearchWindow context, Action afterLayout = null) {
                if (!context.IsOpen || context.mode is not SearchWindowMode.DropDown || context.controls == null) return;

                if (afterLayout != null) context.afterFitting.Add(afterLayout);
                if (context.fitting != null) return;

                // Polled on each editor update, out of the panels' own loops, drawing both windows at once so their layout runs there and then.
                EditorApplication.CallbackFunction fit = null;
                fit = () => {
                    if (!context.IsOpen || context.fitting != fit || context.controls == null) {
                        context.StopFitting(fit);
                        return;
                    }

                    repaintNow(context);
                    if (!context.IsOpen || context.fitting != fit) return;
                    if (context.listWindow != null) repaintNow(context.listWindow);
                    if (!context.IsOpen || context.fitting != fit) return;

                    // Controls with nothing to show are rightly none tall; others wait for their layout.
                    var measured = context.controls.layout.height;
                    if (float.IsNaN(measured) || measured <= 0f && !context.HasNoControls) return;

                    context.controlsHeight = lastControlsHeight = measured;

                    // Rows the screen has no room for scroll; the list waits for the layout to take the height it is given.
                    var isTyping = context.IsTyping;
                    var height   = context.listHeight = GetListHeight(context);
                    context.UpdateScroller();
                    if (Mathf.Abs(context.content.resolvedStyle.height - height) > .5f) {
                        context.content.style.height = height;
                        return;
                    }

                    if (context.page.Root.resolvedStyle.display is DisplayStyle.Flex && context.page.List.layout.height <= 0f) return;
                    if (context.WidenToRows()) return;

                    if (!context.IsOpen || context.fitting != fit) return;
                    var afterLayouts = context.afterFitting.ToArray();
                    context.afterFitting.Clear();
                    foreach (var after in afterLayouts) {
                        if (!context.IsOpen || context.fitting != fit) return;
                        after();
                    }
                    // A continuation can request another layout while this batch runs.
                    if (!context.IsOpen || context.fitting != fit || context.afterFitting.Count > 0) return;
                    if (!context.StopFitting(fit)) return;

                    var toAnchor = isTyping ? context.anchor : context.GetAnchor(context.openingAnchor ?? context.anchor, height);
                    context.openingAnchor = null;
                    context.MoveTo(toAnchor, context.GetControlsFrameHeight(), height + context.ListBorder);
                };
                context.fitting = fit;
                EditorApplication.update += fit;
            }

            // The list's height once it settles: as tall as its rows, up to the room it has; while searching, the room on its side with the anchor kept.
            static float GetListHeight(SearchWindow owner) {
                return Mathf.Min(owner.contentHeight, owner.IsTyping ? GetListRoomAtAnchor(owner) : owner.GetMaxListHeight());

                // What the list has room for on its side with the anchor where it is.
                static float GetListRoomAtAnchor(SearchWindow context) {
                    var bounds = context.dropDownBounds;
                    var room   = context.side is DropDownSide.Below ? bounds.yMax - context.anchor : context.anchor - bounds.y;
                    return room - context.GetControlsFrameHeight() - context.ListBorder;
                }
            }
        }

        private Page CreatePage() {
            var newPage = new Page { Window = this, Root = new VisualElement(), Movable = (argument0) => IsMovable(this, argument0), Shift = ShiftOf };
            newPage.Root.AddToClassList(Uss.Page);

            newPage.Breadcrumb = new VisualElement();
            newPage.Breadcrumb.AddToClassList(Uss.Breadcrumb);
            newPage.Breadcrumb.RegisterCallback<PointerDownEvent>(evt => {
                if (evt.button != 0 || isAnimating || newPage != page) return;

                evt.StopPropagation();
                NavigateBack();
            });

            var backIcon = new Image {
                image       = EditorGUIUtility.IconContent("back").image,
                scaleMode   = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            backIcon.AddToClassList(Uss.BreadcrumbIcon);
            newPage.Breadcrumb.Add(backIcon);

            newPage.BreadcrumbLabel = new Label { pickingMode = PickingMode.Ignore };
            newPage.BreadcrumbLabel.AddToClassList(Uss.BreadcrumbLabel);
            newPage.Breadcrumb.Add(newPage.BreadcrumbLabel);
            newPage.Root.Add(newPage.Breadcrumb);

            newPage.List = new ListView {
                itemsSource                = newPage.Items,
                fixedItemHeight            = ItemHeight,
                virtualizationMethod       = CollectionVirtualizationMethod.FixedHeight,
                selectionType              = SelectionType.None,
                horizontalScrollingEnabled = false,
                focusable                  = false,
                makeItem                   = () => MakeRow(this, newPage),
                bindItem                   = (row, index) => BindRow(newPage, row, index)
            };
            newPage.List.AddToClassList(Uss.List);
            Schedule(newPage.List, () => {
                if (RefreshColumnFonts(newPage, newPage.List.Q(className: Uss.Row))) UpdateColumns(newPage);
            }, repeat: true).Every(250);
            newPage.List.RegisterCallback<GeometryChangedEvent>(evt => {
                if (evt.oldRect.size != evt.newRect.size) InvalidateColumns(newPage);
                UpdateColumns(newPage);
            });
            newPage.List.RegisterCallback<PointerLeaveEvent>(_ => {
                var previous = newPage.HoveredIndex;
                newPage.HoveredIndex = -1;
                if (previous >= 0 && previous < newPage.Items.Count) newPage.List.RefreshItem(newPage.VisualOf(previous));
            });
            newPage.IsReversed = mode is SearchWindowMode.DropDown && side is DropDownSide.Above;
            if (mode is SearchWindowMode.DropDown) newPage.ShowsScroller = false;

            // The wheel moves the rows but not the pointer, so no move event follows; pick the new row once it is laid out.
            // Trickle down: the inner ScrollView stops the wheel event after scrolling, so it never bubbles up to here.
            newPage.List.RegisterCallback<WheelEvent>(_ => {
                if (!newPage.IsReleased) Schedule(newPage.List, () => { if (page == newPage) SelectRowUnderPointer(this); });
            }, TrickleDown.TrickleDown);
            newPage.Root.Add(newPage.List);

            return newPage;

            static VisualElement MakeRow(SearchWindow context, Page owner) {
                var row = new VisualElement();
                row.AddToClassList(Uss.Row);
                row.RegisterCallback<GeometryChangedEvent>(_ => UpdateColumns(owner));

                var icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList(Uss.RowIcon);
                row.Add(icon);

                var label = new Label { enableRichText = true, pickingMode = PickingMode.Ignore };
                label.AddToClassList(Uss.RowLabel);
                row.Add(label);

                var secondary = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                secondary.AddToClassList(Uss.RowSecondary);
                row.Add(secondary);
                var badge = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                badge.AddToClassList(Uss.RowBadge);
                row.Add(badge);

                var arrow = new IconElement(IconShape.TriangleRight);
                arrow.style.width = 14;
                arrow.style.height = 12;
                arrow.AddToClassList(Uss.RowArrow);
                row.Add(arrow);

                // Picks nothing: it runs the choice's action, then the window closes as on Escape, onCanceled included.
                var action = new Button();
                action.AddToClassList(Uss.RowAction);
                action.clicked += () => {
                    if (context.isClosing || action.userData is not SearchNode node) return;

                    node.Action?.Invoke();
                    context.Dismiss();
                };
                row.Add(action);

                // The handle of a row that can be dragged to another place (AllowReorder): two short bars, as a reorderable ListView's.
                // Picked, for its cursor; a press on it is the row's.
                var grip = new VisualElement();
                grip.AddToClassList(Uss.RowGrip);
                for (var bar = 0; bar < 2; bar++) {
                    var line = new VisualElement { pickingMode = PickingMode.Ignore };
                    line.AddToClassList(Uss.RowGripBar);
                    grip.Add(line);
                }

                row.Add(grip);

                // The highlight follows the mouse, like Unity's Add Component popup; it stays on a row being pressed or dragged.
                row.RegisterCallback<PointerMoveEvent>(evt => {
                    if (context.pressed != null) {
                        Drag(context, evt);
                        return;
                    }

                    if (context.isAnimating || owner != context.page || row.userData is not int index) return;

                    if (owner.PointerSelection && owner.HoveredIndex == index) return;
                    context.Select(index, scrollTo: false, pointer: true);
                });
                row.RegisterCallback<PointerUpEvent>(evt => {
                    if (evt.button == 0) Release(context, row, evt.pointerId);
                });
                row.RegisterCallback<PointerCaptureOutEvent>(evt => Release(context, row, evt.pointerId));

                row.RegisterCallback<PointerDownEvent>(evt => {
                    if (evt.button != 0 || context.isAnimating || owner != context.page || evt.target == action) return;
                    if (row.userData is not int index || index >= context.page.Items.Count) return;

                    if (!context.isInSearchMode && IsMovable(context, context.page.Items[index])) {
                        Press(context, row, evt, index);
                        return;
                    }

                    evt.StopPropagation();
                    context.Select(index, scrollTo: false);

                    var item = context.page.Items[index];
                    if (evt.clickCount == 2 || !item.HasChildren) context.SelectItem(item);
                    else if (context.isInSearchMode) context.OpenFolder(item);
                    else context.NavigateInto(item);
                });

                return row;

                // A press on a row that moves: it is held until the pointer moves far enough to drag it, or comes up to pick it.
                static void Press(SearchWindow context, VisualElement row, PointerDownEvent evt, int index) {
                    context.pressed    = context.page.Items[index];
                    context.pressedAt  = evt.position.y;
                    context.isDragging = false;
                    context.dragShift  = 0f;
                    row.CapturePointer(evt.pointerId);
                    evt.StopPropagation();
                    context.Select(index, scrollTo: false);
                }

                static void Drag(SearchWindow context, PointerMoveEvent evt) {
                    if (context.pressed == null) return;

                    var shift = evt.position.y - context.pressedAt;
                    if (!context.isDragging && Mathf.Abs(shift) < DragThreshold) return;

                    context.isDragging = true;
                    var from  = context.page.VisualOf(context.page.Items.IndexOf(context.pressed));
                    var slots = MovableSlots(context);
                    context.dragShift = Mathf.Clamp(shift, (slots.Min() - from) * ItemHeight, (slots.Max() - from) * ItemHeight);
                    var to = Mathf.Clamp(Mathf.RoundToInt(from + context.dragShift / ItemHeight), slots.Min(), slots.Max());

                    // The rows between the dragged row's place and the slot under it step aside by a row, toward the place it left.
                    var now = EditorApplication.timeSinceStartup;
                    for (var i = 0; i < context.page.Items.Count; i++) {
                        var node = context.page.Items[i];
                        if (node == context.pressed || !IsMovable(context, node)) continue;

                        var slot   = context.page.VisualOf(i);
                        var aside  = slot > from && slot <= to ? -ItemHeight : slot < from && slot >= to ? ItemHeight : 0f;
                        var exists = context.slides.TryGetValue(node, out var slide);
                        if (exists && Mathf.Approximately(slide.To, aside)) continue;
                        if (!exists && aside == 0f) continue;

                        var at = exists ? slide.Now : 0f;
                        context.slides[node] = new Slide { From = at, To = aside, Now = at, Start = now };
                    }

                    evt.StopPropagation();
                    context.ApplyShifts();
                    context.StartSliding();

                    static List<int> MovableSlots(SearchWindow context) {
                        var slots = new List<int>();
                        for (var i = 0; i < context.page.Items.Count; i++) {
                            if (IsMovable(context, context.page.Items[i])) slots.Add(context.page.VisualOf(i));
                        }

                        return slots;
                    }
                }

                // Up from a press: a pick with no drag; after one, the order the rows show in.
                static void Release(SearchWindow context, VisualElement row, int pointerId) {
                    if (context.pressed == null) return;

                    var node = context.pressed;
                    if (row.HasPointerCapture(pointerId)) row.ReleasePointer(pointerId);
                    if (!context.isDragging) {
                        context.pressed = null;
                        context.SelectItem(node);
                        return;
                    }

                    // The dragged row stays where it shows, for MoveRows to slide it into its slot from there.
                    context.slides[node] = new Slide { From = context.dragShift, To = context.dragShift, Now = context.dragShift, Start = EditorApplication.timeSinceStartup };
                    context.isDragging = false;
                    context.pressed    = null;

                    var order = context.page.Items.Where((argument0) => IsMovable(context, argument0)).OrderBy(item => context.page.VisualOf(context.page.Items.IndexOf(item)) * ItemHeight + context.ShiftOf(item)).ToList();
                    if (context.page.IsReversed) order.Reverse();
                    context.onReordered?.Invoke(order);
                    context.MoveRows();
                }
            }

            /// <summary>Follows the row under the pointer after scrolling, using the hover shade.</summary>
            static void SelectRowUnderPointer(SearchWindow context) {
                var panel = context.page.List.panel;
                if (!context.isPointerInside || context.isAnimating || panel == null) return;

                for (var element = panel.Pick(context.lastPointerPosition); element != null; element = element.parent) {
                    if (!element.ClassListContains(Uss.Row)) continue;

                    if (context.page.List.Contains(element) && element.userData is int index && index != context.page.SelectedIndex) {
                        context.Select(index, scrollTo: false, pointer: true);
                    }

                    return;
                }
            }

            // The list counts its rows from the top, the page from the search field.
            static void BindRow(Page owner, VisualElement row, int index) {
                index = owner.VisualOf(index);
                var item = owner.Items[index];
                row.userData = index;
                row.tooltip  = item.RowTooltip;
                row.EnableInClassList(Uss.SelectedRow, index == owner.SelectedIndex && !owner.PointerSelection);
                row.EnableInClassList(Uss.HoveredRow, index == owner.HoveredIndex);
                row.EnableInClassList(Uss.DisabledRow, item.DisabledReason != null);

                row[0].style.display  = owner.ShowsIcons ? DisplayStyle.Flex : DisplayStyle.None;
                ((Image)row[0]).image = item.Icon;
                ((Label)row[1]).text = RowText(owner, item);
                ((Label)row[2]).text = item.SecondaryLabel ?? string.Empty;
                ((Label)row[3]).text = item.BadgeLabel ?? string.Empty;
                row[4].style.display = item.HasChildren || item.HasNextStep || owner.HasMetadata && owner.ShowsArrows ? DisplayStyle.Flex : DisplayStyle.None;
                row[4].style.visibility = item.HasChildren || item.HasNextStep ? Visibility.Visible : Visibility.Hidden;

                var action = (Button)row[5];
                action.userData      = item;
                action.text          = item.ActionLabel;
                action.style.display = item.ActionLabel == null ? DisplayStyle.None : DisplayStyle.Flex;

                var movable = !owner.IsInSearchMode && owner.Movable(item);
                row[6].style.display = movable ? DisplayStyle.Flex : DisplayStyle.None;
                row[6].style.visibility = movable ? Visibility.Visible : Visibility.Hidden;
                ApplyColumns(owner, row);
                row.style.translate  = new Translate(0, owner.Shift(item));
            }

            static bool IsMovable(SearchWindow context, SearchNode node) {
                return context.canMove != null && node != null && node.DisabledReason == null && context.canMove(node);
            }
        }

        private static string RowText(Page owner, SearchNode item) {
            return (owner.IsInSearchMode ? item.GetSearchLabel() : item.Label ?? string.Empty) + (item.DisabledReason == null ? string.Empty : $"   ({item.DisabledReason})");
        }

        // The search field, or the root where the search field is hidden: a hidden field takes no focus, and the arrow keys would reach nothing.
        private void FocusSearchField() {
            Schedule(controls, () => {
                if (showsSearch && searchField?.Q<TextField>() is { } field) field.Focus();
                else rootVisualElement.Focus();
            });
        }

        private void StartAnimation(Page previousPage, bool forward) {
            isAnimating  = true;
            outgoingPage = previousPage;

            var start     = EditorApplication.timeSinceStartup;
            var direction = forward ? 1f : -1f;
            SetHorizontalOffset(page.Root, direction * 100f);

            IVisualElementScheduledItem current = null;
            current = Schedule(rootVisualElement, () => {
                if (!isAnimating || animation != current) return;

                var progress = Mathf.Clamp01((float)((EditorApplication.timeSinceStartup - start) / AnimationDuration));
                var eased    = 1f - Mathf.Pow(1f - progress, 3f);

                SetHorizontalOffset(page.Root, direction * 100f * (1f - eased));
                SetHorizontalOffset(outgoingPage.Root, -direction * 100f * eased);

                if (progress >= 1f && animation == current) FinishAnimation();
            }, repeat: true).Every(10);
            animation = current;
        }

        private void FinishAnimation() {
            if (!isAnimating) return;

            PauseScheduled(animation);
            animation = null;
            ReleasePage(outgoingPage);
            outgoingPage?.Root.RemoveFromHierarchy();
            outgoingPage = null;
            SetHorizontalOffset(page.Root, 0f);
            isAnimating = false;
        }

        private static void SetHorizontalOffset(VisualElement element, float percent) {
            element.style.translate = new Translate(Length.Percent(percent), 0f);
        }

        /// <summary>
        /// One level of the tree on screen.<br/>
        /// Navigating creates a new page and slides the old one out.<br/>
        /// Turned over in a drop-down above its button: its first item at the bottom, next to the search field, and scrolled from there.
        /// </summary>
        private sealed class Page {
            public SearchWindow Window;
            public readonly List<SearchNode> Items = new();
            public readonly HashSet<Action> AfterFitting = new();
            public bool IsReleased;

            public VisualElement Root;
            public VisualElement Breadcrumb;
            public Label         BreadcrumbLabel;
            public ListView      List;
            public int           SelectedIndex = -1;
            public bool          IsInSearchMode;
            public bool          IsReversed;
            public bool          ShowsIcons;
            public bool          PointerSelection;
            public int           HoveredIndex = -1;
            public bool          ColumnsMeasured;
            public bool          ColumnsStyled;
            public int           ColumnAttempts;
            public IVisualElementScheduledItem ColumnRetry;
            public (Font, FontDefinition, float, FontStyle) SecondaryFont;
            public (Font, FontDefinition, float, FontStyle) BadgeFont;
            public (Font, FontDefinition, float, FontStyle) ActionFont;
            public bool          HasMetadata;
            public bool          ShowsArrows;
            public float         SecondaryWidth;
            public float         BadgeWidth;
            public float         ActionWidth;
            public float         GripWidth;

            /// <summary>Whether a row can be dragged to another place, and how far it shows from its place as it slides there.</summary>
            public Func<SearchNode, bool>  Movable;
            public Func<SearchNode, float> Shift;

            /// <summary>How far the list is scrolled from where it starts: its top, or its bottom when turned over.</summary>
            public float ScrollFromStart {
                get {
                    var offset = Scroll.scrollOffset.y;
                    return IsReversed ? MaxScroll - offset : offset;
                }
                set => Scroll.scrollOffset = new Vector2(0f, IsReversed ? MaxScroll - value : value);
            }

            /// <summary>Whether the scroll bar shows, a drop-down deciding it rather than the scroll view, which would show it for rows the list is still growing to.</summary>
            public bool ShowsScroller {
                set => Scroll.verticalScrollerVisibility = value ? ScrollerVisibility.AlwaysVisible : ScrollerVisibility.Hidden;
            }

            private ScrollView Scroll => List.Q<ScrollView>();

            private float MaxScroll => Mathf.Max(0f, Items.Count * ItemHeight - Scroll.contentViewport.layout.height);

            /// <summary>An item's row from the top on screen, and back: the same, or counted from the bottom when turned over.</summary>
            public int VisualOf(int index) {
                return IsReversed && index >= 0 ? Items.Count - 1 - index : index;
            }
        }

        private enum DropDownSide {
            Below,
            Above
        }

        /// <summary>A search hit. Best score first; a shorter name wins a tie, then the order of the tree.</summary>
        private readonly struct ScoredNode {
            public static readonly Comparison<ScoredNode> Comparison = Compare;

            public readonly SearchNode Node;
            public readonly long       Score;
            public readonly int        Order;

            public ScoredNode(SearchNode node, long score, int order) {
                Node  = node;
                Score = score;
                Order = order;
            }

            private static int Compare(ScoredNode a, ScoredNode b) {
                var byScore = b.Score.CompareTo(a.Score);
                if (byScore != 0) return byScore;

                var byLength = a.Node.RankLength.CompareTo(b.Node.RankLength);
                return byLength != 0 ? byLength : a.Order.CompareTo(b.Order);
            }
        }

        /// <summary>Class names used in SearchWindow.uss.</summary>
        private static class Uss {
            public const string Root     = "search-window";
            public const string DropDown = "search-window--drop-down";
            public const string Above    = "search-window--above";
            public const string ListFrame = "search-window--list-frame";
            public const string NoControls = "search-window--no-controls";
            public const string EdgeOnly   = "search-window--edge-only";
            public const string Edge       = "search-window__edge";
            public const string Controls = "search-window__controls";

            public const string Header = "search-window__header";

            public const string Search        = "search-window__search";
            public const string TabBar        = "search-window__tab-bar";
            public const string Tab           = "search-window__tab";
            public const string TabProgress   = "search-window__tab-progress";
            public const string Content       = "search-window__content";
            public const string BuildProgress = "search-window__build-progress";

            public const string Page            = "search-window__page";
            public const string Breadcrumb      = "search-window__breadcrumb";
            public const string BreadcrumbIcon  = "search-window__breadcrumb-icon";
            public const string BreadcrumbLabel = "search-window__breadcrumb-label";
            public const string List            = "search-window__list";

            public const string Row         = "search-window__row";
            public const string HoveredRow  = "search-window__row--hovered";
            public const string RowSecondary = "search-window__row-secondary";
            public const string RowBadge     = "search-window__row-badge";
            public const string SelectedRow = "search-window__row--selected";
            public const string DisabledRow = "search-window__row--disabled";
            public const string RowIcon     = "search-window__row-icon";
            public const string RowLabel    = "search-window__row-label";
            public const string RowArrow    = "search-window__row-arrow";
            public const string RowAction   = "search-window__row-action";
            public const string RowGrip     = "search-window__row-grip";
            public const string RowGripBar  = "search-window__row-grip-bar";
        }

        #endregion
    }
}