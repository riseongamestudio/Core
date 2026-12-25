using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using PackageEvents = UnityEditor.PackageManager.Events;

namespace RiseOn.Core.Editor {
    /// <summary>The actual Project/RiseOn parent. No owner callback, discovery or hash runs in OnGUI.</summary>
    internal sealed class RootSettingsOverviewProvider : SettingsProvider {
        internal const string Page = "Project/RiseOn";
        RootOverviewSession session;
        RootCatalogSession catalog;
        RootDeferredCommands commands;
        readonly SectionRows owners = new SectionRows(), issues = new SectionRows(), actions = new SectionRows(), sorting = new SectionRows(), updateRows = new SectionRows();
        RootCatalogSnapshot updatesOf;
        List<PackageUpdate> updates = new List<PackageUpdate>();
        readonly Dictionary<string, bool> sortingFolds = new Dictionary<string, bool>(StringComparer.Ordinal);
        readonly SectionRows catalogRows = new SectionRows();
        readonly Dictionary<string, SectionRows> catalogVersionRows = new Dictionary<string, SectionRows>(StringComparer.Ordinal);
        readonly Dictionary<string, SectionRows> catalogDependencyRows = new Dictionary<string, SectionRows>(StringComparer.Ordinal);
        readonly Dictionary<string, bool> catalogFolds = new Dictionary<string, bool>(StringComparer.Ordinal);
        readonly Dictionary<string, string> catalogSelections = new Dictionary<string, string>(StringComparer.Ordinal);

        RootSettingsOverviewProvider() : base(Page, SettingsScope.Project) {
            label = "RiseOn";
            activateHandler = (_, root) => Activate();
            deactivateHandler = Deactivate;
            guiHandler = _ => Draw();
            keywords = new[] { "RiseOn", "packages", "dependencies", "issues", "sorting", "overview", "updates", "outdated" };
        }
        [SettingsProvider] static SettingsProvider Create() => new RootSettingsOverviewProvider();
        [MenuItem("RiseOn/Settings overview", false, 0)] static void Open() => SettingsService.OpenProjectSettings(Page);

        void Activate() {
            Deactivate();
            commands = new RootDeferredCommands(run => EditorApplication.delayCall += run.Invoke, run => EditorApplication.delayCall -= run.Invoke);
            commands.Changed += Changed;
            session = new RootOverviewSession(RootOverviewRegistry.Store, run => EditorApplication.delayCall += run.Invoke, run => EditorApplication.delayCall -= run.Invoke, RootPackageOverviewCache.Read);
            catalog = new RootCatalogSession(run => EditorApplication.delayCall += run.Invoke, run => EditorApplication.delayCall -= run.Invoke,
                RootCatalogInstalledReader.Read, new RootRiseOnRegistrySource(), new RootUnityPackageOperationRouter(
                    () => catalog.Snapshot, System.IO.Path.GetFullPath("Packages/manifest.json")));
            session.Changed += Changed;
            catalog.Changed += CatalogChanged;
            EditorApplication.projectChanged += ProjectChanged;
            Undo.undoRedoPerformed += UndoRedone;
            PackageEvents.registeredPackages += PackagesChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Deactivate;
            session.Activate();
            catalog.Activate();
        }
        void Deactivate() {
            EditorApplication.projectChanged -= ProjectChanged; Undo.undoRedoPerformed -= UndoRedone;
            PackageEvents.registeredPackages -= PackagesChanged; AssemblyReloadEvents.beforeAssemblyReload -= Deactivate;
            commands?.Dispose(); commands = null;
            session?.Dispose(); session = null;
            catalog?.Dispose(); catalog = null;
            catalogVersionRows.Clear(); catalogDependencyRows.Clear();
        }
        void ProjectChanged() => session?.Invalidate();
        void UndoRedone() { PackageUpdateSettings.instance.SaveChanges(); session?.Invalidate(); }
        void PackagesChanged(PackageRegistrationEventArgs _) { session?.InvalidatePackages(); RootOverviewRegistry.Invalidate(); catalog?.InvalidateInstalled(); }
        void Changed() => UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        void CatalogChanged() => UnityEditorInternal.InternalEditorUtility.RepaintAllViews();

