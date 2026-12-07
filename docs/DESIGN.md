# Marstek Overlay design standard

Every new or revised project-owned interface must follow this standard. It covers both HUD layouts, settings, diagnostics, statistics, setup, update and removal screens, and application and tray icons. Use the same mark and actual application captures on the repository and release pages. Native Windows notifications and system dialogs follow the user's OS appearance.

## Themes and color

Dark is the baseline. The planned Appearance selector offers Dark, Light and Windows system. Preserve the current dark appearance when upgrading from a version without a preference. Save an explicit selection, update open views together and react to an OS theme change in system mode. Respect Windows high contrast and visible keyboard focus in every mode.

Resolve colors by role from one shared palette in the theme implementation, including custom drawing, tooltips, charts and scrollbars. These are the target colors for opaque surfaces.

| Role | Dark | Light |
| --- | --- | --- |
| Window or HUD surface | #111416 | #F4F6F7 |
| Raised settings group | #1F2428 | #FFFFFF |
| Primary text | #F2F7FC | #182126 |
| Secondary text | #A5B9CC | #465762 |
| Decorative separator | #303940 | #CCD4D8 |
| Interaction accent and focus | #80CFBD | #006959 |
| Connected or charging | #4FDEAB | #00734E |
| Attention or lost contact | #FFB850 | #815000 |
| Critical or low-charge warning | #FF6F83 | #AA2941 |

Pair state colors with a label, icon, direction or timestamp. When contact is lost, keep the last reading and show its age or sample time. Use a dash for unavailable data and ≈ for estimates. Keep text contrast at least 4.5:1 for normal text and 3:1 for large text. Essential control boundaries and focus indicators need 3:1 against their surroundings. Check the composited HUD over both light and dark desktop content.

## Layout and typography

- Specify geometry in logical pixels at 96 DPI. Use a 4 px spacing grid, 8 px between related controls, 16 px inside settings groups and 24 px for primary window gutters. Align the application title with the navigation labels.
- Use an 8 px radius for floating windows and HUD panels, 4 px for settings groups and buttons, and square exterior edges for snapped and maximized windows.
- Use Segoe UI or the Windows UI fallback. Use 20–24 px for page headings, 14 px for settings rows and 12 px for secondary descriptions. In the compact HUD, give charge percentage and power values priority and keep units adjacent to values.
- Settings use left navigation and one content column. Put the label and optional explanation on the left and the current value or control on the right. Show selection, hover, focus, pressed and disabled states. Keep title-bar controls recognizable and keyboard accessible.
- Preserve Compact rows and Thin strip as alternative views of the same readings. Use the production HUD renderer at desktop scale for previews. Label sample data and compare layouts with identical values.
- Animate the charge bar in the direction of flow. Honor its separate switch and Windows reduced-motion preference. During a connection gap, continue the last known flow animation for up to five minutes from the last valid reading, then stop it. Show a green, yellow or red Wi-Fi glyph beside the last sample time for connected, delayed or offline states. Use one tooltip over the glyph and time to explain the state and sample age. Use text and arrows so direction remains understandable with animation off.
- Use one recognizable logo silhouette across the application, installer and taskbar. Simplify small icon sizes and preserve legibility of the optional tray percentage.

## Review before shipping a visual change

Verify affected screens in both themes once Light ships. Check 100%, 150% and 200% DPI, keyboard focus, high contrast, and the longest supported translations. For telemetry changes, review charging, discharging, idle, low charge, missing values and lost contact. For theme changes, also verify switching with settings and HUD open, preference persistence after restart, and the system-theme response. Refresh published screenshots when the actual interface changes.
