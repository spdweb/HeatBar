using System.Text.Json;
using System.Text.Json.Serialization;
using HeatBar.OpenRgb;

namespace HeatBar;

public sealed class HeatBarConfig
{
    public const string FileName = "HeatBar.json";

    public OpenRgbSettings OpenRgb { get; set; } = new();

    /// <summary>Name of the on/off control in Fan Control.</summary>
    public string EnableControlName { get; set; } = "HeatBar - Enable";

    /// <summary>Gauges show when the enable control is at or above this percent.</summary>
    public double EnableThresholdPercent { get; set; } = 50;

    /// <summary>Most LED updates sent to OpenRGB per second (all devices together).</summary>
    public double MaxUpdatesPerSecond { get; set; } = 4;

    /// <summary>While gauges are showing, resend the unchanged colors this often (0 = never). Repaints the gauges if something else, such as a profile load after sleep, overwrote them.</summary>
    public double KeepAliveSeconds { get; set; } = 30;

    /// <summary>Send every color change a second time after this many seconds (0 = off), in case the hardware dropped the first write.</summary>
    public double ConfirmDelaySeconds { get; set; } = 1;

    /// <summary>Fade the next LED in gradually as the level rises toward it, instead of switching it on at once.</summary>
    public bool SmoothFill { get; set; } = true;

    public IdleSettings Idle { get; set; } = new();

    public List<GaugeConfig> Gauges { get; set; } = [];

    public static HeatBarConfig CreateDefault() => new()
    {
        Gauges =
        [
            new GaugeConfig { ControlName = "HeatBar - CPU", Style = GaugeStyle.Redline, Device = new DeviceSelector { Type = "DRAM", Index = 0 } },
            new GaugeConfig { ControlName = "HeatBar - GPU", Style = GaugeStyle.Redline, Device = new DeviceSelector { Type = "DRAM", Index = 1 } },
        ],
    };

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Loads the config, writing the default one first if the file does not exist.</summary>
    public static HeatBarConfig LoadOrCreate(string path, Action<string> log)
    {
        if (!File.Exists(path))
        {
            var def = CreateDefault();
            try
            {
                File.WriteAllText(path, JsonSerializer.Serialize(def, JsonOptions));
                log($"No config found, wrote the default one to {path}");
            }
            catch (Exception ex)
            {
                log($"No config found and could not write the default one to {path}: {ex.Message}. Using defaults.");
            }
            return def;
        }
        return Load(path);
    }

    /// <summary>Loads and validates an existing config file.</summary>
    public static HeatBarConfig Load(string path)
    {
        HeatBarConfig config;
        try
        {
            config = JsonSerializer.Deserialize<HeatBarConfig>(File.ReadAllText(path), JsonOptions)
                     ?? throw new InvalidDataException("Config file is empty");
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is long line ? $"line {line + 1}" : "unknown line";
            var hint = ex.Path switch
            {
                { } p when p.EndsWith(".Style") => " Style must be Redline or Thermometer.",
                { } p when p.EndsWith(".Blend") => " Blend must be Smooth or Thirds.",
                { } p when p.EndsWith(".FillFrom") => " FillFrom must be FirstLed or LastLed.",
                _ => "",
            };
            throw new InvalidDataException($"{Path.GetFileName(path)} {where} ({ex.Path}) has an invalid value.{hint}", ex);
        }
        config.Validate();
        return config;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(EnableControlName)) throw new InvalidDataException("EnableControlName is empty");
        if (MaxUpdatesPerSecond <= 0) throw new InvalidDataException("MaxUpdatesPerSecond must be above 0");
        if (Idle.Color != null) RgbColor.Parse(Idle.Color);
        if (string.IsNullOrWhiteSpace(Idle.ProfileName) && Idle.Color == null)
            throw new InvalidDataException("Idle needs a ProfileName, a Color, or both");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { EnableControlName };
        foreach (var g in Gauges)
        {
            if (string.IsNullOrWhiteSpace(g.ControlName)) throw new InvalidDataException("A gauge has no ControlName");
            if (!names.Add(g.ControlName)) throw new InvalidDataException($"Control name '{g.ControlName}' is used twice");
            if (g.EmptyBrightness is < 0 or > 100)
                throw new InvalidDataException($"Gauge '{g.ControlName}': EmptyBrightness must be between 0 and 100");
            if (g.BaseGlow is < 0 or > 100)
                throw new InvalidDataException($"Gauge '{g.ControlName}': BaseGlow must be between 0 and 100");
            g.EffectiveEmptyColor();
            RgbColor.Parse(g.FillColor);
            if (g.FirstLed < 0 || g.LedCount < 0) throw new InvalidDataException($"Gauge '{g.ControlName}': FirstLed and LedCount can't be negative");
            if (g.Device != null && g.Devices is { Count: > 0 })
                throw new InvalidDataException($"Gauge '{g.ControlName}': use either Device or Devices, not both");
            if (g.Targets().Count == 0)
                throw new InvalidDataException($"Gauge '{g.ControlName}': needs a Device (or a Devices list)");
        }
    }
}

