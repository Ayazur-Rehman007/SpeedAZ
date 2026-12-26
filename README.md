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
Select one active non-loopback interface. The first in alphabetical order is selected initially and if the selection disappears. The always-on-top widget shares the dashboard selection. IP Helper GetIfEntry2 supplies cumulative inbound and outbound octets. SpeedAZ divides differences by monotonic elapsed seconds, sampling about once per second. KiB and MiB use powers of 1024. A dash means no valid interval yet. Counter decreases, read failures and intervals over five seconds interrupt the series.

Counts include local traffic and may include link overhead. VPN and virtual adapters can represent overlapping traffic. Driver accounting, scheduling and polling latency affect results. Short bursts are averaged. No payload inspection, telemetry, cloud uploads or history storage in this preview. Application attribution and distribution are pending.
