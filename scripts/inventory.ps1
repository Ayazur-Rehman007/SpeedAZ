param([string]$PublishDir, [string]$Destination, [string]$Version)
$ErrorActionPreference = 'Stop'
$deps = Get-Content "$PublishDir/SpeedAZ.deps.json" -Raw | ConvertFrom-Json -AsHashtable
$components = foreach ($entry in $deps.libraries.GetEnumerator()) {
    $name, $release = $entry.Key.Split('/', 2)
    if ($entry.Value.type -eq 'project') { continue }
    $name = $name -replace '^runtimepack\.', ''
    [ordered]@{
        type = 'library'
        name = $name
        version = $release
        purl = "pkg:nuget/$name@$release"
    }
}
[ordered]@{
    bomFormat = 'CycloneDX'
    specVersion = '1.5'
    version = 1
    metadata = @{ component = @{ type = 'application'; name = 'SpeedAZ'; version = $Version } }
    components = @($components)
} | ConvertTo-Json -Depth 7 | Set-Content $Destination -Encoding utf8NoBOM
if (!$components -or !($components.name -contains 'Microsoft.Data.Sqlite.Core')) {
    throw 'Expected SQLite dependency missing from SBOM'
}
