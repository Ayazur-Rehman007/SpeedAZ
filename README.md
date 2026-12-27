<div align="center">
<img src="assets/branding/speedaz.png" width="88" alt="SpeedAZ">
<h1>SpeedAZ</h1>
<p><strong>See your network speed without leaving your work.</strong></p>
<p>Free, open-source network monitoring for Windows 11 and compatible Windows 10 x64 systems.</p>

[![Download for Windows · Release status](https://img.shields.io/badge/Download_for_Windows-Release_status-0D766E?style=for-the-badge&logo=windows)](https://github.com/Ayazur-Rehman007/SpeedAZ/releases)

**Alpha testing · No public installer has been published yet.** The button opens the official releases page. See [installation options](docs/INSTALLATION.md) for testing and source builds.

[![Published version](https://img.shields.io/github/v/release/Ayazur-Rehman007/SpeedAZ?include_prereleases&label=published)](https://github.com/Ayazur-Rehman007/SpeedAZ/releases)
[![Windows CI](https://github.com/Ayazur-Rehman007/SpeedAZ/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/Ayazur-Rehman007/SpeedAZ/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/license-Apache--2.0-2563eb)](LICENSE)
[![Downloads](https://img.shields.io/github/downloads/Ayazur-Rehman007/SpeedAZ/total)](https://github.com/Ayazur-Rehman007/SpeedAZ/releases)
</div>

SpeedAZ shows what your active network adapter is sending and receiving, tracks observed usage across restarts and checks connection quality. Keep a compact meter near the taskbar or open the dashboard to investigate a change. No account, ads, telemetry, driver or background service.

![SpeedAZ light dashboard running on a Windows test machine](docs/images/light.png)

<details><summary>Dark appearance</summary>

![SpeedAZ dark dashboard](docs/images/dark.png)

</details>

![Compact speed meter showing download, upload and optional ping status](docs/images/widget.png)

<details><summary>Usage and settings</summary>

![Recorded daily traffic with CSV export](docs/images/usage.png)

![Settings with automatic switches and advanced controls](docs/images/settings.png)

</details>

These are real captures of 0.4.0-alpha from a Windows test runner. The chart fills as the app collects samples. A gateway can ignore ping requests even while traffic is flowing.

## Get started

1. Choose the **x64 installer** under Assets on the [official releases page](https://github.com/Ayazur-Rehman007/SpeedAZ/releases) once a build is published. Verify its checksum, then run setup as your normal user.
2. For portable use, extract the entire ZIP into a fresh folder and open **SpeedAZ.exe**. Both packages include .NET 10 and share the current user's data.
3. Leave selection on Automatic or choose one interface under **Settings → Advanced**. The first reading needs two valid samples.
4. Close the dashboard to keep monitoring. Double-click the tray icon to return. Right-click it to pause, check for updates or exit.

[Install](docs/INSTALLATION.md) · [Update](docs/UPDATING.md) · [Uninstall](docs/UNINSTALLATION.md) · [Changes](CHANGELOG.md)

## On your desktop

- **Overview** shows download, upload, a 60-second graph, daily and session consumption, and rolling ICMP quality.
- **Taskbar meter** stays in the work area. Right-click to switch to a draggable widget. Adjust opacity, font size, layout, locking, screen, offsets and fullscreen hiding in Settings.
- **Appearance** offers light, dark and Windows system themes. Window position, widget placement and startup preferences persist locally.
- **Usage** shows recorded days for today, this week (Monday onwards), this month or a custom range. Refresh to include new readings. Export daily byte counts to CSV. Missing days are omitted. Application attribution remains planned.
- **Software Updates** checks GitHub Releases on demand. Optional daily checks are disabled initially. Choose Stable or include prereleases.

## Accuracy and privacy

SpeedAZ reads 64-bit Windows IP Helper counters and divides byte changes by actual monotonic elapsed time. It counts one routed interface at a time to reduce VPN double counting. Other routes can be missed. LAN traffic and protocol overhead count. Invalid intervals, resets and adapter switches break continuity. A dash means unavailable. Data while paused, closed or offline cannot be reconstructed. These figures are unsuitable for ISP billing.

The default latency target is the selected gateway. Disable probes or choose a custom address in Settings. Updates use HTTPS. Activity history stays on this PC. Read [Privacy](PRIVACY.md), [Security](SECURITY.md) and the [measurement methodology](ARCHITECTURE.md).

## Questions

**Why is the meter above the taskbar?** It is a floating window. SpeedAZ does not inject code into Explorer. It can hide when the dashboard occupies the available space.

**Why are my speeds different from a speed test?** This is observed traffic, including other programs, measured over successive intervals. It does not generate a speed-test transfer. Select bytes or bits per second in Settings. Eight bits equal one byte.

**How do I upgrade or remove it?** Use **Settings → Software Updates** for installed copies. Portable users extract into a new folder. Use **Windows Settings → Apps** to uninstall. History and preferences are kept unless you opt into deletion.

**Where do I report a problem?** [Open an issue](https://github.com/Ayazur-Rehman007/SpeedAZ/issues/new/choose) with Windows build, app version and reproduction steps. Redact personal information. Use [private reporting](SECURITY.md) for security issues.

## Development

See [Contributing](CONTRIBUTING.md), [architecture](docs/ARCHITECTURE.md), [roadmap](ROADMAP.md), [release process](docs/RELEASING.md) and [community guidelines](CODE_OF_CONDUCT.md). SpeedAZ is licensed under [Apache 2.0](LICENSE).
