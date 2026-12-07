# Changelog

## 1.5.1 — 2026-12-07

- Copy a diagnostic report from Station settings even before the first reply. Compare raw and displayed power, reserve settings, forecast and connection state when reporting an issue.

## 1.5.0 — 2026-12-07

- Inspect battery power, operating mode, temperature and charge/discharge permissions in Station settings when the firmware supplies them. Optionally show battery temperature in the overlay.
- Copy a telemetry snapshot to compare raw station readings with displayed power estimates.
- On Venus A in UPS operation, account for the backup load when estimating mains input. At full charge, zero reported grid power and an active backup output can indicate mains bypass. The overlay estimates grid supply in that case and suppresses the discharge forecast.
- With no direct battery-power reading, a real outage at 100% can initially look identical to bypass. The estimate can change as new telemetry arrives.

## 1.4.0 — 2026-12-04

- Open settings on the primary display and preview both rounded HUD layouts at desktop size.

- Keep the reading colors on a connection loss and add a small green/yellow signal indicator.
- Add discovery and model-specific telemetry profiles for the documented Venus Local API family.
- Add Compact rows and Thin strip layouts in the Appearance menu. Both show the energy route.
- Animate charging and discharging in opposite directions, with a static state when idle or disconnected. The charge bar animation can be turned off separately.

- Include the backup load in estimated mains input when charging a Venus A in UPS mode without solar input and without a direct battery-power reading.
- Copy the last API power reading with its timestamp for comparison with the Marstek app.
- Set a custom low-charge threshold, with 30% as the default. Windows can notify once when the charge reaches that threshold.
- Show the station charge in the optional taskbar tray icon and the battery power and backup load in its tooltip.

## 1.3.0

- Search the local network for Venus A from the connection dialog. The search uses the selected UDP port and keeps manual IPv4 entry available.
- Upgrade an installed copy in place and preserve its station settings, history, language and startup choice. Open a downloaded Setup EXE from the overlay menu.
- Uninstall an installed copy from the overlay or tray menu. Settings and history are retained.
- Keep the overlay inside the visible work area on startup, and show and log any error that prevents it from opening.
- Fix startup with a saved window position from earlier versions while preserving the station settings and saved coordinates.
- Retry a failed station poll before reporting a connection loss. Preserve and dim the last sample until a new one arrives.
- Show estimated time to the 30% warning in the overlay and time to the configured discharge limit in statistics.

## 1.2.0 — 2026-11-27

- Added English and Ukrainian to setup and the overlay alongside Russian.
- Added a language selector in setup and a persistent language menu in the overlay.
- Added a shared application and installer version, Visual Studio solution and
  Windows build workflow for GitHub.

## 1.1.0 — 2026-11-27

- Added an opt-in prompt in setup to launch the overlay when signing in to Windows.
- Remove the startup shortcut during uninstall.

## 1.0.0 — 2026-11-27

- First Windows overlay and setup build with local Venus A telemetry, runtime
  estimate, battery animation, a warning at 30%, daily statistics and a tray menu.
