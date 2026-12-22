using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>Reports each pack's setup problems once per Play session. It never stops Play: a pack that is installed but
    /// not set up must not block work on the rest of the game. Player builds do their own validation and can fail.</summary>
    [InitializeOnLoad]
    public static class PlayCheck {
        private static readonly SortedDictionary<string, (string Settings, Func<IEnumerable<string>> Issues)> checks = new(StringComparer.Ordinal);

        static PlayCheck() {
            // Reporting after entry keeps the warning when the Console clears on Play.
            EditorApplication.playModeStateChanged += state => {
                if (state is PlayModeStateChange.EnteredPlayMode) foreach (string message in Messages()) Debug.LogWarning(message);
            };
        }

        /// <summary>Adds or replaces a pack's check. Return one line per problem and nothing when the setup is ready; a thrown message counts as a problem.</summary>
        /// <param name="settingsPath">Project Settings path, for example "Project/RiseOn/Audio".</param>
        public static void Register(string pack, string settingsPath, Func<IEnumerable<string>> issues) {
            if (string.IsNullOrWhiteSpace(pack)) throw new ArgumentException("A pack name is required.", nameof(pack));
            if (string.IsNullOrWhiteSpace(settingsPath)) throw new ArgumentException("A settings path is required.", nameof(settingsPath));
            checks[pack] = (settingsPath, issues ?? throw new ArgumentNullException(nameof(issues)));
        }

        internal static IEnumerable<string> Messages() {
            foreach (var check in checks) {
                string message = Message(check.Key, check.Value.Settings, check.Value.Issues);
                if (message != null) yield return message;
            }
        }

        internal static string Message(string pack, string settingsPath, Func<IEnumerable<string>> issues) {
            string[] problems;
            try { problems = issues()?.Where(issue => !string.IsNullOrWhiteSpace(issue)).ToArray() ?? Array.Empty<string>(); }
            catch (Exception error) { problems = new[] { error.Message }; }
            if (problems.Length is 0) return null;
            return "RiseOn " + pack + " setup is incomplete. Play continues, but a player build can fail. Open " + settingsPath.Replace("Project/", "Project Settings > ").Replace("/", " > ")
                + ".\n" + string.Join("\n", problems.SelectMany(problem => problem.Split('\n')).Select(problem => "- " + problem.Trim()));
        }
    }
}