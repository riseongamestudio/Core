using System.Net.Http;

namespace RiseOn.Core.Network {
    internal static class NetworkHttp {
        /// <summary>
        /// One client for the whole assembly: <see cref="HttpClient"/> is meant to be reused, not created per request.
        /// </summary>
        internal static readonly HttpClient client = new();
    }
}