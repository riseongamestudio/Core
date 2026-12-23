using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting;
using System.Runtime.CompilerServices;

namespace RiseOn.Core.PlatformKit
{
    internal enum PlatformTheme { System, Light, Dark }
    internal enum PlatformStyle { System, Ios, Android }
    public enum PlatformFeedbackCue { Tap, Confirm, Reject, LongPress, Selection }
    public enum PlatformFeedbackOwnership { PackOwned, NativeOwned }
    public enum PlatformAlertActionStyle { Default, Cancel, Destructive }
    public enum PlatformSheetResult { None, Back, Closed, Completed }
    public enum PlatformListState { Loading, Empty, Error, Ready }
    public enum PlatformListScope { All, Friends }

    [Serializable]
    public readonly struct PlatformAlertAction
    {
        public readonly string Label;
        public readonly PlatformAlertActionStyle Style;
        /// <summary>False shows the action without letting the player choose it.</summary>
        public readonly bool Enabled;
        public PlatformAlertAction(string label, PlatformAlertActionStyle style = PlatformAlertActionStyle.Default, bool enabled = true)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("An alert action needs a label.", nameof(label));
            if (!Enum.IsDefined(typeof(PlatformAlertActionStyle), style)) throw new ArgumentException($"Undefined action style {style}.", nameof(style));
            Label = label;
            Style = style;
            Enabled = enabled;
        }
    }

    public sealed class PlatformAlertRequest
    {
        public string Title { get; }
        public string Message { get; }
        public IReadOnlyList<PlatformAlertAction> Actions { get; }
        public PlatformAlertRequest(string title, string message, IReadOnlyList<PlatformAlertAction> actions)
        {
            if (actions == null || actions.Count < 1) throw new ArgumentException("An alert needs an action.", nameof(actions));
            var snapshot = new List<PlatformAlertAction>(actions);
            // A default struct skips the constructor's checks.
            for (var i = 0; i < snapshot.Count; i++) if (snapshot[i].Label == null) throw new ArgumentException("An alert action needs a label.", nameof(actions));
            var cancelCount = 0;
            for (var i = 0; i < snapshot.Count; i++) if (snapshot[i].Style is PlatformAlertActionStyle.Cancel) cancelCount++;
            if (cancelCount > 1) throw new ArgumentException("Native alerts support at most one cancel action.", nameof(actions));
            Title = title ?? string.Empty;
            Message = message ?? string.Empty;
            // Without an enabled action the player could never leave the alert.
            if (!snapshot.Exists(action => action.Enabled)) throw new ArgumentException("An alert needs an enabled action.", nameof(actions));
            Actions = Array.AsReadOnly(snapshot.ToArray());
        }
        /// <summary>More than three actions, or a label with a second line, go one under another instead of side by side.</summary>
        internal bool IsList => Actions.Count > 3 || Actions.Any(action => action.Label.Contains('\n'));
    }

    public readonly struct PlatformAlertResult
    {
        public readonly int ActionIndex;
        public PlatformAlertResult(int actionIndex) { ActionIndex = actionIndex; }
    }

    public static class PlatformAlert
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RiseOnPlatformKit_ShowAlert(string title, string message, string[] labels, int[] styles, int[] enabled, int count, int requestId);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RiseOnPlatformKit_DismissAlert(int requestId);
#endif
        static readonly Dictionary<int, Action<PlatformAlertResult>> pending = new Dictionary<int, Action<PlatformAlertResult>>();
        static readonly object pendingGate = new object();
        static int nextRequestId;
        static GameObject editorHost;
        static readonly Dictionary<int, VisualElement> editorViews = new Dictionary<int, VisualElement>();
        public static bool IsNativeBacked => Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            if (editorHost != null) { UnityEngine.Object.Destroy(editorHost); editorHost = null; }
            editorViews.Clear();
            lock (pendingGate) { pending.Clear(); nextRequestId = 0; }
        }

        /// <summary>
        /// Shows the alert at once and returns the chosen action. It opens on top of any popup already on the screen.
        /// Canceling the token closes the alert. While the app has no screen to show it on, it waits for one.
        /// </summary>
        public static async UniTask<int> ShowAsync(PlatformAlertRequest request, CancellationToken token = default)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var ready = new UniTaskCompletionSource<int>();
                var id = Show(request, result => ready.TrySetResult(result.ActionIndex));
                int index;
                using (token.Register(() => { if (ready.TrySetCanceled(token)) Dismiss(id); })) index = await ready.Task;
                if (index >= 0) return index;
                await UniTask.Delay(250, DelayType.Realtime, cancellationToken: token);
            }
        }

        /// <summary>Closes an alert without a result.</summary>
        public static void Dismiss(int id)
        {
            lock (pendingGate) pending.Remove(id);
            if (editorViews.Remove(id, out var view)) view.RemoveFromHierarchy();
            if (Application.platform is RuntimePlatform.Android)
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.riseon.platformkit.PlatformKitBridge")) bridge.CallStatic("dismissAlert", activity, id);
            }
#if UNITY_IOS && !UNITY_EDITOR
            RiseOnPlatformKit_DismissAlert(id);
#endif
        }

        public static int Show(PlatformAlertRequest request, Action<PlatformAlertResult> completed = null)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (IsNativeBacked) EnsureBridge();
            int id;
            lock (pendingGate) { id = ++nextRequestId; if (completed != null) pending[id] = completed; }
            var labels = new string[request.Actions.Count];
            var styles = new int[labels.Length];
            var enabled = new int[labels.Length];
            for (var i = 0; i < labels.Length; i++) { labels[i] = request.Actions[i].Label; styles[i] = (int)request.Actions[i].Style; enabled[i] = request.Actions[i].Enabled ? 1 : 0; }
            if (Application.platform is RuntimePlatform.Android)
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.riseon.platformkit.PlatformKitBridge")) bridge.CallStatic("showAlert", activity, request.Title, request.Message, labels, styles, enabled, request.IsList, id);
            }
            else if (Application.platform is RuntimePlatform.IPhonePlayer)
            {
#if UNITY_IOS && !UNITY_EDITOR
                RiseOnPlatformKit_ShowAlert(request.Title, request.Message, labels, styles, enabled, labels.Length, id);
#else
                Complete(id, -1);
#endif
            }
            else
            {
                var view = BuildEditorView(request, index =>
                {
                    if (editorViews.Remove(id, out var shown)) shown.RemoveFromHierarchy();
                    Complete(id, index);
                });
                editorViews[id] = view;
                EnsureEditorHost().GetComponent<UIDocument>().rootVisualElement.Add(view);
            }
            return id;
        }

        static GameObject EnsureEditorHost()
        {
            if (editorHost != null) return editorHost;
            editorHost = PlatformKitSettings.CustomSheetView != null ? UnityEngine.Object.Instantiate(PlatformKitSettings.CustomSheetView) : new GameObject("RiseOnPlatformKitEditorHost");
            editorHost.name = "RiseOnPlatformKitEditorHost";
            if (!editorHost.TryGetComponent<UIDocument>(out var document)) document = editorHost.AddComponent<UIDocument>();
            document.visualTreeAsset = null;
            var panel = document.panelSettings != null
                ? UnityEngine.Object.Instantiate(document.panelSettings)
                : ScriptableObject.CreateInstance<PanelSettings>();
            editorHost.AddComponent<PlatformKitPanelOwner>().Panel = panel;
            panel.sortingOrder = PlatformKitSettings.SortingOrder;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(402, 874);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0;
            if (panel.themeStyleSheet == null)
            {
                panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("PlatformKitTheme");
                if (panel.themeStyleSheet == null) throw new InvalidOperationException("PlatformKit theme is missing.");
            }
            document.panelSettings = panel;
            UnityEngine.Object.DontDestroyOnLoad(editorHost);
            return editorHost;
        }

        static void EnsureBridge()
        {
            if (GameObject.Find("RiseOnPlatformKitBridge") != null) return;
            var host = new GameObject("RiseOnPlatformKitBridge"); host.AddComponent<RiseOnPlatformKitBridge>(); UnityEngine.Object.DontDestroyOnLoad(host);
        }

        internal static void Complete(int requestId, int actionIndex)
        {
            Action<PlatformAlertResult> callback;
            lock (pendingGate) { if (!pending.TryGetValue(requestId, out callback)) return; pending.Remove(requestId); }
            callback?.Invoke(new PlatformAlertResult(actionIndex));
        }
        internal static int PendingCount { get { lock (pendingGate) return pending.Count; } }

        public static VisualElement BuildEditorView(PlatformAlertRequest request, Action<int> selected = null)
        {
            var view = BuildEditorView(request, selected, PlatformKitSettings.ResolveTheme(), PlatformKitSettings.ResolveStyle());
            PlatformKitView.FollowAppearance(view, (theme, style) => ApplyAlertAppearance(view, theme, style));
            return view;
        }
        internal static VisualElement BuildEditorView(PlatformAlertRequest request, Action<int> selected, PlatformTheme theme, PlatformStyle style)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var resolvedStyle = PlatformKitSettings.ResolveStyle(style);
            var root = new VisualElement { name = "platform-alert" }; root.AddToClassList("platform-alert"); root.EnableInClassList("platform-alert--android", resolvedStyle is PlatformStyle.Android); root.EnableInClassList("platform-alert--ios", resolvedStyle is PlatformStyle.Ios);
            root.style.position = Position.Absolute; root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0; root.style.flexGrow = 1; root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            var scrim = new VisualElement { name = "scrim", pickingMode = PickingMode.Ignore }; scrim.style.position = Position.Absolute; scrim.style.left = 0; scrim.style.right = 0; scrim.style.top = 0; scrim.style.bottom = 0; scrim.style.backgroundColor = new Color(0, 0, 0, resolvedStyle is PlatformStyle.Android ? 0.6f : theme is PlatformTheme.Dark ? 0.4784f : 0.2f); root.Add(scrim);
            var surface = new VisualElement { name = "surface" }; surface.style.width = resolvedStyle is PlatformStyle.Android ? Length.Percent(87.04f) : 320f; surface.style.maxWidth = Length.Percent(100); surface.style.flexShrink = 0; surface.style.paddingLeft = 15; surface.style.paddingRight = 15; surface.style.paddingTop = 24; surface.style.paddingBottom = 16; PlatformMaterial.Apply(surface, theme, resolvedStyle);
            var title = new Label(request.Title) { name = "title" }; title.style.fontSize = resolvedStyle is PlatformStyle.Android ? 20 : 17; title.style.unityFontStyleAndWeight = FontStyle.Bold; title.style.marginLeft = resolvedStyle is PlatformStyle.Android ? 8 : 14; title.style.marginRight = resolvedStyle is PlatformStyle.Android ? 8 : 14; title.style.whiteSpace = WhiteSpace.Normal;
            var message = new Label(request.Message) { name = "message" }; message.style.fontSize = resolvedStyle is PlatformStyle.Android ? 16 : 15; message.style.whiteSpace = WhiteSpace.Normal; message.style.marginLeft = resolvedStyle is PlatformStyle.Android ? 8 : 14; message.style.marginRight = resolvedStyle is PlatformStyle.Android ? 8 : 14; surface.Add(title); surface.Add(message);
            var actions = new VisualElement { name = "actions" }; actions.style.flexDirection = !request.IsList && (resolvedStyle is PlatformStyle.Android || request.Actions.Count is 2) ? FlexDirection.Row : FlexDirection.Column; actions.style.justifyContent = resolvedStyle is PlatformStyle.Android ? Justify.FlexEnd : Justify.Center; actions.style.alignItems = Align.Stretch; actions.style.marginTop = 16; actions.AddToClassList("platform-alert__actions");
            foreach (var i in ActionOrder(request, resolvedStyle))
            {
                var index = i; var action = request.Actions[i]; var button = new Button(() => selected?.Invoke(index)) { text = action.Label }; button.name = "action-" + i; button.SetEnabled(action.Enabled); button.style.minHeight = resolvedStyle is PlatformStyle.Android ? 40 : 48; button.style.marginTop = resolvedStyle is PlatformStyle.Android ? 0 : 8; button.style.marginLeft = resolvedStyle is PlatformStyle.Android ? 8 : 0; button.style.marginRight = resolvedStyle is PlatformStyle.Android ? 8 : 0; button.style.fontSize = resolvedStyle is PlatformStyle.Android ? 14 : 17; button.style.paddingLeft = resolvedStyle is PlatformStyle.Android ? 12 : 0; button.style.paddingRight = resolvedStyle is PlatformStyle.Android ? 12 : 0; button.style.flexGrow = resolvedStyle is PlatformStyle.Ios && request.Actions.Count is 2 ? 1 : 0; button.style.flexBasis = resolvedStyle is PlatformStyle.Ios && request.Actions.Count is 2 ? 0 : StyleKeyword.Auto; button.style.borderTopLeftRadius = 24; button.style.borderTopRightRadius = 24; button.style.borderBottomLeftRadius = 24; button.style.borderBottomRightRadius = 24; if (action.Style is PlatformAlertActionStyle.Destructive) button.style.color = new StyleColor(new Color(0.8f, 0.05f, 0.05f)); actions.Add(button);
            }
            if (resolvedStyle is PlatformStyle.Ios && request.Actions.Count is 2) actions[0].style.marginRight = 8;
            surface.Add(actions);
            root.Add(surface);
            ApplyAlertAppearance(root, theme, resolvedStyle);
            PlatformKitView.AnimateOnAttach(root, surface, surface, scrim);
            return PlatformKitView.Customize(root);
        }
        internal static IReadOnlyList<int> ActionOrder(PlatformAlertRequest request, PlatformStyle style)
        {
            var ordered = new List<int>();
            if (request.IsList) return Enumerable.Range(0, request.Actions.Count).OrderBy(i => request.Actions[i].Style is PlatformAlertActionStyle.Cancel).ToArray();
            if (style is PlatformStyle.Ios)
            {
                if (request.Actions.Count is 2)
                    for (var i = 0; i < request.Actions.Count; i++)
                        if (request.Actions[i].Style is PlatformAlertActionStyle.Cancel) ordered.Add(i);
                for (var i = 0; i < request.Actions.Count; i++)
                    if (request.Actions[i].Style is not PlatformAlertActionStyle.Cancel) ordered.Add(i);
                if (request.Actions.Count is not 2)
                    for (var i = 0; i < request.Actions.Count; i++)
                        if (request.Actions[i].Style is PlatformAlertActionStyle.Cancel) ordered.Add(i);
                return ordered;
            }
            // Match the roles used by the Android bridge: neutral, negative, positive, from left to right.
            var roles = new int[request.Actions.Count];
            var used = new bool[3];
            for (var i = 0; i < roles.Length; i++)
            {
                var action = request.Actions[i];
                var role = action.Style is PlatformAlertActionStyle.Cancel && !used[1] ? 1
                    : action.Style is PlatformAlertActionStyle.Destructive && !used[0] ? 0
                    : !used[2] ? 2 : !used[0] ? 0 : 1;
                roles[i] = role;
                used[role] = true;
            }
            for (var role = 0; role < 3; role++)
                for (var i = 0; i < roles.Length; i++) if (roles[i] == role) ordered.Add(i);
            return ordered;
        }

        static void ApplyAlertAppearance(VisualElement view, PlatformTheme theme, PlatformStyle style)
        {
            view = view.name == "platform-alert" ? view : view.Q<VisualElement>("platform-alert");
            var surface = view.Q<VisualElement>("surface");
            view.EnableInClassList("platform-alert--dark", theme is PlatformTheme.Dark);
            PlatformMaterial.Apply(surface, theme, style);
            view.Q<VisualElement>("scrim").style.backgroundColor = new Color(0, 0, 0,
                style is PlatformStyle.Android ? 0.6f : theme is PlatformTheme.Dark ? 0.4784f : 0.2f);
        }
    }

    public sealed class PlatformSheet
    {
        sealed class Page
        {
            internal readonly string Name;
            internal VisualElement Content;

            internal Page(string name, VisualElement content)
            {
                Name = name;
                Content = content ?? new Label(name);
            }
        }

        readonly Stack<Page> pages = new Stack<Page>();
        VisualElement contentHost;
        VisualElement view;
        Label pageTitle;

        static string backText, closeText;
        /// <summary>The toolbar labels. Assign the game's language before building a view; null goes back to the settings page.</summary>
        public static string BackText { get => backText ?? PlatformKitSettings.Text.back; set => backText = value; }
        public static string CloseText { get => closeText ?? PlatformKitSettings.Text.close; set => closeText = value; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetText() => backText = closeText = null;

        public PlatformSheetResult Result { get; private set; }
        public string CurrentPage => pages.Peek().Name;
        public event Action<PlatformSheetResult> Completed;

        public PlatformSheet(string initialPage = "")
        {
            pages.Push(new Page(initialPage ?? string.Empty, null));
        }

        public void Push(string page) { Push(page, null); }

        public void Push(string page, VisualElement content)
        {
            if (Result is not PlatformSheetResult.None) throw new InvalidOperationException("The sheet is closed.");
            if (string.IsNullOrEmpty(page)) throw new ArgumentException("Page is required.", nameof(page));
            pages.Push(new Page(page, content));
            RenderPage();
        }

        public bool Back()
        {
            if (Result is not PlatformSheetResult.None) return false;
            if (pages.Count == 1)
            {
                Close(PlatformSheetResult.Back);
                return false;
            }
            pages.Pop();
            RenderPage();
            return true;
        }

        public void Close(PlatformSheetResult result = PlatformSheetResult.Closed)
        {
            if (result is PlatformSheetResult.None) throw new ArgumentException("A terminal result is required.", nameof(result));
            if (Result is not PlatformSheetResult.None) return;
            Result = result;
            view?.RemoveFromHierarchy();
            Completed?.Invoke(result);
        }

        public void Complete() { Close(PlatformSheetResult.Completed); }

        void RenderPage()
        {
            if (pageTitle != null) pageTitle.text = CurrentPage;
            if (contentHost == null) return;
            contentHost.Clear();
            contentHost.Add(pages.Peek().Content);
        }

        public VisualElement BuildView(VisualElement content, Action close = null)
        {
            var view = BuildView(content, close, PlatformKitSettings.ResolveTheme(), PlatformKitSettings.ResolveStyle());
            PlatformKitView.FollowAppearance(view, (theme, style) => PlatformMaterial.Apply(view.Q<VisualElement>("platform-sheet") ?? view, theme, style));
            return view;
        }
        internal VisualElement BuildView(VisualElement content, Action close, PlatformTheme theme, PlatformStyle style)
        {
            if (Result is not PlatformSheetResult.None) throw new InvalidOperationException("The sheet is closed.");
            var root = new VisualElement { name = "platform-sheet" }; root.AddToClassList("platform-sheet"); root.style.flexGrow = 1; PlatformMaterial.Apply(root, theme, style); var toolbar = new VisualElement { name = "toolbar" }; toolbar.AddToClassList("platform-sheet__toolbar"); var back = new Button(() => Back()) { text = BackText }; var closeButton = new Button(() => { Close(); close?.Invoke(); }) { text = CloseText }; pageTitle = new Label(CurrentPage) { name = "page" }; toolbar.Add(back); toolbar.Add(pageTitle); toolbar.Add(closeButton); root.Add(toolbar); contentHost = new VisualElement { name = "content" }; if (content != null) pages.Peek().Content = content; RenderPage(); root.Add(contentHost); PlatformKitView.AnimateOnAttach(root, root, root, null); view = PlatformKitView.Customize(root); return view;
        }
    }

    public readonly struct PlatformBannerData
    {
        public readonly string Title; public readonly string Subtitle; public readonly Texture2D Icon;
        public PlatformBannerData(string title, string subtitle = null, Texture2D icon = null) { Title = title ?? string.Empty; Subtitle = subtitle ?? string.Empty; Icon = icon; }
    }
    public static class PlatformBanner
    {
        public static VisualElement Build(PlatformBannerData data)
        {
            var view = Build(data, PlatformKitSettings.ResolveTheme(), PlatformKitSettings.ResolveStyle());
            PlatformKitView.FollowAppearance(view, (theme, style) => PlatformMaterial.Apply(view.Q<VisualElement>("platform-banner") ?? view, theme, style));
            return view;
        }
        internal static VisualElement Build(PlatformBannerData data, PlatformTheme theme, PlatformStyle style)
        {
            var root = new VisualElement { name = "platform-banner" }; root.AddToClassList("platform-banner"); var safe = new VisualElement { name = "safe-area" }; safe.style.flexDirection = FlexDirection.Row; safe.style.alignItems = Align.Center; safe.style.minHeight = 56; root.Add(safe); var icon = new Image { name = "icon", scaleMode = ScaleMode.ScaleToFit }; icon.style.width = 40; icon.style.height = 40; icon.style.marginRight = 12; if (data.Icon != null) icon.image = data.Icon; safe.Add(icon); var text = new VisualElement { name = "text" }; var title = new Label(data.Title) { name = "title" }; title.AddToClassList("platform-banner__title"); text.Add(title); if (!string.IsNullOrEmpty(data.Subtitle)) text.Add(new Label(data.Subtitle) { name = "subtitle" }); safe.Add(text); root.Add(safe); root.style.position = Position.Absolute;
            root.RegisterCallback<GeometryChangedEvent>(_ => UpdateSafeArea(root));
            root.schedule.Execute(() => UpdateSafeArea(root)).Every(100);
            PlatformMaterial.Apply(root, theme, style);
            PlatformKitView.AnimateOnAttach(root, root, root, null);
            return PlatformKitView.Customize(root);
        }
        static void UpdateSafeArea(VisualElement root)
        {
            if (root.panel == null || root.parent == null) return;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var safe = PlatformKitView.SafeAreaInPanel(Screen.safeArea, new Vector2Int(Screen.width, Screen.height), root.panel.visualTree.worldBound);
            var topLeft = safe.position;
            var topRight = new Vector2(safe.xMax, safe.yMin);
            var parent = root.parent;
            var localLeft = parent.WorldToLocal(topLeft);
            var localRight = parent.WorldToLocal(topRight);
            root.style.top = localLeft.y;
            root.style.left = localLeft.x;
            root.style.width = Mathf.Max(0, localRight.x - localLeft.x);
        }
    }

    public sealed class PlatformListSheet
    {
        System.Collections.ObjectModel.ReadOnlyCollection<string> rows = new List<string>().AsReadOnly();
        Label stateLabel;
        ListView listView;
        Button allButton;
        Button friendsButton;

        static string scopeText, allText, friendsText, loadingText, emptyText, errorText;
        /// <summary>What players read on the list sheet. Assign the game's language before building a view; null goes back to the settings page.</summary>
        public static string ScopeText { get => scopeText ?? PlatformKitSettings.Text.scope; set => scopeText = value; }
        public static string AllText { get => allText ?? PlatformKitSettings.Text.all; set => allText = value; }
        public static string FriendsText { get => friendsText ?? PlatformKitSettings.Text.friends; set => friendsText = value; }
        public static string LoadingText { get => loadingText ?? PlatformKitSettings.Text.loading; set => loadingText = value; }
        public static string EmptyText { get => emptyText ?? PlatformKitSettings.Text.empty; set => emptyText = value; }
        public static string ErrorText { get => errorText ?? PlatformKitSettings.Text.error; set => errorText = value; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetText() => scopeText = allText = friendsText = loadingText = emptyText = errorText = null;

        public PlatformListState State { get; private set; } = PlatformListState.Empty;
        public PlatformListScope Scope { get; private set; } = PlatformListScope.All;
        public int SelectedIndex { get; private set; } = -1;
        public int SelfIndex { get; private set; } = -1;
        public IReadOnlyList<string> Rows => rows;
        public event Action<PlatformListScope> ScopeChanged;

        public void SetLoading() { SetState(PlatformListState.Loading, new List<string>().AsReadOnly(), -1); }
        public void SetError() { SetState(PlatformListState.Error, new List<string>().AsReadOnly(), -1); }

        public void SetRows(IEnumerable<string> values, int selfIndex = -1)
        {
            var snapshot = (values == null ? new List<string>() : new List<string>(values)).AsReadOnly();
            SetState(snapshot.Count == 0 ? PlatformListState.Empty : PlatformListState.Ready, snapshot, selfIndex);
        }

        void SetState(PlatformListState state, System.Collections.ObjectModel.ReadOnlyCollection<string> snapshot, int selfIndex)
        {
            rows = snapshot;
            State = state;
            SelfIndex = selfIndex >= 0 && selfIndex < rows.Count ? selfIndex : -1;
            SelectedIndex = -1;
            RefreshView();
        }

        public void Select(int index)
        {
            if (index < 0 || index >= rows.Count) throw new ArgumentOutOfRangeException(nameof(index));
            SetSelection(index);
        }

        void SetSelection(int index)
        {
            SelectedIndex = index;
            listView?.SetSelectionWithoutNotify(index < 0 ? Array.Empty<int>() : new[] { index });
        }

        public void SetScope(PlatformListScope scope)
        {
            if (Scope == scope) return;
            Scope = scope;
            RefreshView();
            ScopeChanged?.Invoke(scope);
        }

        public ListView BuildListView()
        {
            listView = new ListView(rows, 44, () => new VisualElement(), (element, index) =>
            {
                element.Clear();
                element.Add(new Label(rows[index]));
                element.EnableInClassList("platform-list-sheet__self", index == SelfIndex);
                element.style.backgroundColor = index == SelfIndex ? new Color(75f / 255, 93f / 255, 139f / 255, 0.16f) : Color.clear;
            }) { selectionType = SelectionType.Single };
            listView.selectedIndicesChanged += selected =>
            {
                using var indices = selected.GetEnumerator();
                SetSelection(indices.MoveNext() ? indices.Current : -1);
            };
            RefreshView();
            return listView;
        }

        void RefreshView()
        {
            if (stateLabel != null)
            {
                stateLabel.text = State switch { PlatformListState.Loading => LoadingText, PlatformListState.Empty => EmptyText, PlatformListState.Error => ErrorText, _ => "" };
                stateLabel.style.display = State is PlatformListState.Ready ? DisplayStyle.None : DisplayStyle.Flex;
            }
            allButton?.EnableInClassList("platform-list-sheet__active-scope", Scope is PlatformListScope.All);
            friendsButton?.EnableInClassList("platform-list-sheet__active-scope", Scope is PlatformListScope.Friends);
            if (listView == null) return;
            listView.itemsSource = rows;
            SetSelection(SelectedIndex);
            listView.RefreshItems();
            listView.SetEnabled(State is PlatformListState.Ready);
        }

        public VisualElement BuildView()
        {
            var view = BuildView(PlatformKitSettings.ResolveTheme(), PlatformKitSettings.ResolveStyle());
            PlatformKitView.FollowAppearance(view, (theme, style) => PlatformMaterial.Apply(view.Q<VisualElement>("platform-list-sheet") ?? view, theme, style));
            return view;
        }
        internal VisualElement BuildView(PlatformTheme theme, PlatformStyle style)
        {
            var root = new VisualElement { name = "platform-list-sheet" }; root.AddToClassList("platform-list-sheet"); PlatformMaterial.Apply(root, theme, style); var toolbar = new VisualElement { name = "toolbar" }; toolbar.AddToClassList("platform-list-sheet__toolbar"); toolbar.Add(new Label(ScopeText)); allButton = new Button(() => SetScope(PlatformListScope.All)) { text = AllText, name = "scope-all" }; friendsButton = new Button(() => SetScope(PlatformListScope.Friends)) { text = FriendsText, name = "scope-friends" }; toolbar.Add(allButton); toolbar.Add(friendsButton); root.Add(toolbar); stateLabel = new Label { name = "state" }; root.Add(stateLabel); root.Add(BuildListView()); RefreshView(); PlatformKitView.AnimateOnAttach(root, root, root, null); return PlatformKitView.Customize(root);
        }
    }

    public static class PlatformMaterial
    {
        public static void Apply(VisualElement element) => Apply(element, PlatformKitSettings.ResolveTheme(), PlatformKitSettings.ResolveStyle());
        internal static void Apply(VisualElement element, PlatformTheme theme, PlatformStyle style)
        {
            if (element == null) throw new ArgumentNullException(nameof(element)); var surface = theme is PlatformTheme.Dark ? new Color(0.12f, 0.12f, 0.13f, 1f) : new Color(0.97f, 0.97f, 0.98f, 1f); var rim = theme is PlatformTheme.Dark ? new Color(1f, 1f, 1f, 0.16f) : new Color(0f, 0f, 0f, 0.12f); var shadow = theme is PlatformTheme.Dark ? new Color(0f, 0f, 0f, 0.42f) : new Color(0f, 0f, 0f, 0.18f); var tint = style is PlatformStyle.Android ? new Color(0.2f, 0.3f, 0.5f, 0.04f) : new Color(0.5f, 0.5f, 0.6f, 0.03f); element.style.overflow = Overflow.Visible; element.style.backgroundColor = surface; element.style.borderBottomWidth = 1; element.style.borderTopWidth = 1; element.style.borderLeftWidth = 1; element.style.borderRightWidth = 1; element.style.borderBottomColor = rim; element.style.borderTopColor = rim; element.style.borderLeftColor = rim; element.style.borderRightColor = rim; var radius = style is PlatformStyle.Ios ? 34 : 28; element.style.borderBottomLeftRadius = radius; element.style.borderBottomRightRadius = radius; element.style.borderTopLeftRadius = radius; element.style.borderTopRightRadius = radius;
            element.EnableInClassList("platform-surface--dark", theme is PlatformTheme.Dark);
            var shadowElement = element.Q<PlatformKitShadow>("approximate-shadow");
            if (shadowElement == null) { shadowElement = new PlatformKitShadow(); element.Add(shadowElement); }
            shadowElement.Color = shadow;
            shadowElement.Radius = radius;
            shadowElement.MarkDirtyRepaint();
            var tintElement = element.Q<VisualElement>("approximate-tint");
            if (tintElement == null)
            {
                tintElement = new VisualElement { name = "approximate-tint", pickingMode = PickingMode.Ignore };
                tintElement.style.position = Position.Absolute;
                tintElement.style.left = 0;
                tintElement.style.right = 0;
                tintElement.style.top = 0;
                tintElement.style.bottom = 0;
                element.Add(tintElement);
            }
            tintElement.style.backgroundColor = tint;
            tintElement.style.borderTopLeftRadius = radius;
            tintElement.style.borderTopRightRadius = radius;
            tintElement.style.borderBottomLeftRadius = radius;
            tintElement.style.borderBottomRightRadius = radius;
            tintElement.SendToBack();
            shadowElement.SendToBack();
            element.style.color = theme is PlatformTheme.Dark ? Color.white : new Color(48f / 255, 50f / 255, 58f / 255);

        }
    }

    public static class PlatformMotion
    {
        static readonly ConditionalWeakTable<VisualElement, PlatformMotionHandle> running = new ConditionalWeakTable<VisualElement, PlatformMotionHandle>();
        public static PlatformMotionHandle Start(VisualElement transform, VisualElement opacity, VisualElement scrim, Action completed = null) => Start(transform, opacity, scrim, (bool?)null, completed);
        internal static PlatformMotionHandle Start(VisualElement transform, VisualElement opacity, VisualElement scrim, bool reducedMotion, Action completed = null) => Start(transform, opacity, scrim, (bool?)reducedMotion, completed);
        static PlatformMotionHandle Start(VisualElement transform, VisualElement opacity, VisualElement scrim, bool? reducedMotion, Action completed)
        {
            var host = opacity ?? transform ?? scrim;
            if (host != null && running.TryGetValue(host, out var previous)) previous.Cancel();
            var handle = new PlatformMotionHandle(transform, opacity, scrim, reducedMotion ?? PlatformKitSettings.ReducedMotion, completed);
            if (host != null) { running.Remove(host); running.Add(host, handle); }
            handle.Start();
            return handle;
        }
        internal static void Release(VisualElement host, PlatformMotionHandle handle)
        {
            if (host != null && running.TryGetValue(host, out var current) && current == handle) running.Remove(host);
        }
        public static void Complete(VisualElement element, Action completed = null) => Start(null, element, null, completed);
        internal static void ApplyTracks(VisualElement transform, VisualElement opacity, VisualElement scrim, float progress, bool reducedMotion)
        {
            var p = reducedMotion ? 1f : Mathf.Clamp01(progress);
            var scaleProgress = Mathf.SmoothStep(0, 1, Mathf.Clamp01(p * 1.5f));
            var scale = 1f + 0.084375f * (1f - scaleProgress);
            if (transform != null) transform.style.scale = new Scale(new Vector3(scale, scale, 1));
            if (opacity != null) opacity.style.opacity = Mathf.Clamp01(p * 1.5f);
            if (scrim != null) scrim.style.opacity = 1f - Mathf.Pow(1f - p, 3);
        }
    }
    public sealed class PlatformMotionHandle : IDisposable
    {
        readonly VisualElement transform, opacity, scrim; readonly bool reducedMotion; readonly Action completed; IVisualElementScheduledItem scheduled; bool finished;
        internal PlatformMotionHandle(VisualElement transform, VisualElement opacity, VisualElement scrim, bool reducedMotion, Action completed) { this.transform = transform; this.opacity = opacity; this.scrim = scrim; this.reducedMotion = reducedMotion; this.completed = completed; }
        internal void Start() { if (reducedMotion) { PlatformMotion.ApplyTracks(transform, opacity, scrim, 1f, true); Finish(); return; } PlatformMotion.ApplyTracks(transform, opacity, scrim, 0f, false); var host = opacity ?? transform ?? scrim; if (host == null) { Finish(); return; } host.RegisterCallback<DetachFromPanelEvent>(OnDetached); var start = Time.realtimeSinceStartup; scheduled = host.schedule.Execute(() => { var p = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.3f); PlatformMotion.ApplyTracks(transform, opacity, scrim, p, false); if (p >= 1f) Finish(); }).Every(16); }
        void Finish() { if (finished) return; finished = true; Release(); PlatformMotion.ApplyTracks(transform, opacity, scrim, 1f, true); completed?.Invoke(); }
        void Release()
        {
            scheduled?.Pause();
            var host = opacity ?? transform ?? scrim;
            host?.UnregisterCallback<DetachFromPanelEvent>(OnDetached);
            PlatformMotion.Release(host, this);
        }
        void OnDetached(DetachFromPanelEvent _) { Cancel(); }
        public void Cancel() { if (finished) return; finished = true; Release(); }
        public void Dispose() => Cancel();
    }
    public static class PlatformFeedback
    {
        public static void Play(PlatformFeedbackCue cue, PlatformFeedbackOwnership ownership = PlatformFeedbackOwnership.PackOwned)
        {
            if (!Enum.IsDefined(typeof(PlatformFeedbackCue), cue)) throw new ArgumentException($"Undefined cue {cue}.", nameof(cue));
            if (ownership is PlatformFeedbackOwnership.NativeOwned) return; if (Application.isEditor) { Debug.Log("PlatformFeedback editor cue: " + cue); return; }
            if (Application.platform is RuntimePlatform.Android) { using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity")) using (var bridge = new AndroidJavaClass("com.riseon.platformkit.PlatformKitBridge")) bridge.CallStatic("feedback", activity, (int)cue); }
            else if (Application.platform is RuntimePlatform.IPhonePlayer)
            {
#if UNITY_IOS && !UNITY_EDITOR
                RiseOnPlatformKit_Feedback((int)cue);
#endif
            }
        }
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RiseOnPlatformKit_Feedback(int cue);
#endif
    }
    [Preserve]
    internal sealed class RiseOnPlatformKitBridge : MonoBehaviour
    {
        [Preserve]
        public void OnResult(string value) { var split = value.IndexOf(':'); if (split <= 0) return; if (int.TryParse(value.Substring(0, split), out var id) && int.TryParse(value.Substring(split + 1), out var index)) PlatformAlert.Complete(id, index); }
    }
}