using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>Resolve Roslyn and its matching runtime from this Unity installation.</summary>
    public static class UnityScriptingTools {
        public static (string Dotnet, string Compiler, string Framework) Resolve() {
            var contents = EditorApplication.applicationContentsPath;
            var platform = Application.platform;
            var (root, bundledHost) = CodeRename.BundledScripting(contents, platform);
            foreach (var location in new[] { root, contents, Path.Combine(contents, "Resources") }.Distinct()) {
                var sdk = Path.Combine(location, "DotNetSdk");
                var host = Path.Combine(sdk, Path.GetFileName(bundledHost));
                if (!File.Exists(host)) continue;
                foreach (var version in Versions(Path.Combine(sdk, "sdk"))) {
                    var compiler = Path.Combine(version, "Roslyn", "bincore");
                    if (!File.Exists(Path.Combine(compiler, "csc.dll"))) continue;
                    foreach (var framework in Versions(Path.Combine(sdk, "shared", "Microsoft.NETCore.App"))) {
                        if (new Version(Path.GetFileName(framework)).Major == new Version(Path.GetFileName(version)).Major)
                            return (host, compiler, framework);
                    }
                }
            }
            throw new DirectoryNotFoundException("Unity's bundled .NET host, Roslyn compiler and matching framework were not found under " + contents);
        }
        private static string[] Versions(string path) => !Directory.Exists(path) ? Array.Empty<string>() :
            Directory.GetDirectories(path).Where(p => Version.TryParse(Path.GetFileName(p), out _))
                .OrderByDescending(p => new Version(Path.GetFileName(p))).ToArray();
    }
}