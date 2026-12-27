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
        if ($app.HasExited) {
            Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='.NET Runtime'; Id=1026} -MaxEvents 5 -ErrorAction SilentlyContinue |
                Where-Object Message -Match 'SpeedAZ.exe' | Select-Object -ExpandProperty Message | Write-Host
            throw "Early exit: $($app.ExitCode)"
        }
        if ($app.MainWindowTitle -eq 'SpeedAZ' -and $app.Responding -and (Test-Path "$data/usage.db")) { break }
    }
    if ($i -ge 60) { throw 'Dashboard or SQLite initialization timed out' }
    $runtime = $app.Modules | Where-Object ModuleName -eq 'coreclr.dll'
    if ($runtime.FileName -ne [IO.Path]::GetFullPath("$folder/coreclr.dll")) { throw 'Unexpected runtime path' }
    Start-Sleep -Seconds 3
    if ($folder -eq $installed) {
        & powershell.exe -NoProfile -File "$PSScriptRoot/window-smoke.ps1" -WindowHandle ($app.MainWindowHandle.ToInt64()) -Settings "$data/settings.json"
        if ($LASTEXITCODE) { throw 'Desktop UI automation failed' }
        $app.Refresh()
    }
    if ($folder -eq $portable) {
        Add-Type -AssemblyName System.Drawing
        Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WindowCapture {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(IntPtr cls, string title);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out Bounds rect);
    [StructLayout(LayoutKind.Sequential)] public struct Bounds { public int Left, Top, Right, Bottom; }
}
'@
    }
    $imageName = if ($folder -eq $installed) { "dark.png" } else { "dashboard.png" }
    $bounds = New-Object WindowCapture+Bounds
    [void][WindowCapture]::GetWindowRect($app.MainWindowHandle, [ref]$bounds)
    $bitmap = [Drawing.Bitmap]::new($bounds.Right-$bounds.Left, $bounds.Bottom-$bounds.Top)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $device = $graphics.GetHdc()
    $captured = [WindowCapture]::PrintWindow($app.MainWindowHandle, $device, 2)
    $graphics.ReleaseHdc($device)
    $graphics.Dispose()
    if ($captured) { $bitmap.Save("$out/$imageName", [Drawing.Imaging.ImageFormat]::Png) }
    $bitmap.Dispose()
    if ($folder -eq $installed) {
        $widget = [WindowCapture]::FindWindow([IntPtr]::Zero, 'SpeedAZ meter')
        if ($widget -eq [IntPtr]::Zero) { throw 'Missing floating widget' }
        [void][WindowCapture]::GetWindowRect($widget, [ref]$bounds)
        $bitmap = [Drawing.Bitmap]::new($bounds.Right-$bounds.Left, $bounds.Bottom-$bounds.Top)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        $device = $graphics.GetHdc()
        $captured = [WindowCapture]::PrintWindow($widget, $device, 2)
        $graphics.ReleaseHdc($device)
        $graphics.Dispose()
        if ($captured) { $bitmap.Save("$out/widget.png", [Drawing.Imaging.ImageFormat]::Png) }
        $bitmap.Dispose()
    }
    if ($folder -eq $installed) {
        & powershell.exe -NoProfile -File "$PSScriptRoot/window-smoke.ps1" -WindowHandle ($app.MainWindowHandle.ToInt64()) -CloseOnly
        if ($LASTEXITCODE) { throw 'Close button failed' }
    } elseif (!$app.CloseMainWindow()) { throw 'Could not request close to tray' }
    Start-Sleep -Seconds 2
    $app.Refresh()
    if ($app.HasExited -or $app.MainWindowHandle -ne 0) { throw 'Close did not hide dashboard' }
    $initial = $app.TotalProcessorTime.TotalMilliseconds
    $lastWrite = (Get-Item "$data/usage.db").LastWriteTimeUtc
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds 13
    $app.Refresh()
    $percent = 100 * ($app.TotalProcessorTime.TotalMilliseconds - $initial) / $clock.Elapsed.TotalMilliseconds / [Environment]::ProcessorCount
    Write-Host ('Hidden for 13s: CPU {0:N2}% of host, working set {1:N1} MiB, private {2:N1} MiB' -f $percent, ($app.WorkingSet64/1MB), ($app.PrivateMemorySize64/1MB))
    if ((Get-Item "$data/usage.db").LastWriteTimeUtc -le $lastWrite) { throw 'Background history did not advance' }
    $again = Start-Process "$folder/SpeedAZ.exe" -PassThru
    if (!$again.WaitForExit(15000) -or $again.ExitCode -ne 0) { throw 'Duplicate instance survived' }
    Start-Sleep -Seconds 2
    $app.Refresh()
    if ($app.MainWindowTitle -ne 'SpeedAZ') { throw 'Second launch did not reactivate dashboard' }
    $exitRequest = Start-Process "$folder/SpeedAZ.exe" -ArgumentList '--exit' -PassThru
    if (!$exitRequest.WaitForExit(10000) -or !$app.WaitForExit(20000) -or $app.ExitCode -ne 0) {
        throw 'Explicit exit failed'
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
[IO.Compression.ZipFile]::ExtractToDirectory("$out/SpeedAZ-Portable-win-x64.zip", $portable)
foreach ($file in Get-ChildItem "$out/publish" -File -Recurse) {
    $relative = [IO.Path]::GetRelativePath("$out/publish", $file.FullName)
    if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$portable/$relative").Hash) {
        throw "ZIP mismatch: $relative"
    }
}
Test-SpeedAZLaunch $portable
'{"Theme":1,"CloseToTray":true,"Meter":false,"Widget":true,"HideFullscreen":false,"Mode":1,"OffsetX":15}' | Set-Content "$data/settings.json"
$settingsHash = (Get-FileHash "$data/settings.json").Hash
$setup = "$out/SpeedAZ-Setup-win-x64.exe"
function Wait-Dashboard([Diagnostics.Process]$process) {
    for ($i = 0; $i -lt 60; $i++) {
        $process.Refresh()
        if ($process.HasExited) { throw 'Exited before dashboard launch' }
        if ($process.MainWindowTitle -eq 'SpeedAZ' -and $process.Responding) { return }
        Start-Sleep -Milliseconds 500
    }
    throw 'Dashboard unavailable'
}
function Measure-SpeedAZ([Diagnostics.Process]$app, [string]$label) {
    $app.Refresh()
    $cpu = $app.TotalProcessorTime.TotalMilliseconds
    $timer = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds 10
    $app.Refresh()
    $percent = 100 * ($app.TotalProcessorTime.TotalMilliseconds - $cpu) / $timer.Elapsed.TotalMilliseconds / [Environment]::ProcessorCount
    Write-Host ('Profile {0}: host CPU {1:N2}%, working set {2:N1} MiB, private {3:N1} MiB' -f $label, $percent, ($app.WorkingSet64/1MB), ($app.PrivateMemorySize64/1MB))
}
$old = Join-Path $PWD 'previous/artifacts/SpeedAZ-Setup-win-x64.exe'
Invoke-SpeedAZSetup $old '/TASKS=desktopicon'
$running = Start-Process "$installed/SpeedAZ.exe" -PassThru
Wait-Dashboard $running
Start-Sleep -Seconds 4
Measure-SpeedAZ $running 'baseline visible'
if (!$running.CloseMainWindow()) { throw 'Could not hide previous version' }
Start-Sleep -Seconds 2
Measure-SpeedAZ $running 'baseline tray'
$upgrade = Start-Process $setup -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SPEEDAZUPDATE=1 /TASKS=desktopicon' -PassThru
if (!$upgrade.WaitForExit(120000) -or $upgrade.ExitCode) { throw 'Upgrade failed' }
if (!$running.WaitForExit(15000) -or $running.ExitCode) { throw 'Previous version did not stop cleanly' }
for ($i = 0; $i -lt 60; $i++) {
    $launched = @(Get-Process SpeedAZ -ErrorAction SilentlyContinue)
    if ($launched.Count -gt 0) { break }
    Start-Sleep -Milliseconds 500
}
if ($launched.Count -ne 1) { throw 'Expected exactly one restarted SpeedAZ' }
Wait-Dashboard $launched[0]
Start-Sleep -Seconds 4
Measure-SpeedAZ $launched[0] 'redesign visible'
if (!$launched[0].CloseMainWindow()) { throw 'Could not hide new version' }
Start-Sleep -Seconds 2
Measure-SpeedAZ $launched[0] 'redesign tray'
$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
if ((Get-ItemProperty $registration).DisplayVersion -ne $version -or
    ($launched[0].MainModule.FileVersionInfo.ProductVersion -split '\+')[0] -ne $version) {
    throw 'Unexpected version after upgrade'
}
if (!(Test-Path "$data/usage.db") -or (Get-Item "$data/usage.db").Length -eq 0) { throw 'Missing database' }
$exit = Start-Process "$installed/SpeedAZ.exe" -ArgumentList '--exit' -Wait -PassThru
if ($exit.ExitCode -or !$launched[0].WaitForExit(20000)) { throw 'Restarted process failed to exit' }
$original = Get-Content "$data/settings.json" -Raw | ConvertFrom-Json
if ($original.Theme -ne 1 -or !$original.CloseToTray -or !$original.Widget -or $original.OffsetX -ne 15) {
    throw 'User preferences changed during upgrade'
}
Write-Host "Verified live 0.3.0-alpha upgrade to $version, graceful shutdown, retained preferences and restart"
$settingsHash = (Get-FileHash "$data/settings.json").Hash

