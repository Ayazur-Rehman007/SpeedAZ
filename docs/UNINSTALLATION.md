# Remove SpeedAZ

Open **Settings → Apps → Installed apps → SpeedAZ → Uninstall**, or use Control Panel → Programs and Features. Setup requests a graceful exit. If it reports an active instance, choose Exit in the tray and retry. Leave the data checkbox clear to keep history and settings for reinstallation. Select **Also delete saved settings and network usage history.** only if all copies using this Windows profile should lose their local data.

For portable copies disable Start with Windows first. Exit in the tray, then remove only the extracted files. Installed and portable copies share %LOCALAPPDATA%\SpeedAZ. After backing up, you may remove settings.json and usage.db and its SQLite sidecars while every copy is closed. Never remove unrelated files. No Windows service or scheduled task is created.
