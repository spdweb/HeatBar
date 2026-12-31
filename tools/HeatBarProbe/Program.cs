using System.Reflection;
using HeatBar;
using HeatBar.OpenRgb;

// HeatBarProbe: setup and test helper for HeatBar. Talks to OpenRGB the same way the plugin does.
//
//   list                              List OpenRGB devices (with location), zones, LED counts and profiles. Read-only.
//   identify [seconds]                Light each gauge's devices: the gauge's bottom LED white, the rest blue (gauge 1),
//                                     magenta (gauge 2), cyan, yellow... Then restores idle lighting.
//   simulate <p1> <p2>.. [--hold s]   Run the real plugin outside Fan Control with gauge values p1, p2... (0-100).
//   sweep [seconds]                   Run the plugin and sweep every gauge 0 -> 100 -> 0, reporting update counts.
//
// Options: --config <path>   Config to use. Default: HeatBar.json in the current folder, next to this program,
//                            or in Fan Control's Plugins folder.

// simulate/sweep host the plugin, which needs Fan Control's API assembly. It isn't shipped with HeatBar,
// so load it from the Fan Control installation.
AppDomain.CurrentDomain.AssemblyResolve += ResolveFanControlAssembly;

var argList = args.ToList();
string? configPath = TakeOption("--config");
var holdText = TakeOption("--hold");
double hold = holdText != null ? double.Parse(holdText) : 8;

var cmd = argList.Count > 0 ? argList[0].ToLowerInvariant() : "help";
var rest = argList.Skip(1).ToList();

try
{
    switch (cmd)
    {
        case "list": return List();
        case "identify": return Identify(rest.Count > 0 ? double.Parse(rest[0]) : 20);
        case "simulate": return Simulate(rest.Select(float.Parse).ToArray(), hold);
        case "sweep": return Sweep(rest.Count > 0 ? double.Parse(rest[0]) : 10);
        case "demo":
        {
            var fade = !rest.Remove("--no-fade");
            var fullOnly = rest.Remove("--full-only");
            var ri = rest.IndexOf("--red-from");
            if (ri >= 0) { GaugeRenderer.RedFrom = double.Parse(rest[ri + 1], System.Globalization.CultureInfo.InvariantCulture); rest.RemoveRange(ri, 2); }
            return Demo(rest.Count > 0 ? double.Parse(rest[0]) : 8, TakeOption("--empty") ?? "262626", fade, fullOnly);
        }
        default:
            Console.WriteLine("""
                HeatBarProbe: setup and test helper for the HeatBar Fan Control plugin.

                  HeatBarProbe list                     List OpenRGB devices (location, LED count, zones) and profiles. Read-only.
                  HeatBarProbe identify [seconds]       Light up each gauge's devices so you can see which is which (default 20 s).
                                                        Bottom LED white; gauge 1 blue, gauge 2 magenta, 3 cyan, 4 yellow.
                  HeatBarProbe simulate 30 70 [--hold s] Show the real gauges at 30% and 70% (one value per gauge).
                  HeatBarProbe sweep [seconds]          Sweep all gauges 0 -> 100 -> 0.

                Options:
                  --config <path>   Config file. Default: HeatBar.json in this folder, next to the program,
                                    or in Fan Control's Plugins folder.

                Close Fan Control (or turn the gauges off) before identify/simulate/sweep, or it may repaint the RAM.
                """);
            return cmd == "help" ? 0 : 1;
    }
}
catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException)
{
    Console.WriteLine($"Can't talk to OpenRGB: {ex.Message}");
    Console.WriteLine("Is OpenRGB running with its SDK server enabled?");
    return 2;
}
catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or FormatException)
{
    Console.WriteLine($"Config problem: {ex.Message}");
    return 3;
}

string? TakeOption(string name)
{
    var i = argList.IndexOf(name);
    if (i < 0 || i + 1 >= argList.Count) return null;
    var v = argList[i + 1];
    argList.RemoveRange(i, 2);
    return v;
}

