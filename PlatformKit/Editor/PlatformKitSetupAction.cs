using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Core.PlatformKit.Editor
{
    /// <summary>Headless, project-owned PlatformKit settings authoring.</summary>
    internal sealed class PlatformKitSetupAction : ICoreAction
    {
        internal const string Create = "core.platformkit.settings.create";
        internal const string Validate = "core.platformkit.settings.validate";
        internal const string PreviewSettings = "core.platformkit.settings.preview";
        internal const string ApplySettings = "core.platformkit.settings.apply";

        readonly IPlatformKitSetupBackend backend;
        public ActionDescriptor Descriptor { get; }

        internal PlatformKitSetupAction(string id) : this(id, new PlatformKitSetupBackend()) { }
        internal PlatformKitSetupAction(string id, IPlatformKitSetupBackend backend)
        {
            if (id is not (Create or Validate or PreviewSettings or ApplySettings)) throw new ArgumentException("Unknown PlatformKit settings action.", nameof(id));
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Descriptor = new ActionDescriptor {
                id = id,
                kind = id is Validate or PreviewSettings ? ActionKind.Edit : ActionKind.Mutation,
                headless = true,
                requiresRequestId = id is Create or ApplySettings,
                description = id switch {
                    Create => "Create the project-owned PlatformKit settings asset without replacing an existing asset",
                    Validate => "Validate PlatformKit settings and customization ownership without writing",
                    PreviewSettings => "Preview PlatformKit settings persistence without writing",
                    _ => "Persist the reviewed PlatformKit settings asset"
                },
                sideEffects = id is Validate or PreviewSettings ? "None" : id == Create
                    ? "Creates the canonical PlatformKit settings asset and Unity metadata only. It never migrates or replaces another settings asset."
                    : "Writes only the canonical PlatformKit settings asset after ownership, revision and validation checks.",
                requiresRecompile = false
            };
        }

        public ActionPlan Preview(string inputJson)
        {
            ActionInput.Parse<EmptyActionInput>(inputJson);
            var revision = backend.Revision;
            var state = backend.State;
            var changes = backend.Preview(Descriptor.id);
            if (revision != backend.Revision || state != backend.State)
                throw new InvalidOperationException("PlatformKit settings changed during preview. Preview again.");
            return new ActionPlan {
                actionId = Descriptor.id,
                inputJson = inputJson ?? "{}",
                revision = revision,
                preparationJson = state,
                changes = changes,
                warnings = changes.Count == 0 ? Array.Empty<string>() : new[] { Descriptor.sideEffects }
            };
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision)
        {
            if (plan == null || string.IsNullOrEmpty(expectedRevision) || plan.revision != expectedRevision || expectedRevision != backend.Revision)
                return Error("stalePlan", "PlatformKit project revision changed. Preview again.");
            if (plan.actionId != Descriptor.id) return Error("invalidInput", "The plan belongs to another action.");
            try { ActionInput.Parse<EmptyActionInput>(plan.inputJson); }
            catch (ArgumentException) { return Error("invalidInput", "PlatformKit settings actions require an empty JSON object."); }
            try {
                if (plan.preparationJson != backend.State)
                    return Error("stalePlan", "PlatformKit settings changed. Preview again.");
                var changes = backend.Preview(Descriptor.id);
                if (expectedRevision != backend.Revision || plan.preparationJson != backend.State || !SameChanges(plan.changes, changes))
                    return Error("stalePlan", "PlatformKit settings outputs changed after preview. Preview again.");
                if (Descriptor.id == Validate) return new ActionResult { status = "validated", changes = changes };
                if (Descriptor.id == PreviewSettings) return new ActionResult { status = "previewed", changes = changes };
                if (changes.Count == 0) return new ActionResult { status = "noOp" };
                backend.Apply(Descriptor.id);
                return new ActionResult { status = "applied", changed = true, changes = backend.Readback(changes) };
            }
            catch (InvalidOperationException error) { return Error("needsInput", error.Message); }
            catch (IOException error) { return Error("writeFailed", error.Message); }
            catch (UnauthorizedAccessException error) { return Error("writeFailed", error.Message); }
        }

        static bool SameChanges(List<FileChange> first, List<FileChange> second) => first != null && second != null && first.Count == second.Count
            && first.Zip(second, (a, b) => a != null && b != null && a.path == b.path && a.beforeHash == b.beforeHash && a.afterHash == b.afterHash && a.operation == b.operation).All(equal => equal);
        static ActionResult Error(string code, string message) => new() { status = code, errorCode = code, message = message };
    }

    internal interface IPlatformKitSetupBackend
    {
        string Revision { get; }
        string State { get; }
        List<FileChange> Preview(string id);
        void Apply(string id);
        List<FileChange> Readback(List<FileChange> changes);
    }

    internal sealed class PlatformKitSetupBackend : IPlatformKitSetupBackend
    {
        public string Revision => RiseOn.Core.Editor.Revision.Current();
        public string State => AuthoringState();

        internal static string AuthoringState()
        {
            var path = PlatformKitSettingsProvider.AssetPath;
            var asset = Find();
            var authored = asset == null ? "absent" : EditorJsonUtility.ToJson(asset) + ":" + EditorUtility.IsDirty(asset);
            return Digest(Encoding.UTF8.GetBytes(path + ":" + Hash(path) + ":" + Hash(path + ".meta") + ":" + Directory.Exists(path) + "\n" + authored));
        }

        internal static PlatformKitSettingsAsset Find()
        {
            var path = PlatformKitSettingsProvider.AssetPath;
            var main = AssetDatabase.LoadMainAssetAtPath(path);
            if (main != null && main is not PlatformKitSettingsAsset)
                throw new InvalidOperationException("The PlatformKit settings destination is owned by another asset.");
            var asset = main as PlatformKitSettingsAsset;
            if (asset != null && !string.Equals(AssetDatabase.GetAssetPath(asset), path, StringComparison.Ordinal))
                throw new InvalidOperationException("PlatformKit settings must remain at the canonical Resources path.");
            return asset;
        }

        public List<FileChange> Preview(string id)
        {
            if (id is not (PlatformKitSetupAction.Create or PlatformKitSetupAction.Validate or PlatformKitSetupAction.PreviewSettings or PlatformKitSetupAction.ApplySettings))
                throw new InvalidOperationException("Unknown PlatformKit settings action.");
            var asset = Find();
            if (id == PlatformKitSetupAction.Create)
            {
                if (asset != null) return new List<FileChange>();
                RequireFreePath(PlatformKitSettingsProvider.AssetPath);
                return WithMetadata(new List<FileChange> { Change(PlatformKitSettingsProvider.AssetPath) });
            }
            if (asset == null) throw new InvalidOperationException("Create PlatformKit settings before validating or applying them.");
            PlatformKitValidation.RequireValid(asset);
            if (id is PlatformKitSetupAction.Validate or PlatformKitSetupAction.PreviewSettings) return new List<FileChange>();
            if (!EditorUtility.IsDirty(asset)) return new List<FileChange>();
            return new List<FileChange> { Change(PlatformKitSettingsProvider.AssetPath) };
        }

        public void Apply(string id)
        {
            IssueService.RequireMutation();
            if (EditorApplication.isPlayingOrWillChangePlaymode && id is PlatformKitSetupAction.Create or PlatformKitSetupAction.ApplySettings)
                throw new InvalidOperationException("Change PlatformKit settings outside Play mode.");
            if (id == PlatformKitSetupAction.Create)
            {
                if (Find() != null) return;
                RequireFreePath(PlatformKitSettingsProvider.AssetPath);
                var created = PlatformKitSettingsProvider.CreateAsset();
                if (created == null || Find() == null) throw new IOException("PlatformKit settings were not created.");
                EditorUtility.SetDirty(created);
                AssetDatabase.SaveAssetIfDirty(created);
                PlatformKitSettings.InvalidateResources();
                return;
            }
            var asset = Find() ?? throw new InvalidOperationException("Create PlatformKit settings before applying them.");
            PlatformKitValidation.RequireValid(asset);
            if (id == PlatformKitSetupAction.ApplySettings) {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                PlatformKitSettings.InvalidateResources();
            } else throw new InvalidOperationException("Read-only PlatformKit settings action.");
        }

        public List<FileChange> Readback(List<FileChange> changes)
        {
            foreach (var change in changes) {
                if (!File.Exists(change.path)) throw new IOException("PlatformKit settings output was not written: " + change.path);
                change.afterHash = Hash(change.path);
            }
            return changes;
        }

        static void RequireFreePath(string path)
        {
            if (File.Exists(path) || File.Exists(path + ".meta") || Directory.Exists(path) || Directory.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("The PlatformKit settings destination is occupied. Resolve it in the editor.");
            var parent = Path.GetDirectoryName(path);
            while (!string.IsNullOrEmpty(parent)) {
                if (File.Exists(parent) || Directory.Exists(parent + ".meta")) throw new InvalidOperationException("A PlatformKit settings parent path is occupied.");
                parent = Path.GetDirectoryName(parent);
            }
        }

        static List<FileChange> WithMetadata(List<FileChange> changes)
        {
            foreach (var output in changes.Select(change => change.path).ToArray()) {
                var path = output;
                while (path.StartsWith("Assets/", StringComparison.Ordinal)) {
                    if (!File.Exists(path + ".meta") && !changes.Any(change => change.path == path + ".meta")) changes.Add(Change(path + ".meta"));
                    path = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
                }
            }
            return changes.OrderBy(change => change.path, StringComparer.Ordinal).ToList();
        }

        static FileChange Change(string path) => new(path, Hash(path), "", File.Exists(path) ? "update" : "create");
        static string Hash(string path) => File.Exists(path) ? Digest(File.ReadAllBytes(path)) : "";
        static string Digest(byte[] bytes) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
    }
}