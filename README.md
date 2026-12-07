# Marstek Overlay

[English](README.md) · [Українська](README.uk.md)

A compact, independent Windows 11 overlay for Marstek Venus stations. During a power outage, see the backup load and the estimated time until the battery reaches your chosen reserve, right above your work window.

**[Download for Windows (.exe)](https://github.com/malgiv/marstek-overlay-community/releases/latest/download/MarstekOverlaySetup.exe)** · [GitHub Releases](https://github.com/malgiv/marstek-overlay-community/releases) · [Windows CI](https://github.com/malgiv/marstek-overlay-community/actions/workflows/windows-build.yml)

| Compact rows | Thin strip |
| --- | --- |
| ![Compact rows](docs/images/CompactRows.png) | ![Thin strip](docs/images/ThinStrip.png) |

## Why I built it

I’m from Ukraine. During a long power outage, my Marstek Venus A ran out of charge. My PC shut down, and all I had left was my phone and an idea. What if I could see how much longer I could work, right on my monitor?

The Marstek app showed charge and power. What I missed was a time estimate at my PC’s current load. In my experience it helps to keep some energy in reserve, so the overlay counts down to a threshold you choose. I set the default to 30% to leave time to save my files and shut down.

## Quick start

1. Run the installer and choose whether to launch at Windows sign-in.
2. Enable **Local API** in the Marstek mobile app. Connect the PC and station to the same local network.
3. Open **⋯ → Station → Connection**. Search for the station or enter its IPv4 address. Use the UDP port configured on the station (default `30000`).

## Reading the overlay

At 49%, a grid reading of 0 W, battery discharge of 33 W and backup output of 33 W mean the battery is supplying the backup load. The output includes everything plugged into it. An ≈ marks a calculated power value. Remaining time uses recent discharge power and changes with load.

On a fully charged Venus A, the grid can supply the backup output through UPS bypass. With a 316 W load, the HUD may show **grid ≈ 316 W**, **battery ≈ 0 W** and **backup output 316 W**. Without a direct battery reading, the first sample after an outage can look the same.

## Station compatibility

I personally test on my own Venus A only. If another station shows incorrect readings or behaves unexpectedly, please [send a compatibility report](https://github.com/malgiv/marstek-overlay-community/issues/new?template=compatibility.yml). In **⋯ → Station**, copy the diagnostic report (called **Copy API reading** in 1.5.0). Paste it into the report and describe what the station was doing and what the Marstek app showed at the same time.

| Marstek Venus | Local API |
| --- | --- |
| A | Owner-reported on hardware |
| C, D, E, E 3.0, E Mini | Local API profiles, subject to firmware |
| E 2.0, E 4.0, E Max, E Pro, G, X | Experimental manual profiles |

Available readings vary. Venus C polls more slowly. On Venus E Mini firmware 301, enter the IP manually if discovery fails. [Marstek Local API (PDF)](https://static-eu.marstekcloud.com/ems/resource/agreement/MarstekDeviceOpenApi.pdf)

## Appearance and alerts

Open **⋯ → Appearance** to choose compact rows or a thin strip and toggle bar animation. Green beside the timestamp means connected. Yellow marks loss of contact. The station section lets you set the warning percentage and enable Windows notifications or tray status.

In **Station → Battery diagnostics**, check battery temperature, charge and discharge permissions, and the time of the reading. A dash means the station omitted that value. Enable **Appearance → Show battery temperature** to see it in the HUD.

![Appearance settings with layout and animation controls](docs/images/Settings.png)

## Installation and local data

The unsigned installer runs without administrator access. To update, run the new installer over the existing copy. Uninstall from the app menu. Settings and history are kept in `%LOCALAPPDATA%\MarstekOverlay`. The overlay reads one station over local UDP. Daily statistics use readings collected while it is running.

## Build and support

Build on Windows with the .NET 8 SDK and the .NET Framework 4.8 targeting pack.

```powershell
dotnet build MarstekOverlay.sln --configuration Release -m:1
```

Include your overlay version, station model, firmware if known, and the steps that produced the problem. [Report an issue](https://github.com/malgiv/marstek-overlay-community/issues/new/choose) · [Guide (EN)](docs/GUIDE.md) · [Changelog](CHANGELOG.md) · [Release checklist](docs/RELEASING.md) · [Interface design standard](docs/DESIGN.md)

## License and commercial use

The application and source code are available for noncommercial use under the [PolyForm Noncommercial License 1.0.0](LICENSE). Anyone, including Marstek, is welcome to write about the project and link to the [author’s release page](https://github.com/malgiv/marstek-overlay-community/releases/latest) free of charge.

Commercial use of the software or its code requires a separate paid license. Companies wishing to host the installer for their customers, distribute a build as part of a commercial product, or bundle it with hardware should [contact the author](https://github.com/malgiv/marstek-overlay-community/issues/new) to agree on terms in advance.

Partners are asked to link to the release page so visitors can see the author, version and release notes. If you would like a button on your site to download the file directly, please discuss that arrangement with the author.

## Voluntary donations

If Marstek Overlay has been useful to you, you can [support its development with a donation](https://send.monobank.ua/jar/8QbxSen37X). Thank you! 💛💙
