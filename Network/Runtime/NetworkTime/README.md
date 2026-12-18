# NetworkTime

[← RiseOn.Core.Network](../../README.md)

Get the current time from the network, regardless of the device's clock. Used for places
Players can adjust the computer time to cheat: rewards by day, cooldown time, events
limited event.

## How to use

 ```csharp
using RiseOn.Core.Network;

DateTime utcNow = await NetworkTime.NowAsync();
DateTime utcNow = await NetworkTime.NowAsync(timeoutSeconds: 5f, cancellationToken: token);
``` 

- Returns `DateTime` with `Kind` as `Utc` . If you need local time, change it automatically, for example
   `utcNow.ToLocalTime()` .
- When `timeoutSeconds` runs out (default 2 seconds) and no source answers, throw it
   `TimeoutException` .  `Message` lists the error of each attempt, `InnerException` is
   `AggregateException` contains original errors.
- If you cancel `cancellationToken`, throw `OperationCanceledException`.
- `timeoutSeconds` is not positive or finite then throw
   `ArgumentOutOfRangeException` at the time of calling.

## How to get time

Each round tries in turn:

1. **NTP** over UDP port 123: `time.google.com` , `time.cloudflare.com` ,
    `pool.ntp.org` , `time.windows.com` . Each server maximum 350 ms, to be exact
   milliseconds.
2. **Header `Date` ** of HTTPS response: `www.google.com/generate_204` ,
    `www.cloudflare.com/cdn-cgi/trace` . Each time up to 600 ms, accurate to the second.
   Used when the network blocks UDP, like some corporate or school wifi.

At the end of a round, if there are no results, rest for 50 ms and then try again from the beginning until the end
time. The IP address of each NTP server is remembered after the first DNS resolution.

The return time does not subtract the time it takes for the packet to return, usually a few tens of milliseconds. Enough for
Game logic, not used for precise synchronization.

## Platform

Runs on Editor, Android, iOS, desktop and WebGL. Browsers don't have UDP so
WebGL abandons NTP, reads time from `ts=` in Cloudflare's `cdn-cgi/trace`
( `www.cloudflare.com` , `1.1.1.1` ), backup with `dateTime` of `timeapi.io` , then
plus half the return travel time. On WebGL, it must be called from the main thread.
