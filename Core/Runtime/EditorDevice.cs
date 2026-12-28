#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace RiseOn.Core {
    /// <summary>
    /// The phone and the store that the Editor stands in for: what they remember about this game, such as a permission or a purchase, and how a developer sets them for a try.<br/>
    /// One file for each project and developer, outside the game's own data. Git and builds never see it.
    /// </summary>
    public static class EditorDevice {
        private const string FilePath = "UserSettings/RiseOn/Device.json";

        private static Dictionary<string, string> values;

        private static Dictionary<string, string> Values {
            get {
                if (values != null) return values;
                values = new();
                if (!File.Exists(FilePath)) return values;
                foreach (var entry in JsonUtility.FromJson<Content>(File.ReadAllText(FilePath)).entries) values[entry.key] = entry.value;
                return values;
            }
        }

        public static string GetString(string key, string fallback = "") => Values.GetValueOrDefault(key, fallback);

        public static int GetInt(string key, int fallback = 0) => Values.TryGetValue(key, out var value) ? int.Parse(value, CultureInfo.InvariantCulture) : fallback;

        public static void SetString(string key, string value) {
            if (Values.TryGetValue(key, out var current) && current == value) return;
            Values[key] = value;
            Save();
        }

        public static void SetInt(string key, int value) { SetString(key, value.ToString(CultureInfo.InvariantCulture)); }

        public static void Delete(string key) {
            if (Values.Remove(key)) Save();
        }

        private static void Save() {
            var content = new Content();
            foreach (var pair in Values) content.entries.Add(new Entry { key = pair.Key, value = pair.Value });
            content.entries.Sort((left, right) => string.CompareOrdinal(left.key, right.key));
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonUtility.ToJson(content, true));
        }

        [Serializable]
        private sealed class Content {
            public List<Entry> entries = new();
        }

        [Serializable]
        private sealed class Entry {
            public string key;
            public string value;
        }
    }
}
#endif