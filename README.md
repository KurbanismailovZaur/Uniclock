# Uniclock

Uniclock is a Unity 6 clock for cooldowns, daily rewards and play time. When the game closes, it saves UTC together with device uptime. If a player moves the phone clock forward two hours and returns offline four minutes later on the same boot, the cooldown advances by four minutes.

[OpenUPM](https://openupm.com/packages/com.codomaster.uniclock/) · [Notion documentation](https://app.notion.com/p/mashabela/Uniclock-43fb35befbee80fa9331e8bd6ac59b49) · [Changelog](CHANGELOG.md) · [MIT license](LICENSE.md)

## Documentation

| Language | Notion (workspace access) | Public guide and API |
| --- | --- | --- |
| English | [Uniclock 1.0.0](https://app.notion.com/p/Uniclock-English-43fb35befbee81a9bf74ea7cf2bced7d) | [English guide](https://github.com/KurbanismailovZaur/Uniclock/blob/v1.0.0/Documentation~/Guide.en.md) |
| Русский | [Uniclock 1.0.0](https://app.notion.com/p/Uniclock-43fb35befbee81a4a526e3b8502103c8) | [Руководство на русском](https://github.com/KurbanismailovZaur/Uniclock/blob/v1.0.0/Documentation~/Guide.ru.md) |

## Install

```sh
openupm add com.codomaster.uniclock@1.0.0
```

Alternatively, install the Git URL `https://github.com/KurbanismailovZaur/Uniclock.git#v1.0.0` in Package Manager. If you use assembly definitions, add a reference to `Uniclock`. The only package dependency is Unity's built-in UnityWebRequest module.

## Start a cooldown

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

Save the deadline in the player profile and clear it together with the reward. Use `Uniclock.Today` for local dates and `Uniclock.SessionDuration` for active play time. Read the API on Unity's main thread.

## Choose a time source

- Local timing starts automatically. On the first run without a checkpoint, the initial date comes from the device. Across detected reboots the clock can undercount elapsed time. It does not award an unknown interval based on a changed system date.
- Call `Uniclock.SetServerTime(utc)` to use your backend, or opt into periodic checks with `Uniclock.StartNetworkSync()`. By default this sends HTTPS HEAD requests to Google, Cloudflare and, if needed, Apple. You can pass your own HTTPS endpoints on distinct hosts.
- `Uniclock.HasReference` indicates whether the estimate has a network or server reference. Use `FirstReference` to reconcile existing timers when the first correction changes UTC. A local checkpoint is editable. Validate high-value actions on your server.

## Tests

With Unity Test Framework installed, add `com.codomaster.uniclock` to the project's `testables` array. Run `Uniclock.Editor.Tests` in Edit Mode and `Uniclock.Runtime.Tests` in Play Mode.
