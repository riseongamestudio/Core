#Connectivity

[← RiseOn.Core.Network](../../README.md)

Check whether the device has a network, and whether it can access the real internet or not.

## How to use

 ```csharp
using RiseOn.Core.Network;

if (!Connectivity.IsNetworkReachable) {
    // Machine has no connection: ignore request, report offline
}

bool online = await Connectivity.HasNetworkAsync();
``` 

## How HasNetworkAsync works

Send in parallel to `connectivitycheck.gstatic.com/generate_204` ,
 `www.google.com/generate_204` and `cp.cloudflare.com/generate_204`, these
Android, Chrome and Cloudflare endpoints are used to test connectivity. Which returns
204 first, return `true` and cancel the remaining requests.

- Wifi forced login (hotel, cafe) returns login page instead of 204,
  should be counted as no internet.
- If you run out of `timeoutSeconds` but don't have 204 yet, return `false`, no error will be thrown.
- Cancel throw token `OperationCanceledException` ; Invalid timeout throws `ArgumentOutOfRangeException` .
- On WebGL, the browser does not allow reading the response of `generate_204` , so replace it with
   `www.cloudflare.com/cdn-cgi/trace`, `1.1.1.1/cdn-cgi/trace` and `timeapi.io`, are
  endpoints that allow reading (CORS). If there is an answer, it means having internet; must call from
  main thread.

A caller transmitting a non-positive, NaN, or infinite timeout will receive `ArgumentOutOfRangeException` .
Failure of probe returns `false` ; destroy throw token `OperationCanceledException` .
