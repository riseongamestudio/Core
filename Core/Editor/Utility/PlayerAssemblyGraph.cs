using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using Assembly = UnityEditor.Compilation.Assembly;

namespace RiseOn.Core.Editor {
    /// <summary>Demand-only page snapshots; authoritative operations always use ReadFresh.</summary>
    [InitializeOnLoad]
    public static class PlayerAssemblyGraph {
        public sealed class Snapshot {
            private readonly Assembly[] assemblies;
            public AssembliesType Type { get; }
            internal Snapshot(AssembliesType type, Assembly[] assemblies) { Type = type; this.assemblies = assemblies; }
            public Assembly Find(string name) => assemblies.SingleOrDefault(assembly => assembly.name == name);
            public bool Contains(Type type) => Find(type.Assembly.GetName().Name) != null;
        }
        private sealed class Entry { internal Snapshot Value; internal string Error; }
        private static readonly Dictionary<AssembliesType, Entry> entries = new();
        private static readonly HashSet<AssembliesType> requested = new();
        private static int generation;
        public static event Action Changed;
        static PlayerAssemblyGraph() {
            // Registration only: no graph read or update callback until a page requests one.
            CompilationPipeline.compilationStarted += CompilationChanged;
            CompilationPipeline.compilationFinished += CompilationChanged;
            CompilationPipeline.assemblyCompilationFinished += AssemblyChanged;
            EditorApplication.projectChanged += ProjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
        }
        /// <summary>Always queries Unity now; never populates the page cache.</summary>
        public static Snapshot ReadFresh(AssembliesType type) {
            CheckType(type);
            return new Snapshot(type, CompilationPipeline.GetAssemblies(type));
        }
        /// <summary>Never queries Unity here. A miss requests a main-thread Editor update outside OnGUI.</summary>
        public static bool TryGet(AssembliesType type, out Snapshot snapshot, out string error) {
            CheckType(type);
            if (entries.TryGetValue(type, out var entry)) { snapshot = entry.Value; error = entry.Error; return snapshot != null; }
            // Layout must not queue a read ahead of the page's first paint.
            // Draw the editable page first, then run one read on a later update.
            if ((Event.current == null || Event.current?.type == EventType.Repaint) && requested.Add(type)) {
                EditorApplication.update -= ReadRequested; EditorApplication.update += ReadRequested;
            }
            snapshot = null; error = null; return false;
        }
        /// <summary>Observation only; never schedules a read.</summary>
        public static bool HasSnapshot(AssembliesType type) => entries.TryGetValue(type, out var entry) && entry.Value != null;
        public static void Invalidate() {
            generation++;
            if (entries.Count == 0 && requested.Count == 0) return;
            entries.Clear(); requested.Clear(); EditorApplication.update -= ReadRequested;
            // A subsequent page read must request work again; invalidation itself never scans.
            Changed?.Invoke(); SettingsService.RepaintAllSettingsWindow();
        }
        private static void ProjectChanged() {
            // A project edit invalidates snapshots, but must not drop an outstanding page request.
            // The pending query has not read any data yet and will read the updated project.
            generation++;
            if (entries.Count == 0) return;
            entries.Clear();
            Changed?.Invoke(); SettingsService.RepaintAllSettingsWindow();
        }
        private static void CompilationChanged(object _) => Invalidate();
        private static void AssemblyChanged(string _, CompilerMessage[] __) => Invalidate();
        private static void CheckType(AssembliesType type) {
            if (type is not (AssembliesType.Player or AssembliesType.PlayerWithoutTestAssemblies)) throw new ArgumentOutOfRangeException(nameof(type));
        }
        private static void ReadRequested() {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || Event.current != null) return;
            if (requested.Count == 0) { EditorApplication.update -= ReadRequested; return; }
            var type = requested.First(); requested.Remove(type);
            var stamp = generation; var entry = new Entry();
            try { entry.Value = ReadFresh(type); }
            catch (Exception error) { entry.Error = error.Message; }
            // Do not publish an old graph if invalidated during the query.
            if (stamp != generation) return;
            entries[type] = entry;
            if (requested.Count == 0) EditorApplication.update -= ReadRequested;
            Changed?.Invoke(); SettingsService.RepaintAllSettingsWindow();
        }
        private static void Stop() { requested.Clear(); entries.Clear(); EditorApplication.update -= ReadRequested; }
    }
    // Unity invokes this public build callback; no deprecated target-change event or polling.
    internal sealed class PlayerAssemblyGraphTargetChange : UnityEditor.Build.IActiveBuildTargetChanged {
        public int callbackOrder => int.MinValue;
        public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget) => PlayerAssemblyGraph.Invalidate();
    }
}