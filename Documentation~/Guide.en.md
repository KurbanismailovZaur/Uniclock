# Uniclock (English)

Uniclock keeps Unity timers running when the app is closed. Store a UTC deadline for a cooldown, compare local dates for a daily reward, and measure play time separately.

> The clock starts automatically. Network traffic starts only when you call `StartNetworkSync()`. If you already have a game server, supply its UTC with `SetServerTime()`.

[Notion](https://app.notion.com/p/mashabela/Uniclock-43fb35befbee80fa9331e8bd6ac59b49) · [GitHub](https://github.com/KurbanismailovZaur/Uniclock) · [OpenUPM](https://openupm.com/packages/com.codomaster.uniclock/)

## Getting started

### Why Uniclock?

A life takes 20 minutes to recover. The player closes the game, moves the phone clock forward by two hours and reopens it four minutes later without a connection. With a saved clock checkpoint, the game sees four minutes of progress. The next life is still 16 minutes away.

#### Two different questions

Use `Uniclock.UtcNow` to find out whether a deadline has passed. Use `Uniclock.SessionDuration` to find out how much time the player spent in the game. A background pause advances the first clock and pauses the second when Unity delivers `OnApplicationPause(true)`.

#### What you control

Start with local timing, supply UTC from your own backend, or opt into periodic HTTPS checks. You can compare the phone clock against the estimate with `DeviceOffset`. A positive value means the device is ahead.

> A local clock can limit rewards from changing the device date. Enforce purchases and competitive rewards on your server. Clearing application data, editing local storage and manipulating the runtime are outside this model.

### Installation through OpenUPM

Use Unity 6 or later. The runtime depends only on Unity’s built-in `com.unity.modules.unitywebrequest` module. It runs on the main thread. The examples use the `Codomaster` namespace.

#### OpenUPM CLI

From the project directory, run the following command and let Unity resolve the package.

```sh
openupm add com.codomaster.uniclock@1.0.0
```

#### Package Manager

1. Open **Edit → Project Settings → Package Manager**. Add the scoped registry `https://package.openupm.com` with the scope `com.codomaster.uniclock`.
2. In Package Manager, install `com.codomaster.uniclock` by name at version `1.0.0`.
3. If you use assembly definitions, add `Uniclock` to your assembly references.

#### Git alternative

Use **Install package from git URL** with the following tag. Choose just one installation method.

```text
https://github.com/KurbanismailovZaur/Uniclock.git#v1.0.0
```

#### Check the installation

Add this script to an empty GameObject and enter Play Mode. The console prints a UTC timestamp and a clock origin. No network request is needed.

```csharp
using Codomaster;
using UnityEngine;

public sealed class ClockCheck : MonoBehaviour
{
    private void Start() =>
        Debug.Log($"{Uniclock.UtcNow:O} ({Uniclock.Origin})");
}
```

## Using the clock

### 1.1 Cooldowns and lives

Save the deadline once when the player spends a life. On reopening the game, subtract the current UTC value from that deadline. A frame counter cannot measure time while the app is closed.

```csharp
using System;
using Codomaster;

public static class Cooldown
{
    public static long Start() =>
        Uniclock.UtcNow.AddMinutes(20).Ticks;

    public static TimeSpan Remaining(long deadline)
    {
        long left = deadline - Uniclock.UtcNow.Ticks;
        return TimeSpan.FromTicks(Math.Max(0, left));
    }
}
```

Store `Cooldown.Start()` in the profile. Use `Cooldown.Remaining(deadline)` whenever the screen opens or a tick arrives. Grant the life only once, then clear the deadline in the same save operation.

#### Restoring a whole queue

If three lives are missing and one takes 20 minutes, 47 elapsed minutes restore two lives. Move the start of the queue forward by 40 minutes. Seven minutes still count toward the third life.

> `DateTime.Ticks` counts 100 ns units from year 1. `UnixTime` counts whole seconds since 1970 UTC. Keep both sides of a comparison in the same units.

### 1.2 Daily rewards at local midnight

Compare calendar dates to make the next reward available at midnight. Adding 24 hours would move the reset to the hour of the last claim and can also give unexpected results around daylight saving transitions.

```csharp
using System;
using System.Globalization;
using Codomaster;

public static class DailyReward
{
    public static bool TryClaim(ref string lastDay)
    {
        const string format = "yyyy-MM-dd";
        var today = Uniclock.Today;
        if (!string.IsNullOrEmpty(lastDay) &&
            (!DateTime.TryParseExact(lastDay, format,
                CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var previous) || previous >= today))
            return false;

        lastDay = today.ToString(format, CultureInfo.InvariantCulture);
        return true;
    }
}
```

Treat an empty string as the first claim. On success, grant the reward and save the new date together. An invalid or future date blocks a duplicate claim. Repair malformed values through your profile migration.

#### Which midnight?

`Today` projects UTC into the current device time zone. Switching time zones can move the date. If all players should reset simultaneously, compare `Uniclock.UtcNow.Date` or use a server-defined day. The format `yyyy-MM-dd` is independent of the interface language.

### 1.3 Ticks and active play time

`Tick` delivers whole seconds of active time at most once per frame. A long frame can produce a single event covering several seconds. Fractional time carries over. Refresh the view immediately, then subscribe while it is visible.

```csharp
using System;
using Codomaster;
using UnityEngine;

public sealed class ClockDisplay : MonoBehaviour
{
    private void OnEnable()
    {
        Uniclock.Tick += Refresh;
        Refresh(TimeSpan.Zero);
    }

    private void OnDisable() => Uniclock.Tick -= Refresh;

    private void Refresh(TimeSpan elapsed)
    {
        Debug.Log(Uniclock.SessionDuration);
    }
}
```

`SessionDuration` measures the current run. `TotalPlayed` adds previously saved play time. Neither depends on UTC corrections or `Time.timeScale`. Setting the simulation speed to zero keeps the counters running.

During an application pause, active time stops and a pending network request is cancelled. On returning, the next frame uses the elapsed counter for UTC. Recompute any deadline from `UtcNow`, since `Tick` excludes the paused interval.

## Offline and online time

### 2.1 Offline restarts and clock changes

Uniclock saves UTC and the operating system’s elapsed time since boot together. At the next launch it adds the change in the elapsed counter to the saved UTC. Moving the phone clock forward or backward while the game is closed does not change this interval.

#### A worked example

- Saved UTC is 12:00. The device has been running for 5 hours.
- At the next launch the counter reads 5 hours and 4 minutes. The device date now says tomorrow.
- The restored UTC is 12:04 on the original day. `Origin` is `Restored`. The game can keep working offline.

#### Limits of the estimate

On the very first launch with no checkpoint, the initial calendar date comes from the device. `HasReference` remains false until the game accepts a network or server time. A subsequent offline launch can use the saved estimate even before that first synchronization.

If the counter is smaller than the saved value, Uniclock adds only the time measured since the new boot. The shutdown interval is unknown. A reboot with a larger counter is indistinguishable from continuous uptime and can undercount elapsed time. With no comparable counter, Uniclock resumes from saved UTC and counts only the current process.

#### Platforms and storage

Android and Linux use `CLOCK_BOOTTIME`. iOS and macOS use `CLOCK_MONOTONIC_RAW`. Windows uses `GetTickCount64`. Other targets use `Stopwatch` within the process. On iOS review your final privacy manifest for system boot time used for timers and for preference storage.

One `PlayerPrefs` record holds a checkpoint and cumulative play time. It is updated in memory about once a minute and flushed on the first launch, detected reboot, import, synchronization, pause and shutdown. Forced termination can lose recent active time.

> For migration call `TryRestore(utc, uptime)` on the first run with a UTC timestamp and the device uptime measured at that same instant. Check the boolean result. It refuses to overwrite a restored or synchronized clock.

### 2.2 Network and server time

#### Periodic checks

Give one long-lived object ownership of synchronization. The following component starts checks when enabled and cancels them when disabled. You do not need a component to read local time.

```csharp
using Codomaster;
using UnityEngine;

public sealed class GameClock : MonoBehaviour
{
    private void OnEnable() => Uniclock.StartNetworkSync();
    private void OnDisable() => Uniclock.StopNetworkSync();
}
```

With no arguments, `StartNetworkSync()` sends HTTPS HEAD requests in order to `https://www.google.com/generate_204`, `https://www.cloudflare.com/` and `https://www.apple.com/`. The remote hosts receive ordinary connection data such as the client IP address. Review endpoint suitability for your product or pass your own HTTPS URLs on at least two distinct hosts.

Uniclock compares the offsets between each response’s `Date` header and the elapsed counter, allowing half of the round trip for transit. It stops after two offsets agree within five seconds. Redirects, non-2xx responses, positive `Age` headers, malformed dates and round trips over five seconds are rejected.

A successful check schedules the next one in 30 minutes. On failure, the local clock continues. Retries start at 30 seconds and double up to 15 minutes. `RequestSync()` asks for a check on the next active frame when polling is enabled. It does not duplicate an active request.

#### Your own backend

Call `Uniclock.SetServerTime(serverUtc)` with a UTC `DateTime` at or after the Unix epoch. This stops polling and applies the supplied value immediately. Account for transport delay before calling. Starting network checks again explicitly lets them replace that time.

#### Correcting the first estimate

UTC can move forward or backward. `FirstReference` receives the previous and new UTC when an unverified clock first gets a reference. If a duration started before synchronization, add the difference to its deadline to preserve the remaining duration. When the calendar day changes during this correction, reconcile already claimed rewards before saving.

> `HasReference` records the origin of the estimate. A restored reference may be old. Use `LastSyncUtc` to require a fresh successful check in the current run. For high-value actions, verify eligibility with the server.

## Reference

### 3.1 API

Add `using Codomaster;` and use the static `Uniclock` class on Unity’s main thread. The runtime restores the clock before the splash screen and creates its driver before the first scene. In Edit Mode outside the running game, calendar reads use the system clock.

#### Calendar

- `UtcNow`, `Now`, `Today` return `DateTime` values for UTC, local time and local midnight.
- `UnixTime` returns `long` seconds from 1970-01-01 UTC.
- `ProtectionEnabled` defaults to true. False exposes the system calendar for debugging. It does not stop elapsed time, persistence or network checks.
- `Origin` returns `ClockOrigin.Device`, `Restored`, `Reboot`, `Network` or `Server`. `DeviceOffset` is system UTC minus the returned UTC.

#### Intervals and events

- `SessionDuration` and `TotalPlayed` return active time as `TimeSpan`.
- `Tick` is `Action<TimeSpan>`. `FirstReference` is `Action<DateTime, DateTime>` with old and new UTC. Remove listeners when the owner stops.

#### Synchronization

- `StartNetworkSync(params string[] urls)`, `RequestSync()` and `StopNetworkSync()` manage polling. `NetworkSyncEnabled` and `IsSyncing` distinguish a schedule from an in-flight request.
- `SetServerTime(DateTime utc)` applies a server value. `TryRestore(DateTime utc, TimeSpan uptime)` imports a previous checkpoint once and returns `bool`.
- `HasReference` indicates a network or server reference, including restored ones. `LastSyncUtc` is a nullable `DateTime` for the latest successful update in this run. `LastSyncFailure` describes the last failed polling cycle and clears on success or stopping.

### 3.2 Testing and performance

#### Run the package tests

Install Unity Test Framework. Add `com.codomaster.uniclock` to the top-level `testables` array of `Packages/manifest.json`. In Test Runner run `Uniclock.Editor.Tests` in Edit Mode and `Uniclock.Runtime.Tests` in Play Mode. The package tests require no live endpoint.

Version 1.0.0 was checked in Unity 6000.7.0f1 on Windows with 39 Edit Mode cases and 7 Play Mode tests. Additional checks covered HTTPS synchronization, pre-scene reads and relaunch. A minimal IL2CPP consumer built for Android ARM64 and exported an iOS Xcode project. Native iOS compilation and physical devices were outside this run.

#### Cost of reading UTC

Read the OS counter and add the measured interval to an in-memory timestamp. Reading `UtcNow` does not load or parse a `PlayerPrefs` value. In a Windows Editor Play Mode run, nine alternating batches of 100,000 reads after warm-up had a median of 9.94 ms per batch. The current thread allocated 0 managed bytes in the measured loops. Measure on your target device before budgeting frame time.

#### Repeat on a device

1. Start a 20-minute timer and close the app. Disable the network and move the date forward a day.
2. Reopen after four real minutes. Expect about 16 minutes left. Move the date backward and reopen. Check that the reward is still pending.
3. Test device sleep, a reboot, and switching the network back on. Check `Origin`, `DeviceOffset` and the remaining time. Restore automatic date and time after testing.
