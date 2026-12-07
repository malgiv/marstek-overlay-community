# Marstek Overlay

A compact, always-on-top Windows 11 HUD for Marstek Venus batteries. It reads the
station's Local API over UDP and displays grid flow, battery power and backup
output separately. The battery bar shows the direction of energy flow. During discharge,
the HUD estimates time to the low-charge warning from the last minute of battery power.
The default warning threshold is 30%. The statistics window shows the
estimate to the configured discharge limit.

The interface and installer are available in English, Ukrainian and Russian.
Open **⋯ → Application** to change the language.

## Install and connect

1. Run `MarstekOverlaySetup.exe` from the README download link and select a language.
2. Choose whether the overlay should start when you sign in to Windows.
3. Enable **Local API** in the Marstek mobile app. Connect the station and PC
   to the same local network.
4. Open **⋯ → Station → Connection** and search for the station or enter its IPv4 address and UDP port. The default port is `30000`.

Setup requires no administrator access and uses the .NET Framework included
with Windows 11. The binaries are unsigned. To install over an earlier
version with a setup build that supports in-place upgrades, open the new
Setup EXE and confirm **Update**. Setup closes the installed overlay and
reopens it when the update is done. Station settings, recorded statistics,
language and the startup choice are retained. From a build with **Update from
file…**, you can also open the downloaded Setup EXE from **⋯ → Application**.
The standalone EXE can be run directly with `--demo`.

To remove an installed copy, select **Uninstall Marstek Overlay…** under **⋯ → Application** or in the tray menu and confirm. Setup removes the program, shortcuts and startup entry.
Settings and history are kept for a future installation.

If the displayed power direction differs from the mobile app, use the grid
or battery direction option in **Connection**. When the station omits its
battery power reading, the HUD estimates it from available power flows and
marks the result with ≈. If the station has a configured discharge floor,
enter that percentage under **Discharge limit** for the runtime estimate.
The warning is independent of that limit. Set its percentage, enable Windows
notifications or turn on the taskbar battery icon under **Warnings and taskbar…**.
Hover over the icon to see battery power and backup output load.

Open **Station → Battery diagnostics** for battery temperature, permissions, power, operating mode and sample time. Firmware may omit individual fields. A restriction alone does not identify the reason for protection. Use **Station → Copy diagnostic report** to compare raw and displayed power.

In **Appearance**, choose **Compact rows** or **Thin strip**. Both show the
energy route and a color-coded charge bar. Turn off **Animate the charge bar**
to keep the bar still while the energy route remains visible.

The overlay stays above normal desktop windows. Exclusive fullscreen games
can cover it. The tray menu can hide the HUD or make it click-through.
Daily statistics are calculated from readings collected while the overlay is
running. The app makes read-only requests to the station.

[Marstek Local API documentation](https://static-eu.marstekcloud.com/ems/resource/agreement/MarstekDeviceOpenApi.pdf)

## Devices

| Model | Local monitoring |
| --- | --- |
| Venus A and D | Discovery and live grid, battery, backup and available solar power |
| Venus C | Discovery and live energy status with slower polling for firmware that shares a Wi-Fi channel with its meter |
| Venus E and E 3.0 | Discovery and live readings if Local API is available on the device |
| Venus E Mini | Live readings, including the fixed-port transport used by firmware 301. Enter the IP manually if broadcast discovery finds nothing |
| Venus E 2.0, E 4.0, E Max, E Pro, G and X | Experimental manual profiles for devices that answer the standard Venus UDP commands |

Use the station model selector if a firmware does not expose a recognizable
model string. This overlay polls one selected station at a time. Available
readings depend on the model and firmware. Use the documented read-only Local
API on the LAN.

[Device list in the Marstek Local API](https://static-eu.marstekcloud.com/ems/resource/agreement/MarstekDeviceOpenApi.pdf#page=21)

## Develop

Open `MarstekOverlay.sln` in Visual Studio 2022 with the .NET desktop workload,
or use the .NET 8 SDK and the .NET Framework 4.8 targeting pack on Windows.

```powershell
dotnet build MarstekOverlay.sln --configuration Release -m:1
```

- App output is under `bin/MarstekOverlay/Release/net48/`.
- Installer output is under `bin/MarstekOverlaySetup/Release/net48/`.
- The three translations are maintained together in `Localization.cs`.

For tagging, Windows checks and publishing the installer, follow the [release checklist](RELEASING.md).
