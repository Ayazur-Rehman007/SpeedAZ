# Implementation roadmap
Each milestone requires Release build and tests, Windows CI and review before merge.

1. Repository baseline. Verify SDK, project references, Apache license, ownership and PR template. Confirm required Build and Test check and review rules on both protected branches with the owner. Verify private vulnerability reporting is available.
2. Desktop shell. Launch dashboard and toggle shared floating widget. Check resizing, high DPI, keyboard navigation, multi-monitor placement and shutdown on Windows 10 and 11.
3. Interface sampling and explicit selection implemented in preview. Validate native counters against independent adapter statistics during controlled transfers. Test idle, reset, disconnect, sleep, VPN and multiple adapters. Record OS, driver, interval and observed differences. Never equate interface bytes with payload.
4. Local SQLite daily session snapshots, retention, replay protection and calendar queries implemented in preview. Validate real disk failures, deletion and shutdown on Windows. Add time-range charts and explicit missing intervals.
5. Application attribution. Prototype opt-in ETW TCP/UDP sessions with minimal privileges. Handle PID reuse via process lifetime, lost events, IPv6, inaccessible processes and session conflicts. Display unattributed traffic and independent totals. Verify cleanup after failure.
6. Dashboard refinement. Add adapter selection persistence, accessible charts, application sorting, widget placement and theme controls. Profile CPU, memory and handle growth over 24 hours.
7. Distribution. Internal alpha pipeline packages one self-contained Windows x64 publish as ZIP and per-user installer. Test clean install, upgrade, uninstall, runtime prerequisites and retained settings in clean VMs. Check dependency notices, hashes, signing status and rollback. Obtain explicit approval before release.