static IEnumerable<string> FanControlFolders()
{
    var exeDir = AppContext.BaseDirectory;
    yield return exeDir;
    // Probe placed in Fan Control's Plugins folder
    yield return Path.GetFullPath(Path.Combine(exeDir, ".."));
    foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
        if (!string.IsNullOrEmpty(pf)) yield return Path.Combine(pf, "FanControl");
    // Development checkout: lib\ next to the repository root
    yield return Path.GetFullPath(Path.Combine(exeDir, "..", "..", "..", "..", "..", "lib"));
}

static Assembly? ResolveFanControlAssembly(object? sender, ResolveEventArgs e)
{
    if (!e.Name.StartsWith("FanControl.Plugins", StringComparison.OrdinalIgnoreCase)) return null;
    foreach (var dir in FanControlFolders())
    {
        var p = Path.Combine(dir, "FanControl.Plugins.dll");
        if (File.Exists(p)) return Assembly.LoadFrom(p);
    }
    Console.WriteLine("simulate/sweep need Fan Control installed (FanControl.Plugins.dll wasn't found).");
    return null;
}

string? FindConfig()
{
    if (configPath != null) return Path.GetFullPath(configPath);
    var candidates = new List<string>
    {
        Path.Combine(Environment.CurrentDirectory, HeatBarConfig.FileName),
        Path.Combine(Environment.CurrentDirectory, "config", HeatBarConfig.FileName),
        Path.Combine(AppContext.BaseDirectory, HeatBarConfig.FileName),
    };
    candidates.AddRange(FanControlFolders().Skip(2).Select(d => Path.Combine(d, "Plugins", HeatBarConfig.FileName)));
    return candidates.FirstOrDefault(File.Exists);
}

HeatBarConfig LoadConfig(bool required)
{
    var path = FindConfig();
    if (path == null || !File.Exists(path))
    {
        if (required) throw new InvalidDataException(configPath != null ? $"{configPath} not found" : "No HeatBar.json found. Pass --config <path>.");
        Console.WriteLine("No HeatBar.json found; using the defaults.");
        return HeatBarConfig.CreateDefault();
    }
    Console.WriteLine($"Config: {path}");
    configPath = path;
    return HeatBarConfig.Load(path);
}

OpenRgbClient Connect(HeatBarConfig cfg)
{
    var client = new OpenRgbClient();
    client.Connect(cfg.OpenRgb.Host, cfg.OpenRgb.Port, "HeatBar probe");
    Console.WriteLine($"HeatBarProbe {typeof(OpenRgbClient).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]}");
    Console.WriteLine($"Connected to OpenRGB at {cfg.OpenRgb.Host}:{cfg.OpenRgb.Port}, protocol {client.ProtocolVersion}");
    return client;
}

// Reads the device list and says which devices, if any, didn't answer.
List<OpenRgbDevice> ReadDevices(OpenRgbClient client)
{
    Console.WriteLine($"Reading the device list (up to {client.ReplyTimeoutMs / 1000} s if a device is slow)...");
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var devices = client.GetAllControllers();
    Console.WriteLine($"{devices.Count} of {devices.Count + client.SilentDevices.Count} device(s) answered in {sw.Elapsed.TotalSeconds:0.0} s");
    foreach (var i in client.SilentDevices.Order())
        Console.WriteLine($"  ! Device {i} did not answer, skipping it. It's number {i + 1} in OpenRGB's own device list.");
    if (client.SilentDevices.Count > 0)
        Console.WriteLine("  ! \"Index\" in HeatBar.json counts only the devices that answered.");
    return devices;
}

