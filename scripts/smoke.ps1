# Only on a disposable GitHub-hosted runner. Never touch an existing user install.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'Smoke installation requires an isolated hosted runner'
}
Set-Location "$PSScriptRoot/.."
$out = Join-Path $PWD 'artifacts'
$installed = Join-Path $env:LOCALAPPDATA 'Programs/SpeedAZ'
$data = Join-Path $env:LOCALAPPDATA 'SpeedAZ'
$registration = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SpeedAZ_is1'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'SpeedAZ.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'SpeedAZ.lnk'
if ((Test-Path $installed) -or (Test-Path $data) -or (Test-Path $registration)) {
    throw 'Expected a clean user profile'
}

function Test-SpeedAZLaunch([string]$folder) {
    $app = Start-Process "$folder/SpeedAZ.exe" -WorkingDirectory $folder -PassThru
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 500
        $app.Refresh()
        if ($app.HasExited) { throw "Early exit: $($app.ExitCode)" }
        if ($app.MainWindowTitle -eq 'SpeedAZ' -and $app.Responding -and (Test-Path "$data/usage.db")) { break }
    }
    if ($i -ge 60) { throw 'Dashboard or SQLite initialization timed out' }
    $runtime = $app.Modules | Where-Object ModuleName -eq 'coreclr.dll'
    if ($runtime.FileName -ne [IO.Path]::GetFullPath("$folder/coreclr.dll")) { throw 'Unexpected runtime path' }
    Start-Sleep -Seconds 3
    if (!$app.CloseMainWindow() -or !$app.WaitForExit(20000) -or $app.ExitCode -ne 0) {
        throw 'Application failed to close cleanly'
    }
    Write-Host "Verified dashboard, bundled CLR, SQLite and clean exit: $folder"
}

function Invoke-SpeedAZSetup([string]$path, [string]$options) {
    $process = Start-Process $path -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART $options" -Wait -PassThru
    if ($process.ExitCode) { throw "Setup exit code $($process.ExitCode)" }
}

foreach ($line in Get-Content "$out/SHA256SUMS.txt") {
    $digest, $name = $line -split '  ', 2
    if ((Get-FileHash "$out/$name").Hash -ne $digest) { throw "Checksum failed: $name" }
}
$portable = Join-Path $env:RUNNER_TEMP 'Portable SpeedAZ'
[IO.Compression.ZipFile]::ExtractToDirectory("$out/SpeedAZ-Portable-0.1.0-alpha-win-x64.zip", $portable)
foreach ($file in Get-ChildItem "$out/publish" -File -Recurse) {
    $relative = [IO.Path]::GetRelativePath("$out/publish", $file.FullName)
    if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$portable/$relative").Hash) {
        throw "ZIP mismatch: $relative"
    }
}
Test-SpeedAZLaunch $portable
$setup = "$out/SpeedAZ-Setup-0.1.0-alpha-win-x64.exe"
Invoke-SpeedAZSetup $setup '/TASKS=desktopicon'
if (!(Test-Path $registration) -or !(Test-Path $shortcut) -or !(Test-Path $desktop)) {
    throw 'Missing uninstall registration or shortcuts'
}
Test-SpeedAZLaunch $installed
$before = (Get-FileHash "$data/usage.db").Hash
Invoke-SpeedAZSetup $setup '/TASKS=desktopicon'
if ((Get-FileHash "$data/usage.db").Hash -ne $before) { throw 'History changed during reinstall' }
Invoke-SpeedAZSetup "$installed/unins000.exe" ''
if ((Test-Path "$installed/SpeedAZ.exe") -or (Test-Path $registration) -or (Test-Path $shortcut) -or (Test-Path $desktop)) {
    throw 'Incomplete uninstall'
}
if ((Get-FileHash "$data/usage.db").Hash -ne $before) { throw 'History changed during uninstall' }
Write-Host 'Verified ZIP, hashes, shortcuts, registration, reinstall, uninstall and retained history'
