using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;

namespace RiseOn.Core.Editor {
    /// <summary>
    /// Every Project Settings page of an installed RiseOn pack, for the overview. A pack registers a
    /// <see cref="RootOverviewContribution"/> itself only to add actions or sorting orders.
    /// </summary>
    internal static class RootSettingsPages {
        const string Root = "Project/RiseOn/";
        static RootOverviewContribution[] pages;

        internal static IReadOnlyList<RootOverviewContribution> All => pages ??= Find();

        static RootOverviewContribution[] Find() => TypeCache.GetMethodsWithAttribute<SettingsProviderAttribute>()
            .Where(method => method.IsStatic && method.GetParameters().Length == 0 && IsPack(method.DeclaringType!.Assembly))
            .SelectMany(Pages)
            .GroupBy(page => page.SettingsPath, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();

        static bool IsPack(Assembly assembly) {
            var name = assembly.GetName().Name;
            return name.StartsWith("RiseOn.", StringComparison.Ordinal) && !name.Contains(".Tests");
        }

        static IEnumerable<RootOverviewContribution> Pages(MethodInfo method) {
            SettingsProvider page;
            try { page = method.Invoke(null, null) as SettingsProvider; }
            catch (TargetInvocationException) { return Array.Empty<RootOverviewContribution>(); } // Unity reports the same exception when it opens Project Settings.
            if (page?.settingsPath == null || !page.settingsPath.StartsWith(Root, StringComparison.Ordinal)) return Array.Empty<RootOverviewContribution>();

            var title = page.settingsPath.Substring(Root.Length);
            var assembly = method.DeclaringType!.Assembly;
            return new[] {
                new RootOverviewContribution("page." + title.Replace('/', '.').Replace(' ', '-'), title.Replace("/", " "), page.settingsPath,
                    ProviderRegistry.Providers.Any(provider => provider.GetType().Assembly == assembly), () => Read(assembly))
            };
        }

        static RootOverviewContributionSnapshot Read(Assembly assembly) {
            var found = IssueService.CollectProviders(ProviderRegistry.Providers.Where(provider => provider.GetType().Assembly == assembly),
                EditorUserBuildSettings.activeBuildTarget, null, "all", false);
            return new RootOverviewContributionSnapshot(found.issues
                .Select((issue, index) => new RootOverviewIssue("issue-" + index, issue.message, issue.severity is IssueSeverity.Error ? RootOverviewSeverity.Error : RootOverviewSeverity.Warning))
                .Concat(found.providerErrors.Select((error, index) => new RootOverviewIssue("provider-" + index, error, RootOverviewSeverity.Error))));
        }
    }
}