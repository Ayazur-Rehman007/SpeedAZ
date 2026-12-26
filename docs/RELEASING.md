# Release checklist

1. Review changes and Windows CI on a feature PR to develop. Obtain explicit approval to merge. Prepare a separate promotion PR from develop to main. Require Windows tests, upgrade and uninstall results, screenshots, manual sign-off and separate merge approval.
2. Keep main public and default. Confirm its exact full commit SHA, version, CHANGELOG.md and release notes. Use vMAJOR.MINOR.PATCH for stable and -alpha, -beta or -rc with optional numeric suffixes for previews. Never promote an alpha as latest stable.
3. Only after explicit publication approval, the owner runs the Windows packaging workflow manually on main with the approved SHA and version tag. Leave publishing off for rehearsal. The run must package the exact selected SHA. Check the uploaded hashes, provenance, supported OS, dependencies and known issues.
4. Verify the published asset links signed out. For the first stable release, update the README call to action to https://github.com/Ayazur-Rehman007/SpeedAZ/releases/latest and enable the two direct paths releases/latest/download/SpeedAZ-Setup-win-x64.exe and releases/latest/download/SpeedAZ-Portable-win-x64.zip. Before that, link prereleases by their exact version tags. Never use transient Actions links for public distribution.

Do not overwrite a published tag. For a broken update, withdraw the affected release and review a higher corrective version. Never force-push or weaken branch protection.
