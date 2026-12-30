# HeatBar

A [Fan Control](https://github.com/Rem0o/FanControl.Releases) plugin that turns addressable RGB into **temperature gauges** through [OpenRGB](https://openrgb.org). It's made for the light bars on RAM sticks, but works on anything OpenRGB can control LED by LED: fans, LED strips, a GPU or motherboard zone.

### [⬇ Download the latest release](https://github.com/spdweb/HeatBar/releases/latest)

Get the `HeatBar-<version>.zip` file under **Assets**. It includes the plugin and a [step-by-step setup guide (PDF)](docs/guide/HeatBar-Setup-Guide.pdf).

- **Idle:** your RAM keeps its normal lighting (an OpenRGB profile or a fixed color).
- **Under load** (for example, the GPU warms up when a game starts): the sticks switch to gauges that fill up from the bottom as the temperature rises.
- **Cooled down:** the normal lighting comes back.

**The colors are up to you.** Idle is whatever lighting you already use (the orange in the pictures is just one person's setup), and Thermometer gauges can fill and empty in any colors to match your build. See [Match your build](#match-your-build).

By default, stick 1 shows the CPU temperature and stick 2 the GPU temperature. You can have any number of gauges, on any OpenRGB device, zone or LED range.

## Gauge styles

Each gauge picks its own style with `"Style"` in `HeatBar.json`:

| Style | Looks like |
|---|---|
| `Redline` (default config) | Like a race car's shift lights climbing toward the redline. The bar turns **dim white**. As the temperature rises, LEDs light up from the bottom in **green, then yellow, then red** at the top, each LED in the color of its position. `"Blend": "Smooth"` blends the colors gradually along the bar; `"Blend": "Thirds"` uses three solid bands. |
| `Thermometer` | The bar turns **green**, and **red** fills it from the bottom, like a mercury thermometer. Colors set with `EmptyColor` and `FillColor`. |

| Redline | Thermometer | Four gauges on two sticks |
|:---:|:---:|:---:|
| <img src="docs/guide/images/02-thumb-redline.png" width="180" alt="Two sticks as Redline gauges at 70% and 100%"> | <img src="docs/guide/images/03-thumb-thermometer.png" width="180" alt="Two sticks as Thermometer gauges at 50% and 80%"> | <img src="docs/guide/images/04-thumb-split.png" width="180" alt="Each stick split into two 5-LED Thermometer gauges"> |
| GPU 70%, CPU 100% | GPU 50%, CPU 80% | Each stick split in half with `FirstLed` and `LedCount` |

Example: the CPU stick as a Redline in three solid bands, and the GPU stick as a Thermometer that fills with orange instead of red (leave out `FillColor` to keep the red):

```jsonc
"Gauges": [
  {
    "ControlName": "HeatBar - CPU",
    "Device": { "Type": "DRAM", "Index": 0 },
    "Style": "Redline",
    "Blend": "Thirds"
  },
  {
    "ControlName": "HeatBar - GPU",
    "Device": { "Type": "DRAM", "Index": 1 },
    "Style": "Thermometer",
    "FillColor": "FF8000"
  }
]
```

### Empty color

The **empty** part of the gauge is the LEDs above the fill: the part that isn't lit yet. It works the same in both styles. Set its color with `EmptyColor` and how bright it is with `EmptyBrightness` (0–100%).

If you leave both out, you get the style's default: **dim white at 15%** for Redline, **green at full brightness** for Thermometer. If you pick your own `EmptyColor`, it shows at full brightness, so you'll usually want to add an `EmptyBrightness` too.

| You want | Settings |
|---|---|
| Dim white (Redline default) | *(nothing)*, same as `"EmptyColor": "FFFFFF", "EmptyBrightness": 15` |
| Dark until the gauge lights up | `"EmptyBrightness": 0` |
| Dim purple | `"EmptyColor": "800080", "EmptyBrightness": 20` |
| Dim pink | `"EmptyColor": "FF1493", "EmptyBrightness": 15` |
| Thermometer with dim green | `"EmptyBrightness": 25` |
| Thermometer with only the red showing | `"EmptyBrightness": 0` |

LEDs don't look linear: 15% often looks brighter than you'd expect, so start low and adjust.

Example: the CPU stick's empty part in dim purple, and the GPU stick's in white at 20% instead of 15%. Each setting goes inside its gauge's `{ ... }` block, so every gauge can look different:

```jsonc
"Gauges": [
  {
    "ControlName": "HeatBar - CPU",
    "Device": { "Type": "DRAM", "Index": 0 },
    "EmptyColor": "800080",
    "EmptyBrightness": 20
  },
  {
    "ControlName": "HeatBar - GPU",
    "Device": { "Type": "DRAM", "Index": 1 },
    "EmptyBrightness": 20
  }
]
```

### Match your build

A Thermometer gauge can use **any two colors**: `FillColor` for the part that fills up, and `EmptyColor` for the rest, with `EmptyBrightness` to dim it. Pick colors that match the rest of your lighting. (Redline always climbs green, yellow, red, like shift lights; only its empty color can change.)

| Ice blue | Purple haze | Stealth white | Sunset |
|:---:|:---:|:---:|:---:|
| <img src="docs/guide/images/05-scheme-ice.png" width="140" alt="Blue gauges on dim white"> | <img src="docs/guide/images/06-scheme-purple.png" width="140" alt="Purple gauges on dim pink"> | <img src="docs/guide/images/07-scheme-white.png" width="140" alt="White gauges, dark when empty"> | <img src="docs/guide/images/08-scheme-sunset.png" width="140" alt="Red-orange gauges on dim amber"> |

Copy a scheme's settings into each gauge's `{ ... }` block, next to `"Style": "Thermometer"`:

| Scheme | Settings |
|---|---|
| Ice blue | `"FillColor": "00A0FF", "EmptyColor": "FFFFFF", "EmptyBrightness": 10` |
| Purple haze | `"FillColor": "A000FF", "EmptyColor": "FF1493", "EmptyBrightness": 15` |
| Stealth white | `"FillColor": "FFFFFF", "EmptyBrightness": 0` |
| Sunset | `"FillColor": "FF2000", "EmptyColor": "FFA000", "EmptyBrightness": 20` |

Example: both sticks in Ice blue:

```jsonc
"Gauges": [
  {
    "ControlName": "HeatBar - CPU",
    "Device": { "Type": "DRAM", "Index": 0 },
    "Style": "Thermometer",
    "FillColor": "00A0FF",
    "EmptyColor": "FFFFFF",
    "EmptyBrightness": 10
  },
  {
    "ControlName": "HeatBar - GPU",
    "Device": { "Type": "DRAM", "Index": 1 },
    "Style": "Thermometer",
    "FillColor": "00A0FF",
    "EmptyColor": "FFFFFF",
    "EmptyBrightness": 10
  }
]
```

Colors are six hex digits, `RRGGBB`, the same codes OpenRGB shows in its color picker. Each gauge has its own colors, so the two sticks don't have to match. Your idle lighting is separate: it's whatever OpenRGB profile or color you set in the `Idle` section.

### Starting point

As soon as the gauges turn on, each gauge's **bottom LED glows** at half brightness in its fill color (green for Redline, the `FillColor` for Thermometer), even at 0%. That shows where each gauge starts, which helps most when a stick is split into two gauges. Once the reading passes the first LED, the gauge fills as usual. Change it per gauge with `"BaseGlow"`: `0` turns it off, `100` lights the bottom LED fully.

**You don't need to add it to your file:** a gauge without a `BaseGlow` line uses the default, 50. To change it, put the line inside that gauge's block. For example, a dimmer starting point on the CPU stick and none on the GPU stick:

```jsonc
"Gauges": [
  {
    "ControlName": "HeatBar - CPU",
    "Device": { "Type": "DRAM", "Index": 0 },
    "BaseGlow": 30
  },
  {
    "ControlName": "HeatBar - GPU",
    "Device": { "Type": "DRAM", "Index": 1 },
    "BaseGlow": 0
  }
]
```

### Smooth fill

With `"SmoothFill": true` (the default), the next LED fades in gradually as the temperature approaches it, so the gauge creeps up the bar instead of jumping one LED at a time.

Unlike the style and color settings, `SmoothFill` applies to every gauge, so it goes above the `"Gauges"` list, not inside a gauge's block. For example, to turn the fade-in off and flip a GPU stick that fills from the top:

```jsonc
"SmoothFill": false,
// ...the other settings already in your file...
"Gauges": [
  {
    "ControlName": "HeatBar - CPU",
    "Device": { "Type": "DRAM", "Index": 0 }
  },
  {
    "ControlName": "HeatBar - GPU",
    "Device": { "Type": "DRAM", "Index": 1 },
    "FillFrom": "LastLed"
  }
]
```

| Idle | Gauges |
|---|---|
| ![RAM sticks on their normal orange lighting](docs/guide/images/01-ram-idle.png) | ![Redline gauges: GPU stick at 70%, CPU stick at 100%](docs/guide/images/00-ram-gauges.png) |

## How it works

The plugin **does not read any sensors**. Fan Control already does that, and a second hardware monitor can make Fan Control lose its sensors. Instead, the plugin adds **controls** to Fan Control, and you drive them with ordinary curves, the same way you drive a fan:

| Control | What it means |
|---|---|
| `HeatBar - Enable` | Below 50%: normal lighting. 50% or more: gauges. |
| `HeatBar - CPU` | How full gauge 1 is (0–100%). |
| `HeatBar - GPU` | How full gauge 2 is (0–100%). |

So the switch-on temperature, the hysteresis and the gauge range are all curves you set up and adjust in Fan Control's UI.

The plugin is careful with the RAM's SMBus, which other software uses as well:

- It sends an update only when an LED actually changes color (a 10-LED stick changes every 10%), and at most `MaxUpdatesPerSecond` (default 4) updates per second.
- It does all OpenRGB communication on its own thread, so it never slows down or blocks Fan Control's update loop.
- If OpenRGB isn't reachable, the plugin logs it once and retries quietly.

## Requirements

- Windows, with **Fan Control** V289 or newer (the .NET 10 build; tested with V291). If you have DDR5 RAM, skip V290: it [can crash the PC](https://github.com/Rem0o/FanControl.Releases/issues/4335), which V291 fixes.
- **OpenRGB** 1.0 or newer (tested with 1.1), with the **SDK server** running (default port 6742). Running OpenRGB as a service with the SDK server enabled works well. Older versions reach RAM through the WinRing0 driver, which Windows Defender flags as vulnerable; 1.0 and later use the PawnIO driver instead.
- RGB devices that OpenRGB can control in **Direct** mode

## Install

> **New to Fan Control or OpenRGB?** Follow the step-by-step **[HeatBar Setup Guide (PDF)](docs/guide/HeatBar-Setup-Guide.pdf)**, also included in the release download. It covers installing both programs, setting up HeatBar, and creating the curves, with screenshots.

1. Download `HeatBar-<version>.zip` from the [releases](../../releases) and extract it. It contains:
   - `FanControl.HeatBar.dll`: the plugin
   - `HeatBar.json`: the config
   - `HeatBarProbe.exe`: an optional helper for finding and testing your devices (see [Find your devices](#find-your-devices))
2. Edit `HeatBar.json` (see the [configuration reference](#configuration-reference-heatbarjson)). At minimum, check:
   - the `Idle` section: the OpenRGB profile (or color) your RGB should go back to
   - each gauge's `Device`: the default uses your first and second RAM sticks, in OpenRGB's order
3. Close Fan Control.
4. Copy `FanControl.HeatBar.dll` and `HeatBar.json` into Fan Control's `Plugins` folder, for example `C:\Program Files (x86)\FanControl\Plugins`. That folder needs administrator rights. If Windows marks the DLL as downloaded from the internet, right-click it, open **Properties** and tick **Unblock**.
5. Start Fan Control. The controls appear in the **Controls** section: one Enable control plus one per gauge.

If `HeatBar.json` is missing, the plugin writes a default one next to the DLL on first start.

**Gauge filling from the top?** Depending on the motherboard and case, the sticks can be mounted either way up. Set `"FillFrom": "LastLed"` on that gauge to flip it. See [Find your devices](#find-your-devices) to check which end is which.

## Set up the curves in Fan Control

Create these curves under **Curves** and pick them on the matching controls. The temperatures are only examples.

1. **Enable**: a *Trigger* curve on your GPU temperature. Idle temperature 37 °C → 0%, load temperature 40 °C → 100%. Select it on `HeatBar - Enable`.
2. **CPU gauge**: a *Linear* curve on your CPU temperature: 40 °C → 0%, 90 °C → 100%. Select it on `HeatBar - CPU`.
3. **GPU gauge**: a *Linear* curve on your GPU temperature: 40 °C → 0%, 83 °C → 100%. Select it on `HeatBar - GPU`.

Make sure each control is enabled (its toggle is on). Disabling the Enable control returns the RAM to its idle lighting.

### Turn the gauges on from more than one sensor

A Trigger curve watches only one sensor. To show the gauges when *either* the GPU *or* the CPU gets warm:

1. Make one **Trigger** curve per sensor, each with its own idle/load temperatures and 0% / 100%. A motherboard CPU socket sensor warms slowly and reads well below the CPU's own temperature, so give it its own, lower thresholds (for example 36 °C idle, 40 °C load) and check what it actually reaches under load.
2. Make a **Mix** curve, add the Trigger curves, and set its function to **Max**.
3. Select the Mix curve on `HeatBar - Enable`.

The gauges turn on when any trigger fires, and go back to idle lighting only when all of them have dropped. The same trick (a Mix with Max) works for driving one gauge from the hottest of several sensors.

### Gauges on all the time

To show the gauges all the time, even at idle, instead of switching from the normal lighting: make a **Flat** curve with its *Fan speed* at **100%** (for example `HeatBar Always On`) and select it on `HeatBar - Enable`. The gauge curves still move the gauges with the temperature; only the switch to idle lighting goes away. Select your trigger again to go back.

There's one Enable control for all the gauges, so they always switch together: one gauge can't be always on while another uses a trigger.

**Tip:** on each HeatBar control card, raise *Step up* and *Step down*, keep *Start %* and *Stop %* at 0 and *Adjustments* at 0–100 % with no offset, so the gauges follow the temperature without lag or distortion.

**Save your setup:** if Fan Control asks to save your configuration when you close it, choose yes, or your curves and card settings are lost.

## Find your devices

Identical RAM sticks all have the same name in OpenRGB, so HeatBar tells them apart by their **Location**, the SMBus address each stick answers on (for example `I2C: PawnIO SMBus PIIX4 0, address 0x58`). There are two ways to find it.

### With OpenRGB only

1. Open OpenRGB and select a stick in the device list.
2. The **Information** tab shows its **Location**. Copy that text into the gauge's `Device` → `Location`.
3. To see which physical stick it is, set it to a color on the **Devices** tab (for example blue) and look in the case.

This doesn't tell you which end of the light bar is the "bottom"; use `simulate` below, or set a gauge and see which way it fills.

### With HeatBarProbe

`HeatBarProbe.exe` comes in the release zip. Open PowerShell or a Command Prompt **in the folder where you extracted it** (in Explorer: right-click the folder → **Open in Terminal**) and run:

```
.\HeatBarProbe list          # devices with their Location, LED count and zones; your profiles; where each gauge maps. Read-only.
.\HeatBarProbe identify 20   # for 20 s, lights each gauge's devices: gauge 1 blue, gauge 2 magenta, 3 cyan, 4 yellow,
                             # with the gauge's BOTTOM LED white. Then restores your idle lighting.
.\HeatBarProbe simulate 30 70  # runs the real plugin with gauge 1 at 30% and gauge 2 at 70% for a few seconds
.\HeatBarProbe sweep 10      # sweeps all gauges 0 -> 100 -> 0 over 10 s
```

- It uses the `HeatBar.json` in the current folder, next to the exe, or in Fan Control's `Plugins` folder (in that order). Use `--config <path>` to pick another.
- If the white LED from `identify` is at the **top**, set `"FillFrom": "LastLed"` on that gauge.
- Turn the gauges off in Fan Control (or close it) before `identify`, `simulate` or `sweep`, or the plugin may repaint the RAM underneath.
- It needs the .NET 10 runtime, which Fan Control already uses. `simulate` and `sweep` also need Fan Control installed.

## Configuration reference (`HeatBar.json`)

```jsonc
{
  "OpenRgb": {
    "Host": "127.0.0.1",          // OpenRGB SDK server
    "Port": 6742,
    "ClientName": "Fan Control HeatBar", // shown in OpenRGB's SDK client list
    "RetrySeconds": 15             // how often to retry when OpenRGB can't be reached
  },
  "EnableControlName": "HeatBar - Enable", // control name in Fan Control
  "EnableThresholdPercent": 50,    // gauges show when the Enable control is at or above this
  "MaxUpdatesPerSecond": 4,        // cap on LED updates sent to OpenRGB (all devices together)
  "KeepAliveSeconds": 30,          // while gauges show, resend them this often even if unchanged (0 = never),
                                   // so they come back if something else (e.g. a profile load) overwrote them
  "ConfirmDelaySeconds": 1,        // send each color change again after this delay (0 = off); RAM lighting on
                                   // the SMBus sometimes drops a write even though OpenRGB reports success
  "SmoothFill": true,              // fade the next LED in gradually instead of switching it on at once
  "Idle": {
    "ProfileName": "Normal",       // OpenRGB profile to load when the gauges turn off ("" = don't)
    "Color": "FF5A00"              // otherwise (or if the profile is missing): this color on every LED of the gauge devices
  },
  "Gauges": [
    {
      "ControlName": "HeatBar - CPU", // control name in Fan Control (one control per gauge)
      "Device": {                  // every field that is set must match; Index picks among the matches
        "Name": "Corsair Vengeance RGB Pro DDR4",
        "Type": "DRAM",            // OpenRGB device type: DRAM, GPU, Motherboard, LEDStrip, Cooler, ...
        "Location": "I2C: PawnIO SMBus PIIX4 0, address 0x58", // best way to tell identical sticks apart
        "Serial": null,
        "Index": 0                 // 0 = first match, in OpenRGB's device order
      },
      // ...or instead of "Device", "Devices": [ {...}, {...} ] to show this gauge on several devices
      // (see the four-stick example below)
      "Zone": null,                // optional zone name; null = whole device
      "FirstLed": 0,               // first LED of the gauge, counted from the zone (or device) start
      "LedCount": 0,               // 0 = all LEDs from FirstLed to the end of the zone (or device)
      "FillFrom": "FirstLed",      // which end is the bottom: FirstLed or LastLed
      "Style": "Redline",         // Redline or Thermometer (see Gauge styles)
      "Blend": "Smooth",           // Redline only: Smooth or Thirds
      "EmptyColor": null,          // empty part of the gauge (LEDs not lit yet), both styles;
                                   // default white (Redline) or green (Thermometer)
      "EmptyBrightness": null,     // empty part's brightness in %, both styles: 0 = off, 100 = full;
                                   // default 15 for Redline's white, otherwise 100 (including your own EmptyColor)
      "BaseGlow": 50,              // bottom LED's brightness in % at 0 %, in its fill color, both styles:
                                   // a starting point as soon as the gauges turn on; 0 = off, 100 = fully lit
      "FillColor": "FF0000"        // Thermometer only: the filling color
    }
  ]
}
```

Notes:

- The file accepts `//` comments and trailing commas.
- The LED count comes from OpenRGB, so nothing about your hardware is hard-coded.
- LEDs on a gauge device that are outside the gauge's range keep the colors they had when the gauges turned on.
- Several gauges can share one device (for example, two halves of an LED strip).
- Colors are six hex digits, `RRGGBB`.
- Changes to the file take effect after Fan Control's **Refresh sensors detection** (the round arrow button at the top right of its window), which restarts its plugins so HeatBar reads the file again. You don't have to close Fan Control. Restarting Fan Control works too.
- Devices that no gauge uses are never touched while the gauges show.

### Example: four RAM sticks

With four sticks you can show four temperatures, or mirror two. The `Location` values below are examples: use your own from `HeatBarProbe list` or OpenRGB's Information tab.

**CPU on sticks 1 and 2, GPU on sticks 3 and 4** (two controls in Fan Control):

```jsonc
"Gauges": [
  {
    "ControlName": "HeatBar - CPU",
    "Devices": [
      { "Location": "I2C: PIIX4 0, address 0x58" },
      { "Location": "I2C: PIIX4 0, address 0x59" }
    ]
  },
  {
    "ControlName": "HeatBar - GPU",
    "Devices": [
      { "Location": "I2C: PIIX4 0, address 0x5A" },
      { "Location": "I2C: PIIX4 0, address 0x5B" }
    ]
  }
]
```

**Four different temperatures** (four controls, each with its own curve, for example CPU, GPU, liquid and case):

```jsonc
"Gauges": [
  { "ControlName": "HeatBar - CPU",    "Device": { "Type": "DRAM", "Index": 0 } },
  { "ControlName": "HeatBar - GPU",    "Device": { "Type": "DRAM", "Index": 1 } },
  { "ControlName": "HeatBar - Liquid", "Device": { "Type": "DRAM", "Index": 2 } },
  { "ControlName": "HeatBar - Case",   "Device": { "Type": "DRAM", "Index": 3 } }
]
```

`"Type": "DRAM", "Index": n` means "the n-th RAM stick in OpenRGB's order" (counting from 0). It's simpler than a Location, but it can shift if a stick is added or removed. Each gauge still accepts its own `FillFrom`, colors, zone and LED range.

### Example: a gauge on a fan

Gauges aren't limited to RAM. This keeps the CPU and GPU on the sticks and adds a third gauge on one fan of a fan controller:

```jsonc
"Gauges": [
  { "ControlName": "HeatBar - CPU", "Device": { "Type": "DRAM", "Index": 0 } },
  { "ControlName": "HeatBar - GPU", "Device": { "Type": "DRAM", "Index": 1 } },
  { "ControlName": "HeatBar - Fan", "Device": { "Type": "Cooler", "Index": 0 }, "Zone": "Fan 1" }
]
```

The type and zone names are examples: `HeatBarProbe list` shows what OpenRGB calls your devices and their zones. The gauge fills around the ring from the zone's first LED; use `"FillFrom": "LastLed"` to reverse it. To show the fan's speed, give the gauge the same curve that runs the fan (the gauge follows the speed Fan Control asks for, not the measured RPM).

### Adding, renaming and removing gauges

Fan Control links each control to its curve by the control's ID, and a gauge's ID is its position in the list: `HeatBar/Gauge/0`, `HeatBar/Gauge/1`, and so on. The `ControlName` is only the label.

- **Renaming** a gauge (changing `ControlName`) is safe: it keeps its curve.
- **Add new gauges at the end** of the list.
- **Moving** a gauge, or **removing** one that isn't last, shifts every gauge after it to a new ID, so they pick up the wrong curves. If you do, pick the right curve again on each HeatBar card in Fan Control.

## Logs

The plugin writes to Fan Control's log (`log.txt` in the Fan Control folder), with lines prefixed `[HeatBar]`. At startup it logs which OpenRGB device each gauge is mapped to.

## Behavior notes

- When Fan Control closes or reloads its plugins, the plugin restores the idle lighting first. If Fan Control is killed or crashes, the RAM keeps the last gauge colors until the next idle restore, or until OpenRGB loads its profile (for example at the next boot).
- The plugin puts gauge devices in OpenRGB's direct (custom) mode while the gauges show.

## Build from source

1. Install the .NET 10 SDK.
2. Copy `FanControl.Plugins.dll` from your Fan Control folder into `lib\`. It's Fan Control's API assembly: the build references it, but it's never shipped.
3. Run `.\build.ps1`. It produces:
   - `dist\`: the plugin DLL and `HeatBarProbe.exe`, plus a `HeatBar.json` for your own machine (created from the default the first time, then left alone so your edits survive rebuilds)
   - `release\HeatBar-<version>.zip`: the files for a GitHub release, with the default config
4. To run the helper from source: `dotnet run --project tools\HeatBarProbe -- list`

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for what changed in each version.

## License

HeatBar is released under the [MIT License](LICENSE).