public sealed class OpenRgbSettings
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 6742;
    public string ClientName { get; set; } = "Fan Control HeatBar";
    /// <summary>How often to retry when OpenRGB can't be reached.</summary>
    public double RetrySeconds { get; set; } = 15;
}

public sealed class IdleSettings
{
    /// <summary>OpenRGB profile to load when the gauges turn off. Leave empty to use Color instead.</summary>
    public string? ProfileName { get; set; } = "Normal";

    /// <summary>Color (hex RRGGBB) for every LED on the gauge devices when the gauges turn off. Used when ProfileName is empty or that profile can't be found.</summary>
    public string? Color { get; set; } = "FF5A00";
}

public enum FillFrom
{
    /// <summary>The gauge's first LED is the bottom: red fills from the first LED upward.</summary>
    FirstLed,
    /// <summary>The gauge's last LED is the bottom: red fills from the last LED downward.</summary>
    LastLed,
}

public sealed class GaugeConfig
{
    /// <summary>Name of the control in Fan Control that drives this gauge (0-100%).</summary>
    public string ControlName { get; set; } = "";

    /// <summary>The device this gauge is shown on.</summary>
    public DeviceSelector? Device { get; set; }

    /// <summary>Instead of Device: several devices that all show this same gauge (for example two sticks for the CPU).</summary>
    public List<DeviceSelector>? Devices { get; set; }

    /// <summary>The device selectors this gauge is shown on.</summary>
    public List<DeviceSelector> Targets() =>
        Devices is { Count: > 0 } ? Devices : Device != null ? [Device] : [];

    /// <summary>Optional zone name on the device. Empty = the whole device.</summary>
    public string? Zone { get; set; }

    /// <summary>First LED of the gauge, counted from the start of the zone (or device).</summary>
    public int FirstLed { get; set; } = 0;

    /// <summary>Number of LEDs in the gauge. 0 = all LEDs from FirstLed to the end of the zone (or device).</summary>
    public int LedCount { get; set; } = 0;

    public FillFrom FillFrom { get; set; } = FillFrom.FirstLed;

    /// <summary>How the gauge looks. Thermometer: green, filling with red. Redline: dim white, lighting up green, yellow, red.</summary>
    public GaugeStyle Style { get; set; } = GaugeStyle.Thermometer;

    /// <summary>Redline style only: Smooth color shift along the bar, or three hard bands.</summary>
    public RedlineBlend Blend { get; set; } = RedlineBlend.Smooth;

    /// <summary>Background color of unlit LEDs, both styles. Default: white (Redline) or green (Thermometer).</summary>
    public string? EmptyColor { get; set; }

    /// <summary>
    /// Brightness of the background in percent (0 = off/black, 100 = EmptyColor as written), both styles.
    /// Default: 15 for Redline's default white; otherwise 100.
    /// </summary>
    public double? EmptyBrightness { get; set; }

