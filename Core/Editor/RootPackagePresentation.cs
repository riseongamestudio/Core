using System;
using System.Linq;

namespace RiseOn.Core.Editor {
    internal static class RootPackagePresentation {
        // A registry refresh can remove the explicitly selected version.
        internal static RootCatalogVersion SelectedVersion(RootCatalogPackage package, string selection) =>
            package.Versions.FirstOrDefault(x => string.Equals(x.Version, selection, StringComparison.Ordinal)) ?? package.Latest;
    }
}