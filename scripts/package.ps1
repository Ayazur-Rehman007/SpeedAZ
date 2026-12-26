# Run on a fresh Windows checkout after the Release build and tests.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Set-Location "$PSScriptRoot/.."
$out = Join-Path $PWD 'artifacts'
if (Test-Path $out) { throw 'Use a fresh checkout without an artifacts directory.' }
$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
if ($version -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-(alpha|beta|rc)(\.(0|[1-9][0-9]*))?)?$') {
    throw 'Invalid distribution version'
}
$numeric = ($version -split '-')[0] + '.0'
$iss = Get-Content installer/SpeedAZ.iss -Raw
if (!$iss.Contains('#define AppVersion "' + $version + '"') -or
    !$iss.Contains('#define AppVersionNumeric "' + $numeric + '"') -or
    !(Get-Content docs/RELEASE-NOTES.md -Raw).Contains("## SpeedAZ $version") -or
    !(Get-Content CHANGELOG.md -Raw).Contains("## $version ") -or
    !(Get-Content src/SpeedAZ.App/app.manifest -Raw).Contains('version="' + $numeric + '"')) {
    throw 'Release metadata mismatch'
}
$publish = Join-Path $out 'publish'
$installer = Join-Path $out 'SpeedAZ-Setup-win-x64.exe'
$zip = Join-Path $out 'SpeedAZ-Portable-win-x64.zip'

dotnet publish src/SpeedAZ.App/SpeedAZ.App.csproj -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DebugType=None -o $publish
if ($LASTEXITCODE) { throw 'Self-contained publish failed' }
$product = [Diagnostics.FileVersionInfo]::GetVersionInfo("$publish/SpeedAZ.exe").ProductVersion
if (($product -split '\+')[0] -cne $version) { throw "Unexpected application version $product" }
& "$PSScriptRoot/inventory.ps1" $publish "$out/SpeedAZ.cdx.json" $version
Copy-Item CHANGELOG.md,docs/RELEASE-NOTES.md $out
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
# Compile the previous merged version for a real migration test. Never upload this fixture.
dotnet publish previous/src/SpeedAZ.App/SpeedAZ.App.csproj -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DebugType=None -o previous/artifacts/publish
if ($LASTEXITCODE) { throw 'Previous version publish failed' }
& "$tools/ISCC.exe" /Qp previous/installer/SpeedAZ.iss
if ($LASTEXITCODE) { throw 'Previous installer compilation failed' }
& "$tools/ISCC.exe" /Qp installer/SpeedAZ.iss
if ($LASTEXITCODE -or !(Test-Path $installer)) { throw 'Installer compilation failed' }

[IO.Compression.ZipFile]::CreateFromDirectory($publish, $zip)
$lines = foreach ($path in $installer, $zip, "$out/CHANGELOG.md", "$out/RELEASE-NOTES.md", "$out/SpeedAZ.cdx.json") {
    "$((Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant())  $(Split-Path $path -Leaf)"
}
$lines | Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
$lines
