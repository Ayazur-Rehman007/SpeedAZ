<img src="assets/branding/speedaz.png" width="76" alt="SpeedAZ signal logo">

# SpeedAZ
Free and open-source Windows network monitoring with real-time bandwidth tracking and analytics.

## Development
Use Windows with the .NET 10 SDK specified in global.json and the desktop workload.

```powershell
dotnet restore SpeedAZ.sln
dotnet build SpeedAZ.sln -c Release --no-restore
dotnet test SpeedAZ.sln -c Release --no-build
dotnet run --project src/SpeedAZ.App -c Release --no-build
```

Target platforms are Windows 10 and 11 x64 with a compatible .NET 10 Desktop Runtime. Windows editions and builds require validation. Linux can cross-build but cannot run WPF or IP Helper. See [roadmap](ROADMAP.md) and [Apache 2.0 license](LICENSE).

## Live monitoring preview
The first active non-loopback interface in alphabetical order is selected initially. Choose the intended adapter in the dashboard. It stays selected through outages. The widget shares the selection. Rates use decimal Mbps or B/s. Today and session totals use decimal MB and GB. A dash indicates insufficient data. A measured idle interval can be zero.

Optional environment variables read at launch:

| Variable | Default | Accepted range |
|---|---:|---:|
| SPEEDAZ_INTERVAL_MS | 1000 | 250–4000 |
| SPEEDAZ_RETENTION_DAYS | 90 | 1–3650 |

Invalid settings use the defaults. Retention includes today. Shortening it removes older rows at the next successful flush. Local history is stored unencrypted under `%LOCALAPPDATA%\SpeedAZ\usage.db`. Close all instances before clearing that directory to erase history. No telemetry, accounts, payload inspection or uploads. No elevation or driver installation is needed.

Only measured intervals count. Missing intervals, time offline and unflushed data after an abrupt exit can reduce totals. Interface traffic includes LAN traffic and can differ from application payload and ISP billing. See [architecture and Windows validation](ARCHITECTURE.md).

## Windows x64 internal alpha
Sign in to GitHub and open the successful SpeedAZ Windows packages run. Download the setup executable or portable ZIP and SHA256SUMS.txt within three days. Compare the corresponding SHA-256 value using PowerShell `Get-FileHash .\filename -Algorithm SHA256`. Stop if it differs. These alpha files are unsigned and Windows security controls may block them. Checksums verify integrity only.

Run setup as your normal user, or extract the entire ZIP to a fresh folder and open SpeedAZ.exe. Both include the runtime. Close SpeedAZ before installing over an existing copy. Uninstall via Settings → Apps. Both formats share the same local history and retain it after removal. Portable means no installation, with data still stored under your Windows profile.

Target Windows 11 x64 or a compatible serviced Windows 10 x64 edition with .NET 10 support. Setup rejects builds older than 17763. No support claim for every Windows 10 build, ARM or 32-bit Windows. Test interactive wizard and shortcuts, standard-user permissions, DPI, real transfers, upgrade from a previous version and removal on actual target systems before release.

The workflow runs on packaging branch pushes and supports manual dispatch once present on the default branch. It compiles with checksum-pinned Inno Setup 6.7.4. No GitHub release is created.
