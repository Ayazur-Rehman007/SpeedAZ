# Updates

Open **Settings → Software Updates** or select **Check for updates** in the tray. Channel switches save automatically when settings are valid. Stable excludes prereleases. Prerelease includes stable, alpha, beta and release candidates. Only versions strictly newer than the running build qualify. When enabled, automatic metadata checks run about once a day. They never install automatically.

The app queries the official GitHub Releases API, honors rate-limit retry times and uses conditional requests during a session. Only exact x64 asset names on official versioned URLs qualify. Downloads follow HTTPS redirects only to designated GitHub release storage. Size limits and the SHA256SUMS.txt entry must match. SHA-256 alone cannot authenticate a compromised release. There is currently no trusted publisher key or signing certificate. Inspect the release and Windows prompts before accepting.

For installed copies, confirm the verified installer, let SpeedAZ flush usage and settings and complete the wizard. Keep the existing location. No prior uninstall is needed. For portable copies, save the verified ZIP outside the running directory, exit via the tray and extract into a new folder. Re-enable startup from the new path if needed.

If setup fails, keep the previous folder and data. Exit SpeedAZ, copy %LOCALAPPDATA%\SpeedAZ to a safe location and retry the same verified installer. No automatic binary rollback is promised. The current schema is version 1. Unknown newer databases are refused. Restore a verified backup only with SpeedAZ stopped and retain the original until recovery succeeds. Do not open a newer database with an older app.

The client reads up to 100 recent releases. If no compatible assets are found, check the release list manually. Installer and portable versions require the exact filenames documented in [Installation](INSTALLATION.md). The local update state records timestamps, not release notes. Installer staging uses a private profile subfolder. Partial downloads are discarded on failure and known stale files are cleaned on startup or uninstall. Keep manual copies of older packages outside that folder.

Populated pre-schema databases receive a SQLite snapshot at `usage.db.before-v1` before the first migration. If migration fails, stop all copies, save the database and sidecars separately, then use a known-good backup with a compatible build. Restoring a backup loses later observations. An empty new installation needs no pre-migration backup.