    /// <summary>
    /// Brightness in percent of the gauge's bottom LED, in its fill color, while the reading is below one LED,
    /// so the gauge shows a starting point as soon as it turns on (0 = off, 100 = fully lit). Both styles. Default 50.
    /// </summary>
    public double BaseGlow { get; set; } = 50;

    /// <summary>Thermometer style only: color that fills the gauge.</summary>
    public string FillColor { get; set; } = "FF0000";

    /// <summary>The background color actually shown: EmptyColor (or the style's default) dimmed by EmptyBrightness.</summary>
    public RgbColor EffectiveEmptyColor()
    {
        var baseColor = RgbColor.Parse(EmptyColor ?? (Style == GaugeStyle.Redline ? "FFFFFF" : "00FF00"));
        var brightness = EmptyBrightness ?? (Style == GaugeStyle.Redline && EmptyColor == null ? 15 : 100);
        return baseColor.Scale(brightness / 100.0);
    }
}

public enum GaugeStyle
{
    /// <summary>Green bar; red fills it from the bottom.</summary>
    Thermometer,
    /// <summary>Dim white bar; lit LEDs show green at the bottom, yellow in the middle, red at the top.</summary>
    Redline,
}

public enum RedlineBlend
{
    /// <summary>Gradual shift from green through yellow to red.</summary>
    Smooth,
    /// <summary>Bottom third green, middle third yellow, top third red.</summary>
    Thirds,
}

/// <summary>
/// Picks an OpenRGB device. Every field that is set must match; Index then picks among the matches
/// (0 = first, in OpenRGB's device order). Use Location to tell identical devices apart.
/// </summary>
public sealed class DeviceSelector
{
    public string? Name { get; set; }
    /// <summary>OpenRGB device type, for example DRAM, GPU, Motherboard, LEDStrip.</summary>
    public string? Type { get; set; }
    public string? Location { get; set; }
    public string? Serial { get; set; }
    public int Index { get; set; } = 0;

    private static readonly string[] TypeNames =
    [
        "Motherboard", "DRAM", "GPU", "Cooler", "LEDStrip", "Keyboard", "Mouse", "MouseMat", "Headset",
        "HeadsetStand", "Gamepad", "Light", "Speaker", "Virtual", "Storage", "Case", "Microphone",
        "Accessory", "Keypad", "Laptop", "Monitor",
    ];

    public static string TypeName(int type) => type >= 0 && type < TypeNames.Length ? TypeNames[type] : $"Unknown{type}";

    public OpenRgbDevice? Find(IReadOnlyList<OpenRgbDevice> devices)
    {
        var matches = devices.Where(Matches).ToList();
        return Index >= 0 && Index < matches.Count ? matches[Index] : null;
    }

    private bool Matches(OpenRgbDevice d) =>
        (string.IsNullOrEmpty(Name) || string.Equals(d.Name, Name, StringComparison.OrdinalIgnoreCase)) &&
        (string.IsNullOrEmpty(Type) || string.Equals(TypeName(d.Type), Type, StringComparison.OrdinalIgnoreCase)) &&
        (string.IsNullOrEmpty(Location) || string.Equals(d.Location, Location, StringComparison.OrdinalIgnoreCase)) &&
        (string.IsNullOrEmpty(Serial) || string.Equals(d.Serial, Serial, StringComparison.OrdinalIgnoreCase));

    public override string ToString()
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(Name)) parts.Add($"name \"{Name}\"");
        if (!string.IsNullOrEmpty(Type)) parts.Add($"type {Type}");
        if (!string.IsNullOrEmpty(Location)) parts.Add($"location \"{Location}\"");
        if (!string.IsNullOrEmpty(Serial)) parts.Add($"serial \"{Serial}\"");
        parts.Add($"index {Index}");
        return string.Join(", ", parts);
    }
}
