# Connectivity

[← RiseOn.Core.Network](../../README.md)

Check if the device has a network, and can access the real internet or not.

## Usage

```csharp
using Cysharp.Threading.Tasks;
using RiseOn.Core.Network;

public sealed class OnlineExample  {
    public static async UniTask<bool> IsOnlineAsync() {
        if (!Connectivity.IsNetworkReachable) return false;   // no connection: skip the request, report offline
        return await Connectivity.HasNetworkAsync();
    }
}
```

## HasNetworkAsync work?

Send in parallel to `connectivitycheck.gstatic.com/generate_204`, `www.google.com/generate_204` and `cp.cloudflare.com/generate_204`, these Android, Chrome and Cloudflare endpoint used to test connectivity. Which returns 204 first, return `true` and cancel the remaining requests.

- Wifi forced login (hotel, cafe) returns login page instead of 204, should be counted as no internet.
- If you run out of `timeoutSeconds` but don't have 204 yet, return `false`, no error thrown.
- Cancel throw token `OperationCanceledException`; Invalid timeout throws `ArgumentOutOfRangeException`.
- On WebGL, the browser does not allow reading the response of `generate_204`, so it uses `www.cloudflare.com/cdn-cgi/trace`, `1.1.1.1/cdn-cgi/trace` and `timeapi.io`, which are readable endpoints (CORS). If there is an answer, it means having internet; must call from main thread.

Caller transmitting a non-positive, NaN or infinite timeout will receive `ArgumentOutOfRangeException`. Failure of return probe `false`; cancel throw token `OperationCanceledException`.
