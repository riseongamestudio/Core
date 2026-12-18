using System.Text.RegularExpressions;

namespace RiseOn.Core.Editor {
    /// <summary>Strict semantic-version checks for optional package major ranges.</summary>
    public static class PackageVersionRange {
        private const string Number = @"(?:0|[1-9][0-9]*)";
        private const string PrereleaseId = @"(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)";
        private static readonly Regex semanticVersion = new(
            @"\A(" + Number + @")\.(" + Number + @")\.(" + Number + @")(-" + PrereleaseId +
            @"(?:\." + PrereleaseId + @")*)?(\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z");

        internal static bool IsExactVersion(string version) => version != null && semanticVersion.IsMatch(version);

        /// <summary>
        /// Checks [minimumInclusive.0.0, maximumExclusive.0.0) with an exclusive major fence.
        /// The minimum's .0.0 prereleases and all versions of the maximum major are excluded.
        /// Later prereleases inside the admitted majors and valid build metadata are accepted.
        /// Invalid SemVer text or invalid bounds return false; the input is never trimmed.
        /// </summary>
        public static bool SupportsMajor(string version, int minimumInclusive, int maximumExclusive) {
            if (version == null || minimumInclusive < 0 || maximumExclusive <= minimumInclusive) return false;
            var match = semanticVersion.Match(version);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out var major) || major < minimumInclusive || major >= maximumExclusive) return false;
            return !(major == minimumInclusive && match.Groups[2].Value == "0" && match.Groups[3].Value == "0" && match.Groups[4].Success);
        }
    }
}