using System;
using System.Threading;
using System.Threading.Tasks;

namespace RiseOn.Core.Editor {
    /// <summary>Read-only catalog discovery shared by package preparation; no UPM request or manifest writes.</summary>
    internal static class PackageCatalogMetadata {
        internal static async Task<RootCatalogSourceResult> ReadAsync() {
            var completion = new TaskCompletionSource<RootCatalogSourceResult>();
            using var timeout = new CancellationTokenSource();
            using var request = new RootRiseOnRegistrySource().Start(Array.Empty<RootCatalogInstalledPackage>(), result => completion.TrySetResult(result));
            var deadline = Task.Delay(TimeSpan.FromSeconds(RootRiseOnRegistrySource.MaxSeconds + 1), timeout.Token);
            if (await Task.WhenAny(completion.Task, deadline) != completion.Task) {
                request.Cancel();
                throw new ArgumentException("Catalog metadata timed out. No install was started.");
            }
            timeout.Cancel();
            var result = await completion.Task;
            if (result == null || result.Truncated || !string.IsNullOrEmpty(result.Error))
                throw new ArgumentException("Catalog metadata is incomplete. No install was started. " + result?.Error);
            return result;
        }
    }
}