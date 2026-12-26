# Install SpeedAZ

Use a standard account on Windows 11 x64 or a serviced Windows 10 x64 build compatible with .NET 10. The setup floor is build 17763. Compatibility with every Windows edition is unverified. No separate runtime or SDK is needed for packaged copies. ARM and 32-bit targets are untested.

No public release exists yet. Internal alpha artifacts are temporary and require GitHub sign-in. Developers can [build from source](../CONTRIBUTING.md). Once approved, the [release list](https://github.com/Ayazur-Rehman007/SpeedAZ/releases) will offer public downloads without a GitHub account. Alpha, beta and rc builds are prereleases.

Download SpeedAZ-Setup-win-x64.exe or SpeedAZ-Portable-win-x64.zip together with SHA256SUMS.txt. From the download folder run the corresponding PowerShell command.

```powershell
Get-FileHash .\SpeedAZ-Setup-win-x64.exe -Algorithm SHA256
Get-FileHash .\SpeedAZ-Portable-win-x64.zip -Algorithm SHA256
```

Compare the complete hash with the matching filename. Stop on mismatch. Keep Windows protections enabled. Run setup, select the optional desktop shortcut and launch from Start. The default location is %LOCALAPPDATA%\Programs\SpeedAZ. For portable use, extract all files to a fresh directory and open SpeedAZ.exe. Avoid installing inside the data directory.
