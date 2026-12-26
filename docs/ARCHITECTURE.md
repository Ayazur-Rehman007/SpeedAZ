# Component guide

[Measurement, lifecycle and validation](../ARCHITECTURE.md) covers the monitoring worker, Windows routing, tray and SQLite transactions.

Core owns calculations and preferences. Network owns native adapter and ICMP calls. Data stores calendar snapshots. Infrastructure handles release metadata, transport limits and verified downloads. App owns the WPF dispatcher, single-instance signals, installed/portable detection, confirmation and update handoff. The installer owns registration and shortcuts. Updates do not create another sampler.

See [updates](UPDATING.md) and [release controls](RELEASING.md).
