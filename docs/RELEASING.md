# Release checklist

1. Review changes and Windows CI on a feature PR to develop. Obtain explicit approval to merge. Prepare a separate promotion PR from develop to main. Require Windows tests, upgrade and uninstall results, screenshots, manual sign-off and separate merge approval.
2. Keep main public and default. Confirm its exact full commit SHA, version, CHANGELOG.md and release notes. Use vMAJOR.MINOR.PATCH for stable and -alpha, -beta or -rc with optional numeric suffixes for previews. Never promote an alpha as latest stable.
3. Only after explicit publication approval, the owner runs the Windows packaging workflow manually on main with the approved SHA and version tag. Leave publishing off for rehearsal. The run must package the exact selected SHA. Check the uploaded hashes, provenance, supported OS, dependencies and known issues.
4. Verify the published asset links signed out. For the first stable release, update the README call to action to https://github.com/Ayazur-Rehman007/SpeedAZ/releases/latest and enable the two direct paths releases/latest/download/SpeedAZ-Setup-win-x64.exe and releases/latest/download/SpeedAZ-Portable-win-x64.zip. Before that, link prereleases by their exact version tags. Never use transient Actions links for public distribution.

Do not overwrite a published tag. For a broken update, withdraw the affected release and review a higher corrective version. Never force-push or weaken branch protection.

## Owner controls

Under Actions → SpeedAZ Windows packages → Run workflow select **main**. For a test run leave both inputs empty and publishing unchecked. Review the Windows logs, distribution files and smoke-test results. For a separately approved publication enter the full 40-character SHA as `approved_sha`, the exact tag (for example `v0.3.0-alpha`) as `approved_tag`, then select `publish`. This rebuilds that exact source, validates hashes against artifacts from the same run, stages a draft and publishes it. Do not check publish for a rehearsal. GitHub must permit release writing for that owner-triggered job.

The standard job is read-only. The publication job rejects other repositories, actors, rerun initiators, unprotected refs, mismatched tags and changed main commits. The initial upgrade fixture is pinned to the reviewed 0.2.1 source. Refresh this pin, its installer name and tests when establishing a new baseline. Inspect the generated dependency inventory for gaps, review license notices and compare the previous and next file lists. Any retired installer-owned paths must be individually reviewed before removal. Never use recursive cleanup in an arbitrary installation directory.

### Before a promotion
- Test the graphical confirmation, UAC-free installation, optional shortcut and removal checkbox under a standard Windows account. Check both installed and portable paths and an interrupted update using a disposable profile.
- Check the tag has no existing release. Review download links, verify a clean signed-out download, and check Stable and Prerelease behavior from an earlier version after publication.
- The distribution inventory is a CycloneDX component list derived from the published .NET dependency manifest. It is not an attestation or a full native binary analysis.