int List()
{
    var cfg = LoadConfig(required: false);
    using var client = Connect(cfg);
    var devices = ReadDevices(client);
    foreach (var d in devices)
    {
        Console.WriteLine();
        Console.WriteLine($"Device {d.Index}: {d.Name}   [type {DeviceSelector.TypeName(d.Type)}]");
        Console.WriteLine($"  Location: \"{d.Location}\"");
        if (!string.IsNullOrEmpty(d.Serial)) Console.WriteLine($"  Serial:   \"{d.Serial}\"");
        var active = d.ActiveMode >= 0 && d.ActiveMode < d.Modes.Count ? d.Modes[d.ActiveMode].Name : d.ActiveMode.ToString();
        Console.WriteLine($"  LEDs: {d.LedCount}   active mode: {active}   direct mode: {(d.Modes.Any(m => m.Name == "Direct") ? "yes" : "no")}");
        foreach (var z in d.Zones) Console.WriteLine($"  Zone \"{z.Name}\": LEDs {z.StartLed}..{z.StartLed + z.LedCount - 1}");
        Console.WriteLine($"  Colors: {string.Join(" ", d.Colors)}");
    }
    Console.WriteLine();
    Console.WriteLine("Profiles: " + string.Join(", ", client.GetProfiles().Select(p => $"\"{p}\"")));

    Console.WriteLine();
    Console.WriteLine("Gauges in this config:");
    foreach (var p in GaugeLayout.Place(cfg, devices, w => Console.WriteLine("  ! " + w)))
        Console.WriteLine($"  '{p.Config.ControlName}' -> device {p.Device.Index} ({p.Device.Location}), LEDs {p.Start}..{p.Start + p.Count - 1}, bottom = {p.Config.FillFrom}");
    return 0;
}

int Identify(double seconds)
{
    var cfg = LoadConfig(required: false);
    using var client = Connect(cfg);
    var all = ReadDevices(client);
    RgbColor[] marks = [new(0, 0, 255), new(255, 0, 255), new(0, 255, 255), new(255, 255, 0)];
    string[] markNames = ["BLUE", "MAGENTA", "CYAN", "YELLOW"];
    var touched = new Dictionary<int, RgbColor[]>();

    foreach (var p in GaugeLayout.Place(cfg, all, w => Console.WriteLine("  ! " + w)))
    {
        var colors = touched.TryGetValue(p.Device.Index, out var c) ? c : touched[p.Device.Index] = p.Device.Colors.ToArray();
        var mark = marks[p.GaugeIndex % marks.Length];
        for (var k = 0; k < p.Count; k++) colors[p.Start + k] = mark;
        var bottom = p.Config.FillFrom == FillFrom.FirstLed ? p.Start : p.Start + p.Count - 1;
        colors[bottom] = new RgbColor(255, 255, 255);
        Console.WriteLine($"Gauge {p.GaugeIndex + 1} '{p.Config.ControlName}': {markNames[p.GaugeIndex % markNames.Length]} on device {p.Device}, bottom LED {bottom} = WHITE");
    }

    foreach (var (idx, colors) in touched) { client.SetCustomMode(idx); client.UpdateLeds(idx, colors); }
    Console.WriteLine($"Holding for {seconds:0} s...");
    Thread.Sleep(TimeSpan.FromSeconds(seconds));
    RestoreIdle(client, cfg, touched.Keys);
    Console.WriteLine("Idle lighting restored.");
    return 0;
}

void RestoreIdle(OpenRgbClient client, HeatBarConfig cfg, IEnumerable<int> devices)
{
    var profile = cfg.Idle.ProfileName;
    if (!string.IsNullOrWhiteSpace(profile) && client.GetProfiles().Contains(profile, StringComparer.OrdinalIgnoreCase))
    {
        client.LoadProfile(client.GetProfiles().First(p => string.Equals(p, profile, StringComparison.OrdinalIgnoreCase)));
        // Repeat on the touched devices once OpenRGB has applied it, in case the hardware dropped a write.
        Thread.Sleep(1000);
        foreach (var idx in devices) client.UpdateLeds(idx, client.GetController(idx).Colors);
        return;
    }
    if (cfg.Idle.Color == null) return;
    var color = RgbColor.Parse(cfg.Idle.Color);
    foreach (var idx in devices)
        client.UpdateLeds(idx, Enumerable.Repeat(color, client.GetController(idx).LedCount).ToArray());
}

