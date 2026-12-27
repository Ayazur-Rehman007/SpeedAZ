# Desktop review and plan

The original Overview repeats totals, names a route twice and competes with global actions. History offers no past dates. Applications is a placeholder. Probe timing, adapter details and placement controls crowd out common preferences. The chart lacks a value scale and inspection. Variable meter widths shift the anchor.

1. Use a read-only daily query and the latest live total for today. Omit missing dates. Show proportional daily bars and export exact bytes.
2. Keep native window chrome and the sampling worker. Share tokens, focus states and numeric typography in Design.xaml. Keep Overview, Usage and Settings. Move technical controls behind expanders.
3. Inspect actual timestamped samples on the bounded chart. Reserve space for meter readings. Test the existing upgrade path from the merged baseline and capture process CPU time and working set in both window states.

Settings switches save immediately. Apply changes commits typed fields and lists. Advanced retention defaults to 90 days, takes effect on restart and requires confirmation before shortening. An existing SPEEDAZ_RETENTION_DAYS override takes precedence. Chart spacing uses monotonic elapsed time. Hover labels show local sample timestamps. Usage snapshots refresh on selection or Refresh. Each bar is proportional to the largest recorded day shown.

## Desktop acceptance checks

Use a disposable Windows profile and back up any existing SpeedAZ data first.

- On both Windows 10 and 11, test a clean install and an in-place upgrade. Check Start Menu, optional desktop shortcut, close to tray, second launch, pause, resume and exit. Reopen to confirm theme, overlay position and history.
- At 720p through 4K and 100%, 125%, 150%, 175% and 200% scaling, snap and resize the window, switch displays, unplug a monitor and verify title-bar access. Check tab order, focus rings, Narrator labels, contrast and reduced motion.
- Compare the adapter counters during a real transfer, then disconnect and reconnect. Hover a sample, a gap and a timeout. Check that changing units preserves stored bytes. Compare the daily CSV with the selected dates including an empty range. Recheck across local midnight.
- Drag, lock, hide and restore the compact widget. Check fullscreen hiding, taskbar placement, alternate font sizes and a secondary monitor.
- Test upgrade prompts and cancellation against an approved release. Check the history-shortening warning using disposable data. Test ordinary uninstall and explicit data deletion separately.
- Compare idle and active process usage over a long session on physical hardware. The hosted measurements use ten-second windows, total process CPU divided by elapsed time and logical processor count, and end-of-window working set. The tray run keeps monitoring and the floating meter active. Network traffic is uncontrolled.

## Hosted comparison

[Windows packaging run](https://github.com/Ayazur-Rehman007/SpeedAZ/actions/runs/52071134190) compared the merged baseline and the upgraded app on the same runner, with the same dark theme, active monitoring and floating meter. These single samples do not establish a statistically reliable change or represent a controlled load test.

| State | 0.3.0 CPU | 0.4.0 CPU | 0.3.0 working set | 0.4.0 working set |
|---|---:|---:|---:|---:|
| Dashboard | 3.95% | 4.06% | 164.7 MiB | 152.0 MiB |
| Tray | 0.78% | 0.94% | 152.2 MiB | 147.0 MiB |
