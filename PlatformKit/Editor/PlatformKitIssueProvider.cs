using System;
using System.Collections.Generic;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Core.PlatformKit.Editor {
    [InitializeOnLoad]
    internal static class PlatformKitIssueProviderRegistration {
        static PlatformKitIssueProviderRegistration() { ProviderRegistry.Register(new PlatformKitIssueProvider()); }
    }
    internal sealed class PlatformKitIssueProvider : IIssueProvider {
        public string Id => "core.platformkit";
        public string DisplayName => "RiseOn PlatformKit";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            try {
                var asset = PlatformKitSettingsProvider.LoadAsset();
                return Describe(asset == null, asset != null && PlatformKitValidation.InvalidPrefab(asset.CustomizationPrefab));
            } catch { throw new InvalidOperationException("PlatformKit issue collection failed."); }
        }
        internal static IssueDescriptor[] Describe(bool missingAsset, bool invalidPrefab) {
            if (missingAsset) return new[] { SettingsIssueProjection.Describe("core.platformkit",
                SettingsIssue.Info(PlatformKitValidation.DefaultsMessage).WithIdentity("settings.defaults", "settings", PlatformKitValidation.DefaultsMessage)) };
            // The UI reports Error, but PlatformKit has no build guard. SettingsIssue's
            // blocking flag cannot represent this combination, so preserve it explicitly.
            if (invalidPrefab) return new[] { new IssueDescriptor("core.platformkit/prefab.uidocument/settings/all",
                "core.platformkit.prefab.uidocument", IssueSeverity.Error, false, "all", PlatformKitValidation.PrefabMessage, "settings") { scope = "settings" } };
            return Array.Empty<IssueDescriptor>();
        }
    }
}