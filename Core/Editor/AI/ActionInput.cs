using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Core.Editor {
    /// <summary>The schema and strict parser share one Editor-only field contract.</summary>
    public static class ActionInput {
        static readonly InputResolver resolver = new();
        static readonly JsonSerializerSettings settings = new() { ContractResolver = resolver, MissingMemberHandling = MissingMemberHandling.Error, TypeNameHandling = TypeNameHandling.None, DateParseHandling = DateParseHandling.None, Converters = { new StringEnumConverter { AllowIntegerValues = false } } };
        public static T Parse<T>(string json) where T : class => (T)Parse(typeof(T), json);
        public static object Parse(Type type, string json) {
            try {
                using var text = new StringReader(string.IsNullOrWhiteSpace(json) ? "{}" : json);
                using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
                var token = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new JsonSerializationException("Only one input object is allowed.");
                if (token is not JObject) throw new ArgumentException("Action input must be a JSON object.");
                ValidateToken(type, token);
                return token.ToObject(type, JsonSerializer.Create(settings)) ?? throw new ArgumentException("Action input is required.");
            } catch (JsonException) { throw new ArgumentException("Input does not match the advertised typed schema. Unknown members, missing required fields and invalid values are rejected."); }
        }
        // Json.NET owns member selection, requiredness, construction and conversion. This walk
        // only disables its permissive scalar coercions and checks JSON container shapes.
        static void ValidateToken(Type type, JToken token) {
            if (token.Type is JTokenType.Null) {
                if (type.IsValueType && Nullable.GetUnderlyingType(type) == null) throw new JsonSerializationException();
                return;
            }
            type = Nullable.GetUnderlyingType(type) ?? type;
            var contract = resolver.ResolveContract(type);
            if (contract.Converter is AssetConverter) { RequireToken(token, JTokenType.String); return; }
            if (contract is JsonDictionaryContract dictionary) {
                if (token is not JObject entries) throw new JsonSerializationException();
                foreach (var property in entries.Properties()) ValidateToken(dictionary.DictionaryValueType, property.Value);
            } else if (contract is JsonArrayContract array) {
                if (token is not JArray values) throw new JsonSerializationException();
                foreach (var value in values) ValidateToken(array.CollectionItemType, value);
            } else if (contract is JsonObjectContract obj) {
                if (token is not JObject values) throw new JsonSerializationException();
                foreach (var member in values.Properties()) {
                    // Exact wire names, independent of CLR field names and Json.NET's case folding.
                    var property = obj.Properties.GetProperty(member.Name, StringComparison.Ordinal);
                    if (property == null || property.Ignored) throw new JsonSerializationException();
                    if (property.Converter is not ReferenceConverter) ValidateToken(property.PropertyType, member.Value);
                }
            } else {
                var expected = ScalarType(type);
                if (expected is "integer") RequireToken(token, JTokenType.Integer);
                else if (expected is "number") {
                    if (token.Type is not (JTokenType.Integer or JTokenType.Float) || !double.TryParse(token.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) || double.IsNaN(number) || double.IsInfinity(number) || type == typeof(float) && (!float.TryParse(token.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var single) || float.IsNaN(single) || float.IsInfinity(single))) throw new JsonSerializationException();
                } else RequireToken(token, expected is "boolean" ? JTokenType.Boolean : JTokenType.String);
            }

            static void RequireToken(JToken token, JTokenType expected) {
                if (token.Type != expected) throw new JsonSerializationException();
            }
        }
        static string ScalarType(Type type) {
            if (type == typeof(bool)) return "boolean";
            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal)) return "number";
            return type.IsPrimitive && type != typeof(char) ? "integer" : "string";
        }
        public static string Serialize<T>(T value) => JsonConvert.SerializeObject(value, settings);
        public static void Require(bool condition, string message) { if (!condition) throw new ArgumentException(message); }
        public static bool HasMembers(string json) { try { return JObject.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json).HasValues; } catch (JsonException) { return false; } }
        public static string Schema<T>() where T : class => Schema(typeof(T));
        public static string Schema(Type type) => Properties(type, new HashSet<Type>()).ToString(Formatting.None);
        static JObject Properties(Type type, HashSet<Type> seen) {
            var result = new JObject();
            if (!seen.Add(type)) return result;
            if (resolver.ResolveContract(type) is JsonObjectContract contract) {
                foreach (var property in contract.Properties.Where(property => !property.Ignored)) {
                    var item = property.Converter is ReferenceConverter ? ReferenceSchema() : Describe(property.PropertyType, seen);
                    if (property.Required is Required.Always or Required.AllowNull) item["required"] = true;
                    if (property.AttributeProvider?.GetAttributes(typeof(SecretAttribute), true).Count > 0) item["secret"] = true;
                    result[property.PropertyName] = item;
                }
            }
            seen.Remove(type); return result;

            static JObject ReferenceSchema() {
                return new JObject { ["type"] = "object", ["managedReference"] = true, ["properties"] = new JObject { ["type"] = new JObject { ["type"] = "string", ["required"] = true }, ["data"] = new JObject { ["type"] = "object", ["required"] = true } } };
            }
        }
        static JObject Describe(Type type, HashSet<Type> seen) {
            var nullable = Nullable.GetUnderlyingType(type);
            type = nullable ?? type;
            var contract = resolver.ResolveContract(type);
            JObject result;
            if (contract.Converter is AssetConverter) result = new JObject { ["type"] = "string", ["assetPath"] = true };
            else if (contract is JsonDictionaryContract dictionary) result = new JObject { ["type"] = "object", ["additionalProperties"] = Describe(dictionary.DictionaryValueType, seen) };
            else if (contract is JsonArrayContract array) result = new JObject { ["type"] = "array", ["items"] = Describe(array.CollectionItemType, seen) };
            else if (contract is JsonObjectContract) result = new JObject { ["type"] = "object", ["properties"] = Properties(type, seen) };
            else {
                result = new JObject { ["type"] = ScalarType(type) };
                if (type.IsEnum) result["enum"] = new JArray(Enum.GetNames(type));
            }
            if (nullable != null) result["nullable"] = true;
            return result;
        }
        internal static IEnumerable<FieldInfo> Fields(Type type) {
            for (var current = type; current != null && current != typeof(object); current = current.BaseType)
                foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).OrderBy(value => value.Name, StringComparer.Ordinal))
                    if (!field.IsStatic && !field.IsNotSerialized && !field.IsInitOnly && !field.IsDefined(typeof(JsonIgnoreAttribute)) && (field.IsPublic || field.IsDefined(typeof(SerializeField)) || field.IsDefined(typeof(SerializeReference)) || field.IsDefined(typeof(JsonPropertyAttribute)))) yield return field;
        }
        internal static string Name(FieldInfo field) => field.GetCustomAttribute<JsonPropertyAttribute>()?.PropertyName ?? field.Name;
        public static bool HasSecretFields(Type type) {
            return Visit(type, new HashSet<Type>());

            static bool Visit(Type current, HashSet<Type> seen) {
                current = Nullable.GetUnderlyingType(current) ?? current;
                if (!seen.Add(current)) return false;
                var contract = resolver.ResolveContract(current);
                if (contract.Converter is AssetConverter) return false;
                if (contract is JsonDictionaryContract dictionary) return Visit(dictionary.DictionaryValueType, seen);
                if (contract is JsonArrayContract array) return Visit(array.CollectionItemType, seen);
                return contract is JsonObjectContract obj && obj.Properties.Where(property => !property.Ignored).Any(property =>
                    IsSecret(property) || Visit(property.PropertyType, seen));
            }
        }
        static bool IsSecret(JsonProperty property) => property.AttributeProvider?.GetAttributes(typeof(SecretAttribute), true).Count > 0;
        // Walk the same wire contract as the parser, including resolved managed-reference payloads.
        // JProperty handles wire names and arbitrary dictionary keys without JSON-path parsing.
        static IEnumerable<JProperty> SecretProperties(Type type, JToken token) {
            if (token == null || token.Type == JTokenType.Null) yield break;
            type = Nullable.GetUnderlyingType(type) ?? type;
            var contract = resolver.ResolveContract(type);
            if (contract.Converter is AssetConverter) yield break;
            if (contract is JsonDictionaryContract dictionary && token is JObject entries) {
                foreach (var entry in entries.Properties())
                    foreach (var secret in SecretProperties(dictionary.DictionaryValueType, entry.Value)) yield return secret;
            } else if (contract is JsonArrayContract array && token is JArray values) {
                foreach (var value in values)
                    foreach (var secret in SecretProperties(array.CollectionItemType, value)) yield return secret;
            } else if (contract is JsonObjectContract obj && token is JObject fields) {
                foreach (var property in obj.Properties.Where(property => !property.Ignored)) {
                    var member = fields.Property(property.PropertyName, StringComparison.Ordinal);
                    if (member == null) continue;
                    if (IsSecret(property)) { yield return member; continue; }
                    var childType = property.PropertyType;
                    var child = member.Value;
                    if (property.Converter is ReferenceConverter && child is JObject reference) {
                        childType = Type.GetType((string)reference["type"], false);
                        child = reference["data"];
                        if (childType == null) continue;
                    }
                    foreach (var secret in SecretProperties(childType, child)) yield return secret;
                }
            }
        }
        internal static bool HasSecretValues<T>(T value) => value != null && SecretProperties(typeof(T), JToken.Parse(Serialize(value))).Any();
        internal static string[] SecretStrings<T>(T value) {
            var token = JToken.Parse(Serialize(value));
            return SecretProperties(typeof(T), token).SelectMany(property => property.Value is JContainer container
                    ? container.Descendants().OfType<JValue>() : new[] { property.Value }.OfType<JValue>())
                .Where(item => item.Type != JTokenType.Null).Select(item => item.Type == JTokenType.String ? (string)item : item.ToString(Formatting.None))
                .Where(item => !string.IsNullOrEmpty(item)).Distinct(StringComparer.Ordinal).ToArray();
        }
        public static string MaskSecrets<T>(T value) {
            var obj = JObject.Parse(Serialize(value));
            foreach (var property in SecretProperties(typeof(T), obj).ToArray()) {
                var isSet = property.Value.Type != JTokenType.Null && (property.Value.Type != JTokenType.String || !string.IsNullOrEmpty((string)property.Value));
                property.Value = new JObject { ["isSet"] = isSet };
            }
            return obj.ToString(Formatting.None);
        }
        sealed class InputResolver : DefaultContractResolver {
            protected override JsonContract CreateContract(Type type) {
                var contract = !type.IsPrimitive && type != typeof(string) && !type.IsEnum && Fields(type).Any() ? CreateObjectContract(type) : base.CreateContract(type);
                if (typeof(UnityEngine.Object).IsAssignableFrom(type)) contract.Converter = new AssetConverter();
                return contract;
            }
            protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization serialization) => Fields(type).Select(field => {
                var property = base.CreateProperty(field, serialization); property.Readable = property.Writable = true;
                if (field.IsDefined(typeof(SerializeReference))) property.Converter = new ReferenceConverter();
                else if (typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType)) property.Converter = new AssetConverter();
                return property;
            }).ToList();
        }
        sealed class ReferenceConverter : JsonConverter {
            public override bool CanConvert(Type type) => true;
            public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer) {
                if (reader.TokenType is JsonToken.Null) return null;
                var obj = JObject.Load(reader);
                if (obj.Properties().Any(property => property.Name is not ("type" or "data")) || obj["type"]?.Type is not JTokenType.String || obj["data"] is not JObject data) throw new JsonSerializationException("Managed references require type and data.");
                var concrete = Type.GetType((string)obj["type"], false);
                if (concrete == null || !type.IsAssignableFrom(concrete) || concrete.IsAbstract || !concrete.IsSerializable || concrete.GetConstructor(Type.EmptyTypes) == null) throw new JsonSerializationException("Unknown managed reference type.");
                ValidateToken(concrete, data); return data.ToObject(concrete, serializer);
            }
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) {
                if (value == null) { writer.WriteNull(); return; }
                writer.WriteStartObject(); writer.WritePropertyName("type"); writer.WriteValue(value.GetType().AssemblyQualifiedName); writer.WritePropertyName("data"); serializer.Serialize(writer, value); writer.WriteEndObject();
            }
        }
        sealed class AssetConverter : JsonConverter {
            public override bool CanConvert(Type type) => typeof(UnityEngine.Object).IsAssignableFrom(type);
            public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer) {
                if (reader.TokenType is JsonToken.Null) return null;
                if (reader.TokenType is not JsonToken.String) throw new JsonSerializationException("Asset references require a project-relative path.");
                var path = (string)reader.Value;
                return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath(path, type) ?? throw new JsonSerializationException("Asset reference was not found.");
            }
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) => writer.WriteValue(value == null ? null : AssetDatabase.GetAssetPath((UnityEngine.Object)value));
        }
    }
    [AttributeUsage(AttributeTargets.Field)] public sealed class SecretAttribute : Attribute { }
    [Serializable] public sealed class EmptyActionInput { }
    internal static class SecretInputStore {
        sealed class Entry { internal object value; internal DateTime expires; }
        static readonly Dictionary<string, Entry> values = new();
        internal static string Put(object value) {
            foreach (var old in values.Where(pair => pair.Value.expires < DateTime.UtcNow).Select(pair => pair.Key).ToArray()) values.Remove(old);
            if (values.Count >= 128) throw new ArgumentException("Too many unconsumed secret previews. Apply a preview or wait for it to expire.");
            var token = Guid.NewGuid().ToString("N"); values[token] = new Entry { value = value, expires = DateTime.UtcNow.AddMinutes(10) }; return token;
        }
        internal static T Get<T>(string token) where T : class => token != null && values.TryGetValue(token, out var entry) && entry.expires >= DateTime.UtcNow ? entry.value as T : null;
        internal static void Remove(string token) { if (token != null) values.Remove(token); }
    }
}