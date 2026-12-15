using FanControl.Plugins;
using HeatBar;

// Everything that touches Fan Control's API types lives here, so the probe's other commands
// work even where FanControl.Plugins.dll can't be found.
static class PluginHost
{
    static (HeatBarPlugin plugin, List<IPluginControlSensor> controls) Start(string configPath)
    {
        var plugin = new HeatBarPlugin(new ConsoleLogger(), configPath);
        var container = new Container();
        plugin.Initialize();
        plugin.Load(container);
        Console.WriteLine("Controls registered: " + string.Join(", ", container.ControlSensors.Select(c => $"\"{c.Name}\"")));
        return (plugin, container.ControlSensors);
    }

    public static int Simulate(HeatBarConfig cfg, string configPath, float[] values, double holdSeconds)
    {
        var (plugin, controls) = Start(configPath);
        for (var i = 0; i < values.Length && i + 1 < controls.Count; i++) controls[i + 1].Set(values[i]);
        controls[0].Set(100);
        Console.WriteLine($"Gauges on: {string.Join(", ", values.Select((v, i) => i < cfg.Gauges.Count ? $"{cfg.Gauges[i].ControlName} {v}%" : ""))}. Holding {holdSeconds:0} s...");
        Thread.Sleep(TimeSpan.FromSeconds(holdSeconds));
        controls[0].Set(0);
        Console.WriteLine("Gauges off");
        Thread.Sleep(2500);
        Console.WriteLine($"LED updates sent: {plugin.Engine?.UpdatesSent}");
        plugin.Close();
        return 0;
    }

    public static int Sweep(HeatBarConfig cfg, string configPath, double seconds)
    {
        var (plugin, controls) = Start(configPath);
        controls[0].Set(100);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var calls = 0;
        // Fan Control calls Set about once a second; call it 10x a second here to stress the rate cap and dedup.
        while (sw.Elapsed.TotalSeconds < seconds)
        {
            var t = sw.Elapsed.TotalSeconds / seconds;
            var p = (float)(t < 0.5 ? t * 200 : (1 - t) * 200);
            for (var i = 1; i < controls.Count; i++) controls[i].Set(p);
            calls++;
            Thread.Sleep(100);
        }
        var sent = plugin.Engine?.UpdatesSent ?? 0;
        Console.WriteLine($"Sweep done: {calls} Set() rounds over {seconds:0} s -> {sent} LED updates sent ({sent / seconds:0.0}/s across all devices)");
        // Exercise Reset() on the enable control, like disabling it in Fan Control.
        controls[0].Reset();
        Thread.Sleep(2500);
        plugin.Close();
        return 0;
    }

    sealed class ConsoleLogger : IPluginLogger
    {
        public void Log(string message) => Console.WriteLine($"  log | {DateTime.Now:HH:mm:ss.fff} {message}");
    }

    sealed class Container : IPluginSensorsContainer
    {
        public List<IPluginControlSensor> ControlSensors { get; } = [];
        public List<IPluginSensor> FanSensors { get; } = [];
        public List<IPluginSensor> TempSensors { get; } = [];
    }
}
