# Invoked only by the owner-approved main workflow. No signing or automatic promotion.
$ErrorActionPreference = 'Stop'
$repo = $env:GITHUB_REPOSITORY
$sha = $env:GITHUB_SHA
$tag = $env:APPROVED_TAG
if ($env:GITHUB_EVENT_NAME -ne 'workflow_dispatch' -or $env:GITHUB_REF -ne 'refs/heads/main' -or
    $env:GITHUB_ACTOR -ne $env:GITHUB_REPOSITORY_OWNER -or $env:APPROVED_SHA -cne $sha -or
    $sha -cnotmatch '^[a-f0-9]{40}$') { throw 'Owner approval for this main commit is required' }
$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
if ($tag -cne "v$version") { throw 'Tag does not match the approved source' }
$head = gh api "repos/$repo/branches/main" --jq '.commit.sha'
if ($LASTEXITCODE -or $head -cne $sha) { throw 'Main changed. Obtain new approval.' }
$existing = gh api "repos/$repo/git/matching-refs/tags/$tag" --jq '.[].ref'
if ($LASTEXITCODE -or $existing -contains "refs/tags/$tag") { throw 'Tag already exists or could not be checked' }
$artifacts = gh api "repos/$repo/actions/runs/$env:GITHUB_RUN_ID/artifacts" | ConvertFrom-Json
if ($LASTEXITCODE) { throw 'Cannot read approved run' }
$names = @('SpeedAZ-Setup-win-x64.exe','SpeedAZ-Portable-win-x64.zip','SpeedAZ.cdx.json',
           'CHANGELOG.md','RELEASE-NOTES.md','SHA256SUMS.txt')
New-Item -ItemType Directory -Path release-out | Out-Null
Set-Location release-out
# PowerShell 7.4+ native stdout redirection preserves binary downloads.
foreach ($file in $names) {
    $asset = @($artifacts.artifacts | Where-Object name -CEQ $file)
    if ($asset.Count -ne 1 -or $asset[0].expired) { throw "Missing unique artifact $file" }
    gh api "repos/$repo/actions/artifacts/$($asset[0].id)/zip" > $file
    if ($LASTEXITCODE -or $asset[0].digest -ne "sha256:$((Get-FileHash $file).Hash)") {
        throw "Artifact integrity failed for $file"
    }
}
$checksums = Get-Content SHA256SUMS.txt
foreach ($file in $names[0..4]) {
    if ($checksums -notcontains "$((Get-FileHash $file).Hash)  $file") { throw "Checksum failed for $file" }
}
$flags = if ($version.Contains('-')) { @('--prerelease','--latest=false') } else { @('--latest') }
gh release create $tag @names --target $sha --title "SpeedAZ $version" --notes-file RELEASE-NOTES.md --draft @flags
if ($LASTEXITCODE) { throw 'Release staging failed. Inspect drafts before retrying.' }
gh release edit $tag --draft=false @flags
if ($LASTEXITCODE) { throw 'Publication failed. Inspect draft.' }