// Preview of the Redline gauge style. The first gauge's devices show hard thirds (green / yellow / red),
// the second gauge's devices show a smooth green -> yellow -> red shift. Unlit LEDs show the --empty color.
int Demo(double stageSeconds, string emptyHex, bool fade, bool fullOnly)
{
    var cfg = LoadConfig(required: false);
    var empty = RgbColor.Parse(emptyHex);
    using var client = Connect(cfg);
    var all = ReadDevices(client);
    var placements = GaugeLayout.Place(cfg, all, w => Console.WriteLine("  ! " + w));
    if (placements.Count == 0) { Console.WriteLine("No gauge devices found."); return 1; }

    var frames = placements.Select(p => p.Device.Index).Distinct().ToDictionary(i => i, i => all.First(d => d.Index == i).Colors.ToArray());
    bool Smooth(GaugePlacement p) => p.GaugeIndex % 2 == 1;
    foreach (var p in placements)
        Console.WriteLine($"Gauge '{p.Config.ControlName}' on {p.Device.Location}: {(Smooth(p) ? "SMOOTH green -> yellow -> red" : "THIRDS green / yellow / red")}");

    var sent = frames.ToDictionary(f => f.Key, _ => Array.Empty<RgbColor>());
    var packets = 0;
    void Show(double percent)
    {
        foreach (var p in placements)
            GaugeRenderer.RenderRedline(frames[p.Device.Index].AsSpan(p.Start, p.Count), percent, empty,
                p.Config.FillFrom == FillFrom.FirstLed, Smooth(p), fade);
        foreach (var (idx, colors) in frames)
        {
            if (colors.AsSpan().SequenceEqual(sent[idx])) continue; // only send when something changed
            client.UpdateLeds(idx, colors);
            sent[idx] = (RgbColor[])colors.Clone();
            packets++;
        }
    }

    Console.WriteLine($"Dim white: {empty}   fade-in: {(fade ? "on" : "off")}");
    foreach (var idx in frames.Keys) client.SetCustomMode(idx);
    try
    {
        var stages = new[] { (100.0, "full"), (45.0, "45%: 4 LEDs lit, the 5th half faded in, rest dim white"), (0.0, "empty (all dim white)") };
        foreach (var (pct, label) in fullOnly ? stages[..1] : stages)
        {
            Show(pct);
            Console.WriteLine($"{label} for {stageSeconds:0} s");
            foreach (var p in placements.Where(p => p.Device.Index == placements[0].Device.Index || Smooth(p)).DistinctBy(p => p.Device.Index))
                Console.WriteLine($"   {p.Device.Location[^4..]}: {string.Join(" ", frames[p.Device.Index].AsSpan(p.Start, p.Count).ToArray())}");
            Thread.Sleep(TimeSpan.FromSeconds(stageSeconds));
        }

        if (fullOnly) return 0;
        var total = stageSeconds * 3;
        Console.WriteLine($"Sweeping 0 -> 100 -> 0 over {total:0} s");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        packets = 0;
        while (sw.Elapsed.TotalSeconds < total)
        {
            var t = sw.Elapsed.TotalSeconds / total;
            Show(t < 0.5 ? t * 200 : (1 - t) * 200);
            Thread.Sleep(200); // at most 5 frames/s per stick: smooth enough to judge, light on the SMBus
        }
        Console.WriteLine($"Sweep sent {packets} updates ({packets / total:0.0}/s for both sticks)");
    }
    finally
    {
        RestoreIdle(client, cfg, frames.Keys);
        Console.WriteLine("Idle lighting restored.");
    }
    return 0;
}

int Simulate(float[] values, double holdSeconds) => PluginHost.Simulate(LoadConfig(required: true), configPath!, values, holdSeconds);

int Sweep(double seconds) => PluginHost.Sweep(LoadConfig(required: true), configPath!, seconds);
