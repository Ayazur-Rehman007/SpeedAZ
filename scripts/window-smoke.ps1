# Run with built-in Windows PowerShell for the Windows UI Automation assemblies.
param([long]$WindowHandle, [string]$Settings, [switch]$CloseOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class WindowChecks {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hwnd, int show);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
}
'@
$handle = [IntPtr]$WindowHandle
$window = [Windows.Automation.AutomationElement]::FromHandle($handle)
function Invoke-CaptionButton([string]$name) {
    $condition = New-Object Windows.Automation.PropertyCondition(
        [Windows.Automation.AutomationElement]::NameProperty, $name)
    $button = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
    if (!$button -or $button.Current.IsOffscreen) { throw "Missing caption button $name" }
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 750
}
if ($CloseOnly) {
    Invoke-CaptionButton 'Close'
    exit 0
}
$bounds = $window.Current.BoundingRectangle
if ($bounds.Top -lt 0 -or $bounds.Left -lt 0) { throw "Window outside hosted display: $bounds" }
function Test-Hit([int]$x, [int]$y, [int]$expected) {
    $point = [IntPtr](($y -shl 16) -bor ($x -band 65535))
    $value = [WindowChecks]::SendMessage($handle, 0x84, [IntPtr]::Zero, $point)
    if ($value.ToInt32() -ne $expected) { throw "Window hit-test returned $value, expected $expected" }
}
Test-Hit ($bounds.Left + 230) ($bounds.Top + 24) 2
Test-Hit ($bounds.Left + 2) ($bounds.Top + 120) 10
Test-Hit ($bounds.Left + 2) ($bounds.Top + 2) 13
Test-Hit ($bounds.Right - 25) ($bounds.Top + 24) 1
Invoke-CaptionButton 'Toggle theme'
if ((Get-Content $Settings -Raw | ConvertFrom-Json).Theme -ne 2) { throw 'Light theme did not persist' }
Invoke-CaptionButton 'Toggle theme'
if ((Get-Content $Settings -Raw | ConvertFrom-Json).Theme -ne 1) { throw 'Dark theme did not persist' }
foreach ($name in 'Usage','Settings','Overview') {
    $condition = New-Object Windows.Automation.PropertyCondition(
        [Windows.Automation.AutomationElement]::NameProperty, $name)
    $tab = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
    $selection = $tab.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
    $selection.Select()
    Start-Sleep -Milliseconds 750
    if (!$selection.Current.IsSelected) { throw "Cannot select $name" }
    if ($name -eq 'Usage') { Invoke-CaptionButton 'Refresh' }
    if ($name -ne 'Overview') {
        $bitmap = New-Object Drawing.Bitmap([int]$bounds.Width, [int]$bounds.Height)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        $device = $graphics.GetHdc()
        $captured = [WindowChecks]::PrintWindow($handle, $device, 2)
        $graphics.ReleaseHdc($device)
        $graphics.Dispose()
        if (!$captured) { throw "Capture failed for $name" }
        $bitmap.Save("$PSScriptRoot/../artifacts/$name.png", [Drawing.Imaging.ImageFormat]::Png)
        $bitmap.Dispose()
    }
}
Invoke-CaptionButton 'Maximize'
if (![WindowChecks]::IsZoomed($handle)) { throw 'Maximize failed' }
Invoke-CaptionButton 'Restore'
if ([WindowChecks]::IsZoomed($handle)) { throw 'Restore failed' }
Invoke-CaptionButton 'Minimize'
if (![WindowChecks]::IsIconic($handle)) { throw 'Minimize failed' }
[void][WindowChecks]::ShowWindowAsync($handle, 9)
Start-Sleep -Milliseconds 750
if ([WindowChecks]::IsIconic($handle)) { throw 'Restore from minimized failed' }
Write-Host 'Verified caption, resize edges, button hit testing, persistent themes, maximize, restore and minimize'