        void Draw() {
            using var page = SettingsPage.Begin();
            if (session == null) { HelpBoxUtility.Draw("Activate the RiseOn page to refresh its overview.", MessageType.Info); return; }
            var top = HelpBoxUtility.Draw("Installed packages and owner-provided settings. Build validation still runs in each pack.",
                MessageType.Info, (new GUIContent("Refresh", "Refresh owner diagnostics and installed package metadata."), true),
                (new GUIContent("Manage packages", "Open Unity Package Manager."), true));
            if (top == 0) commands.Post(() => { session.InvalidatePackages(); RootOverviewRegistry.Invalidate(); catalog.InvalidateInstalled(); });
            if (top == 1) Manage();
            if (session.Pending) HelpBoxUtility.Draw("Refreshing overview...", MessageType.Info);
            if (!string.IsNullOrWhiteSpace(session.Error)) HelpBoxUtility.Draw(session.Error, MessageType.Error);
            if (!string.IsNullOrWhiteSpace(commands.Error)) HelpBoxUtility.Draw(commands.Error, MessageType.Error);
            DrawUpdates(); DrawIssues(); DrawActions(); DrawOwners(); DrawSorting();
            DrawCatalog();
        }

        Section ListSection(string key, string title, int count, string tooltip = null) => count == 0
            ? new Section(title + " (0)", tooltip, padded: false)
            : Section.Foldout("RiseOn.Root." + key, title + " (" + count + ")", tooltip, open: true, padded: false);
        static Rect Line() => SectionRows.MarkFirstRow(EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight));
        static void Label(Rect row, GUIContent content, GUIStyle style) => GUI.Label(row, SettingsLabels.Fit(content, row.width, style == Section.CutLabel ? EditorStyles.label : style), style);
        static void Text(string title, string tooltip = null) => Label(Line(), new GUIContent(title, tooltip ?? title), Section.CutLabel);
        static Rect Tail(ref Rect row, float width) {
            var tail = new Rect(Mathf.Max(row.x, row.xMax - width), row.y, Mathf.Min(width, row.width), row.height);
            row.xMax = Mathf.Max(row.x, tail.xMin - 4); return tail;
        }
        static void Navigate(RootOverviewContribution owner, Object fieldAsset = null, string fieldPath = null) {
            SettingsService.OpenProjectSettings(owner.SettingsPath);
            if (fieldAsset && !string.IsNullOrWhiteSpace(fieldPath)) SettingsFocus.Request(fieldAsset, fieldPath);
        }
        void DrawUpdates() {
            if (!ReferenceEquals(updatesOf, catalog.Snapshot)) { updatesOf = catalog.Snapshot; updates = PackageUpdates.Find(updatesOf.Packages); }
            using var section = Section.Foldout("RiseOn.Root.Updates", "Updates (" + updates.Count + ")", "Installed RiseOn packages with a newer version in the registry.", open: true, padded: false, barValue: true);
            var all = new GUIContent("Update All", updates.Count == 0 ? "Every RiseOn package is on its newest version" : "Update " + string.Join(", ", updates.Select(update => update.Title)));
            var width = EditorStyles.miniButton.CalcSize(all).x; var bar = section.BarValue;
            if (PackageJobs.Button(new Rect(Mathf.Max(bar.x, bar.xMax - width), bar.y, Mathf.Min(width, Mathf.Max(0, bar.width)), bar.height), all, "RiseOn.Root/Update All", updates.Count > 0)) {
                PackageUpdates.Install(updates); GUIUtility.ExitGUI();
            }
            if (section.Open) updateRows.Draw(updates.Count + 1, i => {
                var settings = PackageUpdateSettings.instance; var row = Line();
                if (i == 0) {
                    var warn = EditorGUI.ToggleLeft(row, SettingsLabels.Fit(new GUIContent("Warn about old packages", "Lists them once each time the Editor opens, and logs a warning in every build. Saved in ProjectSettings for the whole team."), Mathf.Max(0, row.width - 18), EditorStyles.label), settings.Warn);
                    if (warn != settings.Warn) settings.SetWarn(warn);
                    return;
                }
                var update = updates[i - 1]; var skipped = settings.IsSkipped(update.Package, update.Latest);
                var skip = Tail(ref row, 62); var value = Tail(ref row, row.width * .55f);
                Label(row, new GUIContent(update.Title + (skipped ? " (skipped)" : ""), update.Package), Section.CutLabel);
                PackageRow.Draw(value, new PackageRow(update.Title, update.Installed, update.Latest, () => PackageUpdates.Install(new[] { update }), null, outdated: true));
                if (!GUI.Button(skip, skipped ? new GUIContent("Unskip", "Warn about this version again") : new GUIContent("Skip", "Do not warn until a version newer than " + update.Latest))) return;
                if (skipped) settings.Unskip(update.Package); else settings.Skip(new[] { (update.Package, update.Latest) });
            });
        }
        void DrawOwners() {
            var data = session.Snapshot.Owners;
            using var section = ListSection("Owners", "Settings pages", data.Count, "The settings page of every installed pack. Packages are listed separately below.");
            if (section.Open) owners.Draw(data.Count, i => {
                var owner = data[i].Owner; var row = Line(); var open = Tail(ref row, 54);
                Label(row, new GUIContent(owner.OwnerTitle, owner.Id + "\n" + owner.SettingsPath), Section.CutLabel);
                if (GUI.Button(open, "Open")) Navigate(owner);
            }, "No installed pack has a settings page.");
        }
        void DrawIssues() {
            var snapshot = session.Snapshot;
            // Coverage information stays outside the list itself.
            HelpBoxUtility.Draw(snapshot.IssueSummary, MessageType.Info);
            using var section = ListSection("Issues", "Actionable issues", snapshot.Issues.Count);
            if (!section.Open) return;
            issues.Draw(snapshot.Issues.Count, i => {
                var item = snapshot.Issues[i]; var issue = item.Issue; var row = Line(); var open = Tail(ref row, 54);
                Label(row, new GUIContent(item.Owner.OwnerTitle, item.Owner.Id), EditorStyles.boldLabel);
                if (GUI.Button(open, issue.FieldAsset ? "Edit" : "Open")) Navigate(item.Owner, issue.FieldAsset, issue.FieldPath);
                HelpBoxUtility.Draw(issue.Message, issue.Severity == RootOverviewSeverity.Error ? MessageType.Error : issue.Severity == RootOverviewSeverity.Warning ? MessageType.Warning : MessageType.Info);
                if (issue.Action != null) {
                    using var disabled = new EditorGUI.DisabledScope(session.Pending || !issue.Action.Enabled);
                    if (GUI.Button(Line(), new GUIContent(issue.Action.Title, issue.Action.DisabledReason))) session.RunIssueAction(item);
                }
            }, "No issues reported.");
        }
        void DrawActions() {
            var data = session.Snapshot.Actions;
            using var section = ListSection("Actions", "Common actions", data.Count);
            if (section.Open) actions.Draw(data.Count, i => {
                var item = data[i]; var row = Line(); var button = Tail(ref row, Mathf.Min(230, row.width * .58f));
                Label(row, new GUIContent(item.Owner.OwnerTitle, item.Owner.Id), Section.CutLabel);
                using var disabled = new EditorGUI.DisabledScope(session.Pending || !item.Action.Enabled);
                if (GUI.Button(button, new GUIContent(item.Action.Title, item.Action.DisabledReason))) session.RunAction(item);
            }, "No common actions have been contributed.");
        }
        static void Manage(string name = null) => UnityEditor.PackageManager.UI.Window.Open(name);

