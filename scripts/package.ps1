# Run on a fresh Windows checkout after the Release build and tests.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Set-Location "$PSScriptRoot/.."
$out = Join-Path $PWD 'artifacts'
if (Test-Path $out) { throw 'Use a fresh checkout without an artifacts directory.' }
$publish = Join-Path $out 'publish'
$installer = Join-Path $out 'SpeedAZ-Setup-0.2.0-alpha-win-x64.exe'
$zip = Join-Path $out 'SpeedAZ-Portable-0.2.0-alpha-win-x64.zip'

dotnet publish src/SpeedAZ.App/SpeedAZ.App.csproj -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DebugType=None -o $publish
if ($LASTEXITCODE) { throw 'Self-contained publish failed' }
Copy-Item LICENSE "$publish/SpeedAZ-LICENSE.txt"
Copy-Item installer/NOTICE.txt $publish
$assets = Get-Content src/SpeedAZ.App/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable
$packages = @($assets.packageFolders.Keys)[0]
$config = Get-Content "$publish/SpeedAZ.runtimeconfig.json" -Raw | ConvertFrom-Json
foreach ($runtime in $config.runtimeOptions.includedFrameworks) {
    $pack = Join-Path $packages "$($runtime.name).Runtime.win-x64/$($runtime.version)"
    foreach ($notice in Get-ChildItem $pack -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)') {
        Copy-Item $notice.FullName "$publish/$($runtime.name)-$($notice.Name)"
    }
}
foreach ($file in 'SpeedAZ.exe','SpeedAZ.dll','hostfxr.dll','hostpolicy.dll','coreclr.dll','PresentationFramework.dll','Microsoft.Data.Sqlite.dll','e_sqlite3.dll') {
    if (!(Test-Path "$publish/$file" -PathType Leaf)) { throw "Missing $file" }
}

$compiler = Join-Path $env:RUNNER_TEMP 'innosetup-6.7.4.exe'
Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe' -OutFile $compiler
if ((Get-FileHash $compiler).Hash -ne 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c') {
    throw 'Inno Setup compiler checksum mismatch'
}
$tools = Join-Path $env:RUNNER_TEMP 'Inno'
$install = Start-Process $compiler -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /DIR=`"$tools`"" -Wait -PassThru
if ($install.ExitCode) { throw "Compiler installation failed: $($install.ExitCode)" }
& "$tools/ISCC.exe" /Qp installer/SpeedAZ.iss
if ($LASTEXITCODE -or !(Test-Path $installer)) { throw 'Installer compilation failed' }

[IO.Compression.ZipFile]::CreateFromDirectory($publish, $zip)
$lines = foreach ($path in $installer, $zip) {
    "$((Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant())  $(Split-Path $path -Leaf)"
}
$lines | Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
$lines
