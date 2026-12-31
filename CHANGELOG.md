# Changelog

All notable changes to HeatBar. Versions follow [semantic versioning](https://semver.org).

## [Unreleased]

### Fixed

- **Timeout while reading the device list** ([#1](https://github.com/spdweb/HeatBar/issues/1)). One slow or silent OpenRGB device made HeatBar and HeatBarProbe give up on all of them. HeatBar now waits up to 30 seconds, asks again if a device doesn't answer, and skips any that never do. The plugin keeps checking for a skipped device and uses it once it answers. The probe and the log say which device was skipped.

### Changed

- **Docs.** HeatBar now asks for OpenRGB 1.0 or newer (it said 0.9). Older versions use the WinRing0 driver, which Windows Defender flags; 1.0 and later use PawnIO.
- **Docs.** The README and setup guide show where `BaseGlow` goes, and say that it's on at 50 without being in HeatBar.json.

## [0.9.2] - 2026-12-21

### Added

- **Starting point (`BaseGlow`).** When the gauges turn on, each gauge's bottom LED now glows at half brightness in its fill color, even at 0 %, so you can see where every gauge starts. Set `"BaseGlow"` per gauge: 0 turns it off, 100 lights the bottom LED fully. Default 50.

### Changed

- **Config error message.** It now says to use Fan Control's *Refresh sensors detection* after fixing HeatBar.json. The refresh restarts the plugins, so HeatBar reads the file again without closing Fan Control.
- **Docs.** The README and setup guide say to refresh sensor detection after editing HeatBar.json, instead of restarting Fan Control, with a picture of the button. New in the docs: a *Match your build* section with ready-made color schemes, thumbnails of each gauge style and of four gauges on two sticks, how to keep the gauges on all the time, examples showing where each setting goes, and a reminder to save your Fan Control configuration.

## [0.9.1] - 2026-12-15

### Fixed

- **Lighting stuck in gauge mode after Fan Control crashes.** If Fan Control closed unexpectedly while the gauges were showing, the lighting stayed stuck in gauge mode, frozen at the last reading, even after Fan Control was started again. HeatBar now restores your normal lighting when it starts with the gauges off: as soon as Fan Control reports the Enable control is off, or after 10 seconds at most.

### Added

- **Shutdown log line.** HeatBar writes `[HeatBar] Fan Control is closing` to Fan Control's log on every normal shutdown. If that line is missing before a restart, Fan Control didn't close normally.

## [0.9.0] - 2026-12-15

First public release.

- Fan Control plugin that turns addressable RGB (made for RAM light bars) into temperature gauges through the OpenRGB SDK.
- Gauge styles: **Redline** (green, yellow, red, with a smooth or three-band blend) and **Thermometer**.
- Any number of gauges, on any OpenRGB device, zone or LED range; one gauge can span several devices.
- Configurable background color and brightness, fill direction and smooth fade-in.
- Idle lighting restored from an OpenRGB profile or a fixed color, with a confirmation write in case the hardware drops one.
- HeatBarProbe helper: list devices, identify sticks, simulate and sweep gauges.
- Step-by-step setup guide (PDF).

[0.9.2]: https://github.com/spdweb/HeatBar/releases/tag/v0.9.2
[0.9.1]: https://github.com/spdweb/HeatBar/releases/tag/v0.9.1
[0.9.0]: https://github.com/spdweb/HeatBar/releases/tag/v0.9.0
