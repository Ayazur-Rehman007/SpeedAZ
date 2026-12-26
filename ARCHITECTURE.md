# Monitoring and accounting

## Measurement path
The WPF dashboard publishes immutable selection objects. The worker serializes polls on a background task, including native calls and SQLite. It refreshes active adapter choices approximately every five seconds. The dispatcher receives completed frames. Selection identity checks discard stale results, including a switch away and back. Only one interface contributes at a time. Session and calendar totals span sequential selections. There is no simultaneous aggregation of a tunnel and its underlying device.

Network uses the interface GUID to resolve a LUID on every read and GetIfEntry2 to fetch operational state and 64-bit octets. Loopback is excluded. Interface type and local description hints classify adapters. Virtual devices can masquerade as Ethernet, and PPP or tunnels need not be VPNs. These labels do not determine accounting.

Core subtracts unsigned counters before conversion, then divides by actual Stopwatch seconds between successful reads. Decimal Mbps = bytes/s × 8 / 1,000,000. MB and GB use powers of 1000. MiB uses 1,048,576 bytes. Resets in either direction, gaps above five seconds, invalid times, selection changes, read failures and observed outages interrupt continuity. The next valid pair is required. Outages or counter resets entirely between polls may go undetected. Scheduling, driver offload, short bursts, UI stalls and storage latency affect sampling.

## Persistence
The single writer records each accepted sequence once. It accumulates exact byte counts in memory and stores cumulative snapshots keyed by random session ID and local calendar day. No interface names, addresses, raw network events or process details are stored. The whole interval belongs to its end date. Time zone changes can shift attribution. Week-to-date starts Monday. Month-to-date starts on day one. Missing days have no invented values. Calendar queries return observed partial totals only.

SQLite schema migration 0 → 1 runs transactionally under PRAGMA user_version. Unknown versions are refused. Decimal text avoids signed 64-bit overflow. A transaction prunes expired rows and replaces older snapshots only when the sequence increases. A new run uses a new ID and baseline. Prior totals exclude the current ID. No sample stream is retained. Calendar week/month reads are available in Data, with only today and session shown in the UI.

Flush on startup, date changes, approximately every ten seconds and normal shutdown. Abrupt termination can lose the pending batch. A file lease prevents concurrent writers. Failure to acquire it means session-only operation until restart. Database errors after acquiring it retain dirty snapshots for retry and hide daily totals. Normal close cancels polling and awaits final persistence. System termination cannot guarantee a final flush.

## Manual Windows validation before release
1. Use clean Windows 10 and 11 x64 machines with a standard account. Record OS build, driver, interface, configured interval and power mode. Check launch, DPI, keyboard navigation, widget toggle, minimize, close during polling and immediate restart.
2. Isolate unrelated traffic. Record Get-NetAdapterStatistics before and after a timed large LAN file transfer in each direction. Capture SpeedAZ session differences over matching boundaries, with idle lead-in and cooldown. Repeat at 250, 1000 and 4000 ms. Report bytes and discrepancies against interface counters separately from file size. Account for protocol overhead, background traffic and polling boundaries. Do not certify ISP accuracy.
3. Repeat over Wi-Fi, Ethernet, VPN and virtual adapters. Switch during transfers, disable and reconnect, suspend for over five seconds and resume. Check missing states, absence of reset spikes and no simultaneous tunnel plus physical counting.
4. Check rollover at midnight, Monday and month start. Restart after offline transfers. Verify no offline usage, no duplicate second-instance writes and a clear warning on read-only storage. Compare clean close with forced termination in a test profile.
5. Profile CPU, working set, handles and database growth at idle and under sustained transfers over 24 hours. Record measured results before setting performance targets.
