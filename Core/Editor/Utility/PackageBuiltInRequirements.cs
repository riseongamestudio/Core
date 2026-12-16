using System;
using System.Collections.Generic;
using System.Linq;

namespace RiseOn.Core.Editor {
    /// <summary>Pure install-plan rule. It does not mutate package manifests or run UPM.</summary>
    public static class PackageBuiltInRequirements {
        public const string SpriteMask = "com.unity.modules.spritemask";
        static readonly HashSet<string> consumers = new(StringComparer.Ordinal) {
            "com.riseon.paint", "com.riseon.core.renderer"
        };

        public static string[] Additional(string unityVersion, IEnumerable<string> dependencyClosure,
            IEnumerable<string> requestedAddNames, IEnumerable<string> requestedRemove,
            string availableBuiltInVersion, string installedBuiltInVersion) {
            var graph = new HashSet<string>(dependencyClosure ?? Array.Empty<string>(), StringComparer.Ordinal);
            if (!graph.Overlaps(consumers)) return Array.Empty<string>();
            // Missing metadata means this Editor has no separate SpriteMask package.
            // The preparation layer binds the actual builtin manifest into the plan.
            if (availableBuiltInVersion == null) return Array.Empty<string>();
            if (availableBuiltInVersion != "1.0.0")
                throw new ArgumentException("This Editor does not expose the required Sprite Mask 1.0.0 built-in package. Install was not started.");
            if ((requestedRemove ?? Array.Empty<string>()).Contains(SpriteMask, StringComparer.Ordinal))
                throw new ArgumentException("Cannot remove Sprite Mask while installing Paint or Core.Renderer, including transitively.");
            if (installedBuiltInVersion != null && installedBuiltInVersion != "1.0.0")
                throw new ArgumentException("Installed Sprite Mask version is outside the verified install requirement.");
            return installedBuiltInVersion != null || (requestedAddNames ?? Array.Empty<string>()).Contains(SpriteMask, StringComparer.Ordinal)
                ? Array.Empty<string>() : new[] { SpriteMask + "@1.0.0" };
        }

        /// <summary>Visits every reachable package once, including transitive and cyclic graphs.</summary>
        public static string[] Closure(IEnumerable<string> roots, Func<string, IEnumerable<string>> dependencies) {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var todo = new Stack<string>((roots ?? Array.Empty<string>()).OrderByDescending(x => x, StringComparer.Ordinal));
            while (todo.Count > 0) {
                var name = todo.Pop();
                if (!seen.Add(name)) continue;
                foreach (var dependency in (dependencies(name) ?? throw new ArgumentException("Missing dependency metadata: " + name)).OrderByDescending(x => x, StringComparer.Ordinal))
                    todo.Push(dependency);
            }
            return seen.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        }
    }
}