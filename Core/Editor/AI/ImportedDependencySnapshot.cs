using System;
using System.Linq;

namespace RiseOn.Core.Editor {
    // Processing changes are cache invalidations. Dependency changes additionally
    // invalidate the capture in flight, even when two observed hashes match.
    internal sealed class ImportedDependencySnapshot {
        const int MaximumCollections = 4;
        string scope, invalidation, processing, value;
        string[] paths;

        internal string Get(Func<string> readScope, Func<string> readInvalidation,
            Func<string> readProcessing, Func<string[]> readPaths, Func<string, string> read) {
            var initialScope = readScope();
            var initialInvalidation = readInvalidation();
            var initialProcessing = readProcessing();
            if (value != null && scope == initialScope && invalidation == initialInvalidation && processing == initialProcessing
                && paths.SequenceEqual(readPaths(), StringComparer.Ordinal)
                && initialScope == readScope() && initialInvalidation == readInvalidation() && initialProcessing == readProcessing()) return value;

            // Never use an older cached value when a new collection fails.
            Clear();
            string previousScope = null, previousInvalidation = null, previousValue = null;
            string[] previousPaths = null;
            int scopeChanges = 0, dependencyChanges = 0, pathChanges = 0, processingChanges = 0;
            for (int attempt = 0; attempt < MaximumCollections; attempt++) {
                var beforeScope = readScope();
                var beforeInvalidation = readInvalidation();
                var beforeProcessing = readProcessing();
                var nextPaths = (string[])readPaths().Clone();
                var nextValue = string.Join("\n", nextPaths.Select(read));
                var afterPaths = readPaths();
                var afterScope = readScope();
                var afterInvalidation = readInvalidation();
                var afterProcessing = readProcessing();
                var changedPaths = !nextPaths.SequenceEqual(afterPaths, StringComparer.Ordinal);
                if (beforeScope != afterScope) scopeChanges++;
                if (beforeInvalidation != afterInvalidation) dependencyChanges++;
                if (changedPaths) pathChanges++;
                if (beforeProcessing != afterProcessing) processingChanges++;
                if (beforeScope != afterScope || beforeInvalidation != afterInvalidation || changedPaths) {
                    previousScope = previousInvalidation = previousValue = null; previousPaths = null;
                    continue;
                }
                if (beforeProcessing == afterProcessing) {
                    scope = afterScope; invalidation = afterInvalidation; processing = afterProcessing; paths = nextPaths; value = nextValue;
                    return nextValue;
                }
                // Unrelated/lazy artifact processing can advance in every pass.
                // Require two complete equal views within the SAME dependency
                // generation; do not make this result reusable as a cache entry.
                if (previousPaths != null && previousScope == afterScope && previousInvalidation == afterInvalidation && previousValue == nextValue
                    && previousPaths.SequenceEqual(nextPaths, StringComparer.Ordinal)) return nextValue;
                previousScope = afterScope; previousInvalidation = afterInvalidation; previousPaths = nextPaths; previousValue = nextValue;
            }
            throw new InvalidOperationException("Imported dependencies changed while collecting the revision; retry after import completes. " +
                $"Changed scans: scope={scopeChanges}, dependencies={dependencyChanges}, paths={pathChanges}, processing={processingChanges}.");
        }
        internal void Clear() { scope = invalidation = processing = value = null; paths = null; }
    }
}