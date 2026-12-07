# Roadmap

Version 1.5.1 is the released baseline. The 1.5.x and later milestones are planned. Every interface change must follow the [project design standard](docs/DESIGN.md).

Released battery diagnostics and Venus A bypass estimates are documented in the [1.5.0 changelog](CHANGELOG.md). Further verification needs physical station readings during charging, discharge and naturally occurring interruptions. Displaying a specific protection reason depends on a documented firmware fault code.

## 1.5.2 — Settings redesign and diagnostic report preview (planned)

- Start the private preview with Diagnostics and report. Opening it freezes one snapshot with its timestamp and report settings. Refresh explicitly replaces it. Copy uses the same snapshot even when new station readings arrive.
- Compare station-reported and displayed values side by side. Label measured and estimated power, distinguish missing readings from zero, and explain known calculations. Expand details to see the connection, settings and exact JSON before copying.
- Verify full-charge Venus A bypass: reported grid 0 W, missing battery reading and backup output 316 W should be distinguishable from estimated grid input of 316 W and estimated battery power of 0 W. Also check stale data and copying before the first reply.
- Use four permanent navigation sections: Appearance (two selectable live layout previews, animation, temperature and window behavior), Station (connection, energy flow, warnings and statistics), Diagnostics and report (snapshot and demo mode), and Application (language, startup, version, updates and uninstall).
- Apply the project design standard for spacing, moderate rounding, graphite surfaces, subtle dividers and a narrow active navigation accent. Check all three interface languages and refresh the README screenshots after testing.

## 1.5.x — Application logo and Windows icons

- Design an original Marstek Overlay logo and preview it in the settings title bar and at Windows taskbar size before choosing the final mark.
- Embed a multi-resolution Windows icon in the executable and apply it to the settings window so its open taskbar button and installed shortcut display the same mark.
- Use the small mark as the default notification-area icon. Keep the optional charge percentage readable when tray battery status is enabled.
- Check the installed app on light and dark Windows 11 taskbars at 100%, 150% and 200% display scaling.

## 1.5.x — Light theme and Windows appearance

- Add Dark, Light and Windows system choices under Appearance. Preserve existing users’ dark layout on upgrade and remember their selection.
- Apply shared color roles to both HUDs, their previews, settings, statistics and project-owned installer surfaces. Validate contrast and scaling against the design standard.

## 1.5.x — HUD connection indicator

- In both layouts replace the update label and dot with a Wi-Fi glyph and the time of the last successful station reading. Hovering either element explains the state and age of that reading.
- Green means fresh replies. After a missed update, show yellow through five minutes since the last valid reading. Preserve that sample, its timestamp and its last known energy-flow animation. Keep reporting connection status and retrying.
- Once the elapsed time exceeds five minutes, turn the glyph red and stop energy animations. Continue showing the last sample and retrying. Restore green, refresh the timestamp and resume eligible motion on the next valid reading.
- Before the first reading show a dash for the time. Respect animation preferences. Test skipped polls, exactly five minutes, just beyond five minutes and recovery in both layouts.

## 1.5.2 — Compact status beside the Windows 11 notification area (planned)

- Prototype an optional, click-through status strip in unused taskbar space immediately left of the tray chevron on the primary display. Windows 11 has no supported API for reserving an inline text slot there. Use a separate window and verify placement on supported builds.
- Show charge and backup output at a glance, for example **54% · 139 W**. Use the same telemetry as the HUD and tray tooltip. Mark stale data and show a dash for missing readings.
- Keep the tray icon and its detailed tooltip independently available. Hide the strip when space is occupied, the taskbar auto-hides or a fullscreen window is active. Check icon alignment, display scaling, monitor changes and Explorer restarts before release.

## 1.6 — Event history and battery sessions

- Timestamp permission changes, sustained stops and resumptions, temperatures around each event, last contact, and gaps. Add a copyable event summary and last reported Wi-Fi signal when available.
- Summarize observed discharge sessions with duration, charge change, and backup energy from valid counter differences. Mark sleep and offline gaps, and handle counter resets.

## 1.7 — Reserve and recharge forecasts

- Offer a one-time warning a configurable number of minutes before the reserve. Require fresh readings and a sustained discharge trend.
- Estimate time to a selected charge target from battery charging power. Update as charging tapers and mark estimates derived from indirect measurements.

## 1.8 — Solar and external meter details

- Show available PV inputs for Venus A/D and daily yield from counter differences. Show CT and phase measurements when a compatible meter reports them.
- Enable each view from actual responses. Extend physical-device coverage by model and firmware.

[Marstek Local API specification](https://static-eu.marstekcloud.com/ems/resource/agreement/MarstekDeviceOpenApi.pdf)

The overlay continues to read telemetry only. Marstek Local API accepts UDP without authentication. Access to the device API should be restricted at the network level. [Marstek security guidance](https://github.com/MarstekEnergy/ha_marstek#security-considerations)
