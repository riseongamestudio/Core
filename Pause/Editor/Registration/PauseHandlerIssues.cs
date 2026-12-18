using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Core.Pause.Editor {
    // Pure reflection validator. Kept separate from HandlerValidation's lifecycle callbacks.
    internal static class PauseHandlerIssues {
        internal static IEnumerable<SettingsIssue> Validate(IEnumerable<Type> candidates, string seam, string subject) {
            var types = candidates.OrderBy(type => type.AssemblyQualifiedName, StringComparer.Ordinal).ToArray();
            foreach (var type in types) {
                bool constructor = type.GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                    .Any(each => each.GetParameters().Length is 0 && (each.IsPublic || each.IsAssembly || each.IsFamilyOrAssembly));
                if (!type.IsClass || type.IsAbstract || type.IsGenericType || type.IsNested || !constructor) {
                    yield return new SettingsIssue(BuildTarget.NoTarget, true, "PAUSE001: " + type.FullName + " must be a concrete, non-generic, top-level class with a public or internal parameterless constructor for " + seam + ".")
                        .WithIdentity("handler.invalid", subject + "." + SettingsIssueIdentity.HashSubject(type.AssemblyQualifiedName), "A " + seam + " implementation must be a concrete, non-generic, top-level class with a public or internal parameterless constructor.");
                }
            }
            if (types.Length > 1) yield return new SettingsIssue(BuildTarget.NoTarget, true, "PAUSE002: Keep one implementation of " + seam + ": " + string.Join(", ", types.Select(type => type.FullName + " (" + type.Assembly.GetName().Name + ")")))
                .WithIdentity("handler.multiple", subject, "Keep one implementation of " + seam + ".");
        }
    }
}