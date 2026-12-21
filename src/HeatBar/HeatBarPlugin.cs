using FanControl.Plugins;

namespace HeatBar;

/// <summary>
/// Fan Control plugin entry point. Registers one "enable" control plus one control per gauge.
/// Fan Control drives them with curves; the plugin never reads hardware sensors itself.
/// </summary>
public sealed class HeatBarPlugin : IPlugin2
{
    private readonly IPluginLogger? _logger;
    private readonly string _configPath;
    private HeatBarConfig? _config;
    private GaugeEngine? _engine;

    public HeatBarPlugin(IPluginLogger logger) : this(logger, null) { }

    /// <param name="configPath">Optional config file path (for testing outside Fan Control).</param>
    internal HeatBarPlugin(IPluginLogger? logger, string? configPath)
    {
        _logger = logger;
        _configPath = configPath ?? Path.Combine(
            Path.GetDirectoryName(typeof(HeatBarPlugin).Assembly.Location) ?? AppContext.BaseDirectory,
            HeatBarConfig.FileName);
    }

    public string Name => "HeatBar";

    internal GaugeEngine? Engine => _engine;

    public void Initialize()
    {
        try
        {
            _config = HeatBarConfig.LoadOrCreate(_configPath, Log);
            Log($"Loaded {_configPath}: {_config.Gauges.Count} gauge(s)");
        }
        catch (Exception ex)
        {
            _config = null;
            Log($"Config error in {_configPath}: {ex.Message}. The plugin will do nothing until it's fixed (then use Refresh sensors detection in Fan Control, or restart it).");
        }
    }

    public void Load(IPluginSensorsContainer container)
    {
        if (_config == null)
        {
            // Still register the controls with default names so existing curves aren't lost.
            var fallback = HeatBarConfig.CreateDefault();
            container.ControlSensors.Add(new GaugeControl("HeatBar/Enable", fallback.EnableControlName, _ => { }));
            for (var i = 0; i < fallback.Gauges.Count; i++)
                container.ControlSensors.Add(new GaugeControl($"HeatBar/Gauge/{i}", fallback.Gauges[i].ControlName, _ => { }));
            return;
        }

        var engine = new GaugeEngine(_config, Log);
        container.ControlSensors.Add(new GaugeControl("HeatBar/Enable", _config.EnableControlName, engine.SetEnable));
        for (var i = 0; i < _config.Gauges.Count; i++)
        {
            var index = i;
            container.ControlSensors.Add(new GaugeControl($"HeatBar/Gauge/{i}", _config.Gauges[i].ControlName, v => engine.SetGauge(index, v)));
        }
        _engine = engine;
        engine.Start();
    }

    public void Update()
    {
        // Nothing to do: the controls receive their values through Set(), and the worker thread does the rest.
    }

    public void Close()
    {
        // Logged on every normal shutdown, so the log shows whether Fan Control closed or crashed.
        Log("Fan Control is closing");
        _engine?.Stop();
        _engine = null;
    }

    private void Log(string message)
    {
        try { _logger?.Log($"[HeatBar] {message}"); } catch { /* never let logging break Fan Control */ }
    }
}

/// <summary>A Fan Control "control" whose value is passed to the gauge engine.</summary>
internal sealed class GaugeControl(string id, string name, Action<float?> onChange) : IPluginControlSensor
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public float? Value { get; private set; }

    public void Set(float val)
    {
        Value = val;
        onChange(val);
    }

    /// <summary>Called when the control is disabled in Fan Control: forget the value (enable → idle lighting).</summary>
    public void Reset()
    {
        Value = null;
        onChange(null);
    }

    public void Update() { }
}