        void DrawCatalog() {
            if (catalog == null) return;
            // Search, view options and discovery status are outside the item group.
            var controls = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            var installedWidth = Mathf.Min(116, controls.width * .45f);
            var search = new Rect(controls.x, controls.y, Mathf.Max(0, controls.width - installedWidth - 4), controls.height);
            var installed = new Rect(search.xMax + 4, controls.y, installedWidth, controls.height);
            var nextFilter = EditorGUI.TextField(search, catalog.Filter, EditorStyles.toolbarSearchField);
            var nextInstalled = EditorGUI.ToggleLeft(installed, "Installed only", catalog.InstalledOnly);
            if (!string.Equals(nextFilter, catalog.Filter, StringComparison.Ordinal) || nextInstalled != catalog.InstalledOnly) catalog.SetFilter(nextFilter, nextInstalled);
            var buttons = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            var width = Mathf.Min(110, Mathf.Max(0, (buttons.width - 4) / 2));
            using (new EditorGUI.DisabledScope(catalog.Pending || commands.Pending)) if (GUI.Button(new Rect(buttons.x, buttons.y, width, buttons.height), "Refresh catalog")) commands.Post(catalog.Refresh);
            using (new EditorGUI.DisabledScope(!catalog.DiscoveryPending || commands.Pending)) if (GUI.Button(new Rect(buttons.x + width + 4, buttons.y, width, buttons.height), "Cancel discovery")) commands.Post(catalog.Cancel);
            if (catalog.DiscoveryPending) HelpBoxUtility.Draw("Loading available RiseOn packages...", MessageType.Info);
            if (catalog.Operations.Pending) HelpBoxUtility.Draw("Package Manager operation is running. Discovery can be cancelled; the package change will continue.", MessageType.Info);
            if (!string.IsNullOrWhiteSpace(catalog.Error)) HelpBoxUtility.Draw(catalog.Error, MessageType.Error);
            if (!string.IsNullOrWhiteSpace(catalog.Operations.Error)) HelpBoxUtility.Draw(catalog.Operations.Error, MessageType.Error);
            Text(catalog.Visible.Count + " shown / " + catalog.Snapshot.Packages.Count + " packages", "The shown count follows search and Installed only.");
            if (!string.IsNullOrWhiteSpace(catalog.Snapshot.CoverageNote)) HelpBoxUtility.Draw(catalog.Snapshot.CoverageNote, MessageType.Info);
            var rows = catalog.Visible;
            using var section = ListSection("Catalog", "Packages", rows.Count, "Installed packages and available RiseOn versions.");
            if (section.Open) catalogRows.Draw(rows.Count, i => DrawCatalogRow(rows[i]), "No packages match this view.");
        }
        void DrawCatalogRow(RootCatalogPackage package) {
            var row = Line(); var action = Tail(ref row, 72);
            var state = package.State == RootCatalogPackageState.UpdateAvailable ? "Update available" : package.State == RootCatalogPackageState.Available ? "Available" : "Installed";
            catalogFolds.TryGetValue(package.Name, out var expanded);
            var installed = string.IsNullOrWhiteSpace(package.InstalledVersion) ? "not installed" : package.InstalledVersion + (string.IsNullOrWhiteSpace(package.InstalledSource) ? "" : " (" + package.InstalledSource + ")");
            var rowTitle = package.DisplayName + "  [" + state + "]";
            var hasDetails = package.Versions.Count != 0 || !string.IsNullOrWhiteSpace(package.InstalledVersion);
            if (hasDetails) catalogFolds[package.Name] = expanded = EditorGUI.Foldout(row, expanded, SettingsLabels.Fit(new GUIContent(rowTitle, package.Name + "\n" + package.RegistryUrl), Mathf.Max(0, row.width - Section.Indent)), true);
            else Label(row, new GUIContent(rowTitle, package.Name + "\n" + package.RegistryUrl), Section.CutLabel);
            var isRiseOn = package.Name.StartsWith("com.riseon.", StringComparison.Ordinal);
            var registry = string.IsNullOrWhiteSpace(package.InstalledVersion) || string.Equals(package.InstalledSource, "Registry", StringComparison.OrdinalIgnoreCase);
            catalogSelections.TryGetValue(package.Name, out var pick);
            var target = RootPackagePresentation.SelectedVersion(package, pick);
            var canChange = isRiseOn && registry && target != null && !string.Equals(target.Version, package.InstalledVersion, StringComparison.Ordinal);
            var operation = string.IsNullOrWhiteSpace(package.InstalledVersion) ? RootCatalogOperationKind.Install : RootCatalogOperationKind.Update;
            using (new EditorGUI.DisabledScope(canChange && (catalog.Pending || commands.Pending || !target.DependenciesKnown)))
                if (GUI.Button(action, new GUIContent(canChange ? (operation == RootCatalogOperationKind.Install ? "Install" : "Apply") : "Manage",
                    canChange ? (target.DependenciesKnown ? "Change " + package.Name + " to " + target.Version : "Refresh the catalog to load package dependencies.") : "Open this package in Unity Package Manager."))) {
                    if (canChange) {
                        var request = new RootCatalogOperationRequest(operation, package.Name, target.Version, package.InstalledVersion, package.DependencyContext(target.Version));
                        commands.Post(() => catalog.Enqueue(request));
                    }
                    else Manage(package.Name);
                }
            Text(package.Name + "  ·  " + installed, package.Name + "\n" + package.RegistryUrl);
            if (!hasDetails || !expanded) return;
            if (!string.IsNullOrWhiteSpace(package.InstalledVersion)) {
                var operations = Line(); var remove = Tail(ref operations, 72);
                Label(operations, new GUIContent("Installed " + package.InstalledVersion + " - " + package.InstalledSource, package.Name), Section.CutLabel);
                using (new EditorGUI.DisabledScope(catalog.Pending || commands.Pending || !isRiseOn))
                    if (GUI.Button(remove, "Remove")) {
                        var request = new RootCatalogOperationRequest(RootCatalogOperationKind.Remove, package.Name, null, package.InstalledVersion, package.InstalledDependencies);
                        commands.Post(() => catalog.Enqueue(request));
                    }
            }
            if (package.Versions.Count != 0) {
                if (!catalogVersionRows.TryGetValue(package.Name, out var versions)) catalogVersionRows[package.Name] = versions = new SectionRows();
                using (var list = ListSection("CatalogVersions." + package.Name, "Available versions", package.Versions.Count)) if (list.Open)
                    versions.Draw(package.Versions.Count, i => {
                        var version = package.Versions[i]; var line = Line(); var select = Tail(ref line, 62);
                        var selected = ReferenceEquals(target, version);
                        Label(line, new GUIContent(version.Version + "  (" + version.Dependencies.Count + " dependencies)", version.Version), selected ? EditorStyles.boldLabel : Section.CutLabel);
                        if (GUI.Button(select, selected ? "Selected" : "Select")) catalogSelections[package.Name] = version.Version;
                    }, "No registry versions are available.");
            }
            if (target != null) DrawCatalogDependencies(package.Name + ".selected", "Dependencies for " + target.Version, target.Dependencies);
            if (!string.IsNullOrWhiteSpace(package.InstalledVersion)) {
                DrawCatalogDependencies(package.Name + ".installed", "Installed dependencies", package.InstalledDependencies);
                DrawDependents(package.Name);
            }
        }
        void DrawCatalogDependencies(string packageName, string title, IReadOnlyList<RootCatalogDependency> dependencies) {
            if (!catalogDependencyRows.TryGetValue(packageName, out var rows)) catalogDependencyRows[packageName] = rows = new SectionRows();
            using (var list = ListSection("CatalogDeps." + packageName, title, dependencies.Count)) if (list.Open)
                rows.Draw(dependencies.Count, i => {
                    var dependency = dependencies[i]; var registered = session.Packages.Find(dependency.Name);
                    var row = Line(); var open = Tail(ref row, 62);
                    var status = registered == null ? "not registered" : "installed " + registered.Version;
                    Label(row, new GUIContent(dependency.Name + "  requested " + dependency.RequestedVersion + "  - " + status, dependency.Name), Section.CutLabel);
                    if (GUI.Button(open, "Manage")) Manage(dependency.Name);
                }, "No dependencies declared for this version.");
        }
        void DrawDependents(string packageName) {
            var edges = session.Packages.Incoming(packageName);
            var key = packageName + ".dependents";
            if (!catalogDependencyRows.TryGetValue(key, out var rows)) catalogDependencyRows[key] = rows = new SectionRows();
            using var list = ListSection("CatalogDeps." + key, "Required by installed packages", edges.Count);
            if (list.Open) rows.Draw(edges.Count, i => {
                var edge = edges[i]; var row = Line(); var open = Tail(ref row, 62);
                Label(row, new GUIContent(edge.From.DisplayName + " (" + edge.From.Name + ")  requests " + edge.Dependency.RequestedVersion, edge.From.Name), Section.CutLabel);
                if (GUI.Button(open, "Manage")) Manage(edge.From.Name);
            }, "No registered package declares this dependency.");
        }
        void DrawSorting() {
            var snapshot = session.Snapshot;
            foreach (var finding in snapshot.SortingFindings)
                HelpBoxUtility.Draw(finding.Message, finding.Relation == RootSortingRelation.PotentialOverlap ? MessageType.Warning : MessageType.Info);
            using var section = ListSection("Sorting", "All-pack UI sorting", snapshot.Sorting.Count,
                "Only owner-backed descriptors appear. Numeric equality alone is not proof of a conflict; ranges and bands are declared by each owner.");
            if (!section.Open) return;
            sorting.Draw(snapshot.Sorting.Count, i => {
                var item = snapshot.Sorting[i]; var descriptor = item.Descriptor; var row = Line(); var open = Tail(ref row, 54); var value = Tail(ref row, 80);
                sortingFolds.TryGetValue(item.Key, out var expanded);
                sortingFolds[item.Key] = expanded = EditorGUI.Foldout(row, expanded,
                    SettingsLabels.Fit(new GUIContent(item.Owner.OwnerTitle + " - " + descriptor.Label + (string.IsNullOrWhiteSpace(item.Validation) ? "" : " (!)"), item.Key + "\n" + item.Validation), Mathf.Max(0, row.width - Section.Indent)), true);
                using (new EditorGUI.DisabledScope(session.Pending || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)) {
                    var next = EditorGUI.DelayedIntField(value, item.Value);
                    if (next != item.Value) session.EditSorting(item, next);
                }
                if (GUI.Button(open, "Edit")) Navigate(item.Owner, descriptor.OwnerAsset, descriptor.PropertyPath);
                if (!expanded) return;
                var defaults = Line(); var reset = Tail(ref defaults, 54);
                Label(defaults, new GUIContent("Default " + descriptor.DefaultValue + " - valid " + descriptor.Minimum + ".." + descriptor.Maximum, descriptor.Band), Section.CutLabel);
                using (new EditorGUI.DisabledScope(session.Pending || item.Value == descriptor.DefaultValue || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                    if (GUI.Button(reset, "Reset")) session.EditSorting(item, descriptor.DefaultValue);
                using (new EditorGUI.DisabledScope(true)) EditorGUI.ObjectField(Line(), "Owner asset", descriptor.OwnerAsset, typeof(Object), false);
                Text(descriptor.Band);
                Text("Scope: " + (string.IsNullOrWhiteSpace(descriptor.ScopeKey) ? "unknown" : descriptor.ScopeKey), descriptor.ScopeNote);
                if (!string.IsNullOrWhiteSpace(item.Validation)) HelpBoxUtility.Draw(item.Validation, MessageType.Warning);
            }, "No sorting descriptors are registered. Open owner pages to review unreported settings.");
        }
    }
}