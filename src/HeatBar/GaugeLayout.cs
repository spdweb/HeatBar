using HeatBar.OpenRgb;

namespace HeatBar;

/// <summary>One gauge placed on one OpenRGB device: which LEDs (device-wide indexes) it covers.</summary>
public sealed record GaugePlacement(int GaugeIndex, GaugeConfig Config, OpenRgbDevice Device, int Start, int Count);

public static class GaugeLayout
{
    /// <summary>
    /// Places every configured gauge on the devices it targets. Problems (no matching device, bad zone or
    /// LED range) are reported through <paramref name="warn"/> and that placement is skipped.
    /// </summary>
    public static List<GaugePlacement> Place(HeatBarConfig config, IReadOnlyList<OpenRgbDevice> devices, Action<string> warn)
    {
        var result = new List<GaugePlacement>();
        for (var i = 0; i < config.Gauges.Count; i++)
        {
            var gc = config.Gauges[i];
            foreach (var selector in gc.Targets())
            {
                var dev = selector.Find(devices);
                if (dev == null)
                {
                    warn($"Gauge '{gc.ControlName}': no OpenRGB device matches ({selector}). Skipping it.");
                    continue;
                }

                int zoneStart = 0, zoneCount = dev.LedCount;
                if (!string.IsNullOrEmpty(gc.Zone))
                {
                    var zone = dev.Zones.FirstOrDefault(z => string.Equals(z.Name, gc.Zone, StringComparison.OrdinalIgnoreCase));
                    if (zone == null)
                    {
                        warn($"Gauge '{gc.ControlName}': device \"{dev.Name}\" has no zone \"{gc.Zone}\" (zones: {string.Join(", ", dev.Zones.Select(z => z.Name))}). Skipping it.");
                        continue;
                    }
                    zoneStart = zone.StartLed;
                    zoneCount = zone.LedCount;
                }

                var count = gc.LedCount > 0 ? gc.LedCount : zoneCount - gc.FirstLed;
                if (count <= 0 || gc.FirstLed + count > zoneCount)
                {
                    warn($"Gauge '{gc.ControlName}': LED range {gc.FirstLed}+{gc.LedCount} doesn't fit the {zoneCount} LEDs on \"{dev.Name}\". Skipping it.");
                    continue;
                }

                var overlap = result.FirstOrDefault(p => p.Device.Index == dev.Index &&
                                                         p.Start < zoneStart + gc.FirstLed + count && zoneStart + gc.FirstLed < p.Start + p.Count);
                if (overlap != null)
                    warn($"Gauge '{gc.ControlName}' overlaps gauge '{overlap.Config.ControlName}' on device {dev}. The later gauge wins on the shared LEDs.");

                result.Add(new GaugePlacement(i, gc, dev, zoneStart + gc.FirstLed, count));
            }
        }
        return result;
    }
}
