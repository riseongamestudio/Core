using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    [Serializable] internal sealed class SettingsValueInput {
        [JsonProperty(Required = Required.Always)] public string path;
        [JsonProperty(Required = Required.Always)] public string value;
    }
    [Serializable] internal sealed class SettingsSetInput {
        [JsonProperty(Required = Required.Always)] public string asset;
        [JsonProperty(Required = Required.Always)] public SettingsValueInput[] values;
    }
    [Serializable] internal sealed class SettingsValue {
        public string path;
        public string type;
        public string value;
        public string[] choices;
    }

    /// <summary>Reads the settings assets of the RiseOn packs, for the CLI. Secrets only say whether they are set.</summary>
    internal static class SettingsValues {
        static readonly Regex secret = new("secret|password|private|token|credential|materialhex", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static object List() => AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct()
            .Select(path => (path, type: AssetDatabase.GetMainAssetTypeAtPath(path)))
            .Where(asset => IsPackType(asset.type))
            .OrderBy(asset => asset.path, StringComparer.Ordinal)
            .Select(asset => new { asset.path, type = asset.type.FullName }).ToArray();

        internal static ScriptableObject Load(string path) {
            var asset = AssetDatabase.LoadMainAssetAtPath(path ?? "") as ScriptableObject;
            if (asset == null || !path.StartsWith("Assets/", StringComparison.Ordinal) || !IsPackType(asset.GetType()))
                throw new ArgumentException($"{path} is not a RiseOn settings asset in Assets. `unity command riseon settings` lists them.");
            return asset;
        }

        static bool IsPackType(Type type) => type != null && type.Assembly.GetName().Name.StartsWith("RiseOn.", StringComparison.Ordinal);

        internal static List<SettingsValue> Read(ScriptableObject asset) {
            var values = new List<SettingsValue>();
            using var serialized = new SerializedObject(asset);
            var property = serialized.GetIterator();
            var enter = true;
            while (property.Next(enter)) {
                enter = property.propertyType is SerializedPropertyType.Generic or SerializedPropertyType.ManagedReference;
                if (property.depth == 0 && property.name.StartsWith("m_", StringComparison.Ordinal)) { enter = false; continue; }
                if (enter) continue;
                values.Add(new SettingsValue {
                    path = property.propertyPath, type = property.propertyType.ToString(), value = Text(property),
                    choices = property.propertyType is SerializedPropertyType.Enum ? property.enumNames : null
                });
            }
            return values;
        }

        internal static bool IsSecret(string path) => secret.IsMatch(path);

        internal static string Text(SerializedProperty property) {
            if (IsSecret(property.propertyPath)) return property.propertyType is SerializedPropertyType.String && property.stringValue.Length == 0 ? "[not set]" : "[set]";
            return property.propertyType switch {
                SerializedPropertyType.Boolean => property.boolValue ? "true" : "false",
                SerializedPropertyType.Integer or SerializedPropertyType.LayerMask => property.longValue.ToString(CultureInfo.InvariantCulture),
                SerializedPropertyType.ArraySize => property.intValue.ToString(CultureInfo.InvariantCulture),
                SerializedPropertyType.Float => property.doubleValue.ToString("R", CultureInfo.InvariantCulture),
                SerializedPropertyType.String => property.stringValue,
                SerializedPropertyType.Enum => property.enumValueIndex >= 0 && property.enumValueIndex < property.enumNames.Length ? property.enumNames[property.enumValueIndex] : property.intValue.ToString(CultureInfo.InvariantCulture),
                SerializedPropertyType.ObjectReference => property.objectReferenceValue ? AssetDatabase.GetAssetPath(property.objectReferenceValue) : "",
                SerializedPropertyType.Color => "#" + UnityEngine.ColorUtility.ToHtmlStringRGBA(property.colorValue),
                _ => "[edit in the settings page]"
            };
        }

        internal static void Set(SerializedObject serialized, SettingsValueInput input) {
            var property = serialized.FindProperty(input.path ?? "");
            if (property == null || property.propertyPath.StartsWith("m_", StringComparison.Ordinal))
                throw new ArgumentException($"{serialized.targetObject.name} has no value at '{input.path}'. `unity command riseon settings --asset <path>` lists the paths.");
            if (IsSecret(property.propertyPath)) throw new ArgumentException($"'{input.path}' is a secret. Set it in its settings page.");
            var text = input.value ?? "";
            switch (property.propertyType) {
                case SerializedPropertyType.Boolean: property.boolValue = bool.TryParse(text, out var flag) ? flag : throw Wrong("true or false"); break;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                    if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) throw Wrong("a whole number");
                    property.longValue = number;
                    if (property.longValue != number) throw Wrong("a number that fits " + property.type);
                    break;
                case SerializedPropertyType.ArraySize:
                    property.intValue = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size <= 10000 ? size : throw Wrong("a size from 0 to 10000");
                    break;
                case SerializedPropertyType.Float:
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var real) || double.IsNaN(real) || double.IsInfinity(real)) throw Wrong("a number");
                    property.doubleValue = real; break;
                case SerializedPropertyType.String: property.stringValue = text; break;
                case SerializedPropertyType.Enum:
                    var index = Array.IndexOf(property.enumNames, text);
                    if (index < 0) throw Wrong("one of " + string.Join(", ", property.enumNames));
                    property.enumValueIndex = index; break;
                case SerializedPropertyType.ObjectReference:
                    var target = text.Length == 0 ? null : AssetDatabase.LoadMainAssetAtPath(text) ?? throw Wrong("the path of an asset, or nothing");
                    property.objectReferenceValue = target;
                    if (property.objectReferenceValue != target) throw Wrong("an asset of the field's type");
                    break;
                case SerializedPropertyType.Color: property.colorValue = UnityEngine.ColorUtility.TryParseHtmlString(text, out var color) ? color : throw Wrong("a color such as #FF8800FF"); break;
                default: throw new ArgumentException($"'{input.path}' is a {property.propertyType}. Set the values inside it, or use its settings page.");
            }

            ArgumentException Wrong(string expected) => new($"'{input.path}' needs {expected}, not '{text}'.");
        }
    }

    /// <summary>Sets values of any RiseOn settings asset. The page's own checks still run: read the issues after Apply.</summary>
    internal sealed class SettingsSetAction : ICoreAction {
        public ActionDescriptor Descriptor { get; } = new() {
            id = "core.settings.set", kind = ActionKind.Mutation, undo = true,
            description = "Set values of a RiseOn settings asset by the paths that `unity command riseon settings --asset <path>` lists",
            sideEffects = "Changes the named settings asset. Generated files change only through the pack's own apply action"
        };

        public ActionPlan Preview(string inputJson) {
            var input = ActionInput.Parse<SettingsSetInput>(inputJson);
            var asset = SettingsValues.Load(input.asset);
            using var serialized = new SerializedObject(asset);
            var changed = Set(serialized, input);
            var plan = new ActionPlan { actionId = Descriptor.id, inputJson = inputJson, revision = Revision.Current(), warnings = changed.ToArray() };
            if (changed.Count > 0) plan.changes.Add(new FileChange(input.asset, CoreActions.Hash(input.asset), "", "update"));
            return plan;
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (plan.revision != expectedRevision || plan.revision != Revision.Current()) return new() { status = "stalePlan", errorCode = "stalePlan" };
            IssueService.RequireMutation();
            var input = ActionInput.Parse<SettingsSetInput>(plan.inputJson);
            var asset = SettingsValues.Load(input.asset);
            using var serialized = new SerializedObject(asset);
            var before = CoreActions.Hash(input.asset);
            var changed = Set(serialized, input);
            if (changed.Count == 0) return new() { status = "noOp" };
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(asset);
            return new() {
                status = "applied", changed = true, undo = true, warnings = changed.ToArray(),
                changes = { new FileChange(input.asset, before, CoreActions.Hash(input.asset), "update") }
            };
        }

        // Later rows see the earlier ones, so an array can grow and be filled in one call.
        static List<string> Set(SerializedObject serialized, SettingsSetInput input) {
            if (input.values == null || input.values.Length == 0) throw new ArgumentException("values needs at least one { path, value }.");
            var changed = new List<string>();
            foreach (var row in input.values) {
                var before = serialized.FindProperty(row?.path ?? "") is { } found ? SettingsValues.Text(found) : null;
                SettingsValues.Set(serialized, row ?? throw new ArgumentException("values has an empty row."));
                var after = SettingsValues.Text(serialized.FindProperty(row.path));
                if (after != before) changed.Add($"{row.path}: {before} -> {after}");
            }
            return changed;
        }
    }
}