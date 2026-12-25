using System.IO;
using System.Text;

namespace RiseOn.Core.Editor {
    /// <summary>
    /// Compares a text file that a pack generated, and that the project commits, with what the pack would write now.<br/>
    /// Git may change the line endings of such a file on every checkout (<c>core.autocrlf</c>, <c>.gitattributes</c>), so CRLF and LF count as the same here.
    /// </summary>
    /// <example><code>
    /// if (!GeneratedText.Matches(path, Render(settings))) issues.Add(...);
    /// </code></example>
    public static class GeneratedText {
        /// <summary>The file's text with LF line endings and without a byte order mark; empty when there is no file.</summary>
        public static string Read(string path) => File.Exists(path) ? Normalize(File.ReadAllText(path)) : "";

        /// <summary>The file exists and says <paramref name="expected"/>, whatever line endings either of them has.</summary>
        public static bool Matches(string path, string expected) => File.Exists(path) && Read(path) == Normalize(expected);

        /// <inheritdoc cref="Matches(string, string)"/>
        public static bool Matches(string path, byte[] expected) => Matches(path, Encoding.UTF8.GetString(expected).TrimStart('\uFEFF'));

        /// <summary>The text with LF line endings.</summary>
        public static string Normalize(string text) => text.Replace("\r\n", "\n");
    }
}