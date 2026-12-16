using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.PackageManager;

namespace RiseOn.Core.Tests {
    public sealed class ActionWriteAuditTests {
        static readonly Regex trivia = new(@"//[^\r\n]*|/\*[\s\S]*?\*/|@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'");
        static string Code(string text) => trivia.Replace(text, match => new string(' ', match.Length));
        static readonly Regex writes = new(@"\b(?:Undo\.(?:RecordObject|RegisterCompleteObjectUndo)|EditorUtility\.SetDirty|\w+\.ApplyModifiedProperties(?:WithoutUndo)?|AssetDatabase\.CreateAsset)\s*\(|\b(?:settings|asset|fixture)\.\w+(?:\[[^\]]+\])?\s*(?:=(?!=)|\+=|-=)|\b(?:settings|asset|fixture)\.\w+\.(?:Add|Remove|RemoveAt|Clear)\s*\(");
        // Derive the qualifier from the compiled service so renaming the package cannot stale the audit.
        static readonly Regex mutationGuard = new(@"^\s*(?:(?:global::)?" +
            Regex.Escape(typeof(RiseOn.Core.Editor.IssueService).Namespace) + @"\.)?IssueService\.RequireMutation\s*\(\s*\)\s*;");
        internal static string[] Violations(string source) {
            var code = Code(source); var allowed = new List<(int start, int end)>();
            foreach (Match scope in Regex.Matches(code, @"(?<action>\bclass)\s+\w+\s*:\s*[^{}]*\bI(?:Async)?CoreAction\b[^{}]*\{|\b(?:public|private|internal|protected|static)\s+[^;{}\n]*\([^;{}]*\)\s*\{")) {
                var open = code.IndexOf('{', scope.Index); var depth = 1; var close = open + 1;
                for (; close < code.Length && depth > 0; close++) { if (code[close] == '{') depth++; if (code[close] == '}') depth--; }
                var body = code.Substring(open + 1, close - open - 2);
                if (scope.Groups["action"].Success || mutationGuard.IsMatch(body)) allowed.Add((open, close));
            }
            // hideFlags is UnityEngine.Object metadata, not a serialized settings field. Draft clones set it before drawing.
            var aliases = Regex.Matches(code, @"\b(?:AdsSettings|DataSettings|DataCloudSettings|AppLovinSettings)\s+(\w+)").Cast<Match>().Select(match => Regex.Escape(match.Groups[1].Value)).Distinct().ToArray();
            var assignments = aliases.Length == 0 ? Array.Empty<Match>() : Regex.Matches(code, @"\b(?:" + string.Join("|", aliases) + @")\.(?!hideFlags\b)\w+(?:\[[^\]]+\])?\s*(?:=(?!=)|\+=|-=)|\b(?:" + string.Join("|", aliases) + @")\.\w+\.(?:Add|Remove|RemoveAt|Clear)\s*\(").Cast<Match>();
            return writes.Matches(code).Cast<Match>().Concat(assignments).GroupBy(match => match.Index).Select(group => group.First()).Where(write => !allowed.Any(scope => scope.start < write.Index && write.Index < scope.end)).Select(write => "line " + (source.Take(write.Index).Count(value => value == '\n') + 1) + ": " + write.Value).ToArray();
        }
        [TestCase("IssueService.RequireMutation();", 0)]
        [TestCase("RiseOn.Core.Editor.IssueService.RequireMutation();", 0)]
        [TestCase("global::RiseOn.Core.Editor.IssueService.RequireMutation();", 0)]
        [TestCase("Fake.IssueService.RequireMutation();", 1)]
        [TestCase("/* IssueService.RequireMutation(); */", 1)]
        [TestCase("if (false) IssueService.RequireMutation();", 1)]
        public void OnlyLeadingGuardsFromTheActualServiceAllowWrites(string guard, int errors) {
            var source = "class Drawer { public void DrawCoreAction() { " + guard + " settings.value = 1; } }";
            Assert.That(Violations(source), Has.Length.EqualTo(errors));
        }

        [Test] public void AllPilotEditorSettingsWritesAreActionsOrGuardedBackends() {
            Assert.That(Violations("class Drawer { void Draw(AdsSettings changed) { changed.editorSortingOrder = 1; EditorUtility.SetDirty(changed); } }"), Has.Length.EqualTo(2));
            var packages = PackageInfo.GetAllRegisteredPackages().Where(package => package.name == "com.riseon.ads" || package.name.StartsWith("com.riseon.ads.", StringComparison.Ordinal) || package.name == "com.riseon.data" || package.name == "com.riseon.data.cloud").ToArray();
            Assert.That(packages.Length, Is.GreaterThanOrEqualTo(3), "Run the audit in the full pilot consumer.");
            var failures = new List<string>();
            foreach (var package in packages) {
                var editor = Path.Combine(package.resolvedPath, "Editor"); if (!Directory.Exists(editor)) continue;
                foreach (var path in Directory.EnumerateFiles(editor, "*.cs", SearchOption.AllDirectories))
                    failures.AddRange(Violations(File.ReadAllText(path)).Select(error => package.name + "/" + Path.GetFileName(path) + ": " + error));
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}