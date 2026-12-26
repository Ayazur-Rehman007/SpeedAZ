# Contributing

Read [AGENTS.md](AGENTS.md) and [community guidelines](CODE_OF_CONDUCT.md). Fork the project and branch from current develop. Use the SDK in global.json. Windows x64 is required for native and desktop checks.

```powershell
dotnet restore SpeedAZ.sln
dotnet build SpeedAZ.sln -c Release --no-restore
dotnet test SpeedAZ.sln -c Release --no-build
dotnet run --project src/SpeedAZ.App -c Release --no-build
```

Submit a focused PR against develop with regression tests, privacy impact and redacted screenshots for UI changes. Keep warnings at zero. Never submit captured traffic, credentials or live user databases. Require Windows CI and review. Additional maintainers should enable independent approvals. Only an approved promotion PR should go from develop to main.
