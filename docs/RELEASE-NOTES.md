## SpeedAZ 0.4.0-alpha

Early testing build for Windows 11 x64 and compatible, serviced Windows 10 x64 systems (build 17763 or later). Includes the .NET 10 desktop runtime. No administrator rights required.

- **Installer** — download SpeedAZ-Setup-win-x64.exe. Keep the existing location to upgrade in place. Exit from the tray first if setup cannot stop the app.
- **Portable** — extract SpeedAZ-Portable-win-x64.zip into a new folder and run SpeedAZ.exe. Both packages share local usage history.
- Check the SHA-256 of the downloaded file against SHA256SUMS.txt before opening. Unsigned builds may trigger SmartScreen. Do not disable Windows protection.
- Software Updates supports manual and optional daily checks. Choose the prerelease channel to receive alpha builds.

### Known issues

Only observed traffic on one selected adapter counts. VPN split routing may require manual selection. ICMP can be blocked. Application attribution is pending. Usage supports date ranges and CSV export. Back up %LOCALAPPDATA%\SpeedAZ before upgrading. No automatic rollback.

See CHANGELOG.md and the CycloneDX package inventory attached to this release.
