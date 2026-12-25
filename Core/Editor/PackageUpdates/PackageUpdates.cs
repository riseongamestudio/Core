using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RiseOn.Core.Editor {
    /// <summary>A RiseOn package in the project whose registry has a newer version.</summary>
    [Serializable] internal sealed class PackageUpdate {
        [SerializeField] private string package, title, installed, latest, changesUrl;

        internal string Package => package;
        internal string Title => title;
        internal string Installed => installed;
        internal string Latest => latest;

        /// <summary>The newest version's change log; empty when the package has no link of the usual form.</summary>
        internal string ChangesUrl => changesUrl;

        internal PackageUpdate(string package, string title, string installed, string latest) {
            this.package   = package;
            this.title     = title;
            this.installed = installed;
            this.latest    = latest;
            changesUrl     = ChangeLog(PackageInfo.FindForPackageName(package)?.documentationUrl, installed, latest);
        }

        /// <summary>A new major version can change the API the game calls.</summary>
        internal bool IsMajor => Installed.Split('.')[0] != Latest.Split('.')[0];

        // The release rule: documentationUrl is the README at the version's own tag, and the change log is beside it.
        internal static string ChangeLog(string documentation, string installed, string latest) {
            const string readme = "/README.md";
            if (documentation == null || !documentation.EndsWith(readme, StringComparison.Ordinal) || !documentation.Contains(installed)) return null;

            return documentation[..^readme.Length].Replace(installed, latest) + "/CHANGELOG.md";
        }
    }

    internal static class PackageUpdates {
        internal const string SetActionId = "core.updates.set";
        private const int MaxSeconds = 3;

        /// <summary>The packages behind their newest version. A package from a folder, a file or git is the team's own choice, so only those from a registry count.</summary>
        internal static List<PackageUpdate> Find(IEnumerable<RootCatalogPackage> packages) => packages
            .Where(package => package.Name.StartsWith("com.riseon.", StringComparison.Ordinal) && package.InstalledSource == "Registry" && package.State is RootCatalogPackageState.UpdateAvailable)
            .Select(package => new PackageUpdate(package.Name, package.DisplayName, package.InstalledVersion, package.Latest.Version))
            .OrderBy(update => update.Title, StringComparer.OrdinalIgnoreCase).ToList();

        internal static List<PackageUpdate> Find(IEnumerable<RootCatalogInstalledPackage> installed, IEnumerable<RootCatalogAvailablePackage> available) {
            var newest = available.ToDictionary(package => package.Name, StringComparer.Ordinal);
            return Find(installed.Where(package => newest.ContainsKey(package.Name)).Select(package =>
                new RootCatalogPackage(package.Name, package.DisplayName, package.RegistryUrl, package.Version, package.Source, newest[package.Name].Versions, package.Dependencies)));
        }

        /// <summary>Reads the registry's newest versions, in one small request; none when the registry does not answer.</summary>
        internal static void ReadNewest(Action<IReadOnlyList<RootCatalogAvailablePackage>> done) {
            var request = UnityWebRequest.Get(RootRiseOnRegistrySource.Endpoint);
            request.SendWebRequest().completed += _ => {
                using (request) done(Parse(request));
            };
        }

        /// <summary>The same, for a build: it waits at most <see cref="MaxSeconds"/> seconds.</summary>
        internal static IReadOnlyList<RootCatalogAvailablePackage> ReadNewest() {
            using var request = UnityWebRequest.Get(RootRiseOnRegistrySource.Endpoint);
            var timer = Stopwatch.StartNew();
            var operation = request.SendWebRequest();
            while (!operation.isDone && timer.Elapsed.TotalSeconds < MaxSeconds) Thread.Sleep(10);
            return operation.isDone ? Parse(request) : Array.Empty<RootCatalogAvailablePackage>();
        }

        private static IReadOnlyList<RootCatalogAvailablePackage> Parse(UnityWebRequest request) {
            if (request.result is not UnityWebRequest.Result.Success) return Array.Empty<RootCatalogAvailablePackage>();

            try { return RootCatalogRegistryParser.Parse(request.downloadHandler.text, RootRiseOnRegistrySource.RegistryUrl, out _); }
            // A sign-in page of a public network also answers with success.
            catch (FormatException) { return Array.Empty<RootCatalogAvailablePackage>(); }
        }

        internal static void Install(IEnumerable<PackageUpdate> updates) =>
            _ = IssueService.RunFromEditorAsync(PackAdapterActions.ChangeId, ActionInput.Serialize(new PackageChangeInput { add = updates.Select(update => update.Package + "@" + update.Latest).ToArray() }));
    }

    [Serializable] internal sealed class PackageUpdateInput {
        [Newtonsoft.Json.JsonProperty(Required = Newtonsoft.Json.Required.Always)] public bool warn;
        [Newtonsoft.Json.JsonProperty(Required = Newtonsoft.Json.Required.Always)] public string[] skip;
    }

    [InitializeOnLoad] internal static class PackageUpdateActions {
        static PackageUpdateActions() {
            ProviderRegistry.Register<PackageUpdateInput>(new ActionDescriptor {
                id = PackageUpdates.SetActionId, kind = ActionKind.Mutation, headless = true, sideEffects = "Writes ProjectSettings/RiseOnPackageUpdates.asset",
                description = "Set whether the Editor and builds warn about old RiseOn packages, and the versions they skip, such as com.riseon.auth@11.0.1"
            }, input => input.skip.FirstOrDefault(entry => !PackageUpdateSettings.IsValid(entry)) is { } wrong ? $"'{wrong}' is not a RiseOn package and version, such as com.riseon.auth@11.0.1." : null
             , input => {
                PackageUpdateSettings.instance.Set(input.warn, input.skip);
                return new ActionResult { status = "applied", changed = true };
            });
        }
    }
}