using System;
using System.Linq;

namespace RiseOn.Utility.Editor {
    // Caches only Unity's imported dependency view. Never caches raw source bytes,
    // unsaved ScriptableObjects, action inputs, or registered runtime contexts.
    internal sealed class ImportedDependencySnapshot {
        string stamp;
        string[] paths;
        string value;
        internal string Get(string nextStamp, string[] nextPaths, Func<string, string> read) {
            if (value != null && stamp == nextStamp && paths.SequenceEqual(nextPaths, StringComparer.Ordinal)) return value;
            // Publish only a fully collected snapshot. Exceptions preserve no partial state.
            var nextValue = string.Join("\n", nextPaths.Select(read));
            paths = (string[])nextPaths.Clone(); stamp = nextStamp; value = nextValue;
            return nextValue;
        }
        internal void Clear() { stamp = null; paths = null; value = null; }
    }
}