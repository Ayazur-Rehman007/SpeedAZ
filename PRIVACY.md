# Privacy

No analytics, advertising, cloud sync, account or packet payload capture. The desktop reads local routing and adapter information. Settings, selected adapter identifiers, optional ping target, placement, check timestamps and aggregate byte totals are local to your Windows profile. Data under %LOCALAPPDATA%\SpeedAZ is not encrypted by the app. Startup uses a current-user Run entry.

ICMP probes default to the selected gateway. A custom target may involve DNS and external traffic. Checks for updates are manual unless enabled. They contact GitHub with a fixed application user agent and ordinary HTTP headers. GitHub and its download infrastructure can see the requesting IP and time. No device identifier, usage history or settings are uploaded. Website badges may be served by GitHub and Shields.io independently of the app.

To disable outbound app probes, turn off ICMP and automatic checks and avoid manual checks. See [removal instructions](docs/UNINSTALLATION.md).

**Usage → Export CSV** writes local dates and exact download and upload byte counts for the selected period to the file you choose. Anyone with file access can read it. Uninstalling SpeedAZ or changing history retention leaves exported files in place. Delete exports separately if needed.