if (!(Test-Path $registration) -or !(Test-Path $shortcut) -or !(Test-Path $desktop)) {
    throw 'Missing uninstall registration or shortcuts'
}
if ((Get-FileHash "$data/settings.json").Hash -ne $settingsHash) { throw 'Installer modified user preferences' }
Test-SpeedAZLaunch $installed
$persisted = Get-Content "$data/settings.json" -Raw | ConvertFrom-Json
if (!$persisted.Window -or $persisted.Theme -ne 1 -or !$persisted.CloseToTray) { throw 'Placement or upgraded preferences missing' }
$settingsHash = (Get-FileHash "$data/settings.json").Hash
$before = (Get-FileHash "$data/usage.db").Hash
Invoke-SpeedAZSetup $setup '/TASKS=desktopicon'
if ((Get-FileHash "$data/usage.db").Hash -ne $before) { throw 'History changed during reinstall' }
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (!(Test-Path $runKey)) { New-Item $runKey | Out-Null }
New-ItemProperty -Path $runKey -Name SpeedAZ -Value ('"' + $installed.Replace('/', '\') + '\SpeedAZ.exe" --background') -PropertyType String -Force | Out-Null
Invoke-SpeedAZSetup "$installed/unins000.exe" ''
if ((Test-Path "$installed/SpeedAZ.exe") -or (Test-Path $registration) -or (Test-Path $shortcut) -or (Test-Path $desktop)) {
    throw 'Incomplete uninstall'
}
if ((Get-FileHash "$data/usage.db").Hash -ne $before) { throw 'History changed during uninstall' }
if ((Get-FileHash "$data/settings.json").Hash -ne $settingsHash) { throw 'User settings changed during upgrade or uninstall' }
Write-Host 'Verified ZIP, hashes, shortcuts, registration, reinstall, uninstall and retained history'
if (Get-Process SpeedAZ -ErrorAction SilentlyContinue) { throw 'Process survived uninstall' }
if (Get-ItemProperty -Path $runKey -Name SpeedAZ -ErrorAction SilentlyContinue) { throw 'Startup entry survived' }
Invoke-SpeedAZSetup $setup '/TASKS=desktopicon'
Set-Content "$data/unrelated.txt" 'preserve me'
New-Item "$data/Updates" -ItemType Directory -Force | Out-Null
Set-Content "$data/Updates/unrelated.txt" 'preserve me'
$background = Start-Process "$installed/SpeedAZ.exe" -ArgumentList '--background' -PassThru
Start-Sleep -Seconds 5
if ($background.HasExited) { throw 'Background launch failed' }
Set-Content "$data/Updates/SpeedAZ-Setup-win-x64.exe.part" 'incomplete'
Invoke-SpeedAZSetup "$installed/unins000.exe" '/PURGESPEEDAZDATA=1'
if (!$background.WaitForExit(15000) -or $background.ExitCode) { throw 'Background process did not exit' }
foreach ($removed in "$data/usage.db","$data/settings.json","$data/history.lock","$data/Updates/SpeedAZ-Setup-win-x64.exe.part",$registration,"$installed/SpeedAZ.exe") {
    if (Test-Path $removed) { throw "Not removed: $removed" }
}
if ((Get-Content "$data/unrelated.txt") -ne 'preserve me' -or (Get-Content "$data/Updates/unrelated.txt") -ne 'preserve me') { throw 'Unrelated files were deleted' }
Write-Host 'Verified explicit removal, background shutdown, startup cleanup and preservation of unrelated files'
