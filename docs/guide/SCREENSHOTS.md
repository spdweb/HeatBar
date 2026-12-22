# Screenshots for the setup guide

> **Status (2026-12-15):** all screenshots are captured. `art\render-art.ps1` draws the two RAM pictures; `art\capture-window.ps1` captures app windows (use `-Screen` for Fan Control, which runs as admin). Also added: `11b-openrgb-profile-editor.png`. `12` is now the **SDK Client** tab (OpenRGB 1.1 runs the server as a service).


Save each one in `docs\guide\images\` with exactly this file name, then run `docs\guide\build-guide.ps1` to rebuild the PDF. Missing ones show as dashed placeholders.

Tips: use **Win + Shift + S** to snip a window or region. PNG for screens, JPG for photos. Crop to the part that matters. Hide anything personal.

| File | Where in the guide | What to capture |
|---|---|---|
| `00-ram-gauges.png` | Cover and intro | Done: illustration made by `art\render-art.ps1` (no photo needed) |
| `01-ram-idle.png` | Intro | Done: illustration made by `art\render-art.ps1` (no photo needed) |
| `02-thumb-redline.png` | Customize: Gauge style | Done: thumbnail made by `art\render-art.ps1` |
| `03-thumb-thermometer.png` | Customize: Gauge style | Done: thumbnail made by `art\render-art.ps1` |
| `04-thumb-split.png` | Customize: Gauge style | Done: thumbnail made by `art\render-art.ps1` (two 5-LED gauges per stick) |
| `05-scheme-ice.png` … `08-scheme-sunset.png` | Customize: Match your build | Done: color-scheme thumbnails made by `art\render-art.ps1` |
| `10-openrgb-devices-ram.png` | 1.2 | OpenRGB **Devices** tab with a RAM stick selected |
| `11-openrgb-save-profile.png` | 1.3 | The **Save Profile** button / dialog with the name `Normal` |
| `12-openrgb-sdk-client.png` | 1.4 | **SDK Server** tab with the server running on port 6742 |
| `13-openrgb-startup-settings.png` | 1.5 | **Settings** with start at login, minimized, start server and load profile |
| `20-fancontrol-main.png` | Part 2 | Fan Control's main window (sensors and controls visible) |
| `30-plugins-folder.png` | 3.3 | File Explorer on `...\FanControl\Plugins` with the two HeatBar files |
| `31-fancontrol-heatbar-controls.png` | 3.3 | The three HeatBar control cards before curves are assigned |
| `32-probe-identify.png` | 3.4 | Terminal running `.\HeatBarProbe identify 20` |
| `40-curve-trigger.png` | 4.1 | The trigger curve with GPU sensor, 40 / 45 °C, 0% / 100% |
| `41-curve-linear.png` | 4.2 | A linear gauge curve with its min/max |
| `42-controls-assigned.png` | 4.3 | The HeatBar cards with curves selected and switched on |
| `43-control-card-settings.png` | 4.3 | A control card's settings showing Step up / Step down, Offset, Minimum |
| `33-refresh-button.png` | 3.4 | Fan Control's top-right buttons, with **Refresh sensors detection** (round arrow) circled |
| `44-curve-mix.png` | 4.4 | A Mix curve with two triggers and function **Max** |
| `45-add-menu.png` | 4.5 | The **+** menu open, showing Custom Sensors and Curves (Flat among them) |
| `46-curve-flat.png` | 4.5 | A Flat curve with Fan speed at 100 % |

## While you take them, check the wording

The guide describes OpenRGB and Fan Control screens from general knowledge. As you go through setup from scratch, note anything that's named or placed differently in your versions (OpenRGB 1.1, Fan Control V289), for example:

- OpenRGB: the **Save Profile** button, the **SDK Server** tab and **Start Server**, the startup options in **Settings**, the driver prompt on first start
- Fan Control: the **+** button for curves, the curve field names (Idle/Load temperature and speed, min/max), the **Mix** curve's function list, where **Step up / Step down** live on a control card
