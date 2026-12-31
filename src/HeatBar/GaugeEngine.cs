using HeatBar.OpenRgb;

namespace HeatBar;

/// <summary>
/// Owns the OpenRGB connection and runs on its own background thread, so Fan Control's update
/// loop never waits on the network. Control values are handed over through fields; the worker
/// sends LED updates only when the colors change, and no faster than MaxUpdatesPerSecond.
/// </summary>
public sealed class GaugeEngine
{
    private sealed class ResolvedGauge
    {
        public required int GaugeIndex;
        public required GaugeConfig Config;
        public required int DeviceIndex;
        public required int Start;
        public required int Count;
        public required RgbColor Empty;
        public required RgbColor Fill;
    }

    private sealed class DeviceState
    {
        public required OpenRgbDevice Device;
        public RgbColor[] Base = [];
        public RgbColor[]? LastSent;
        public long LastSentAt;
        public bool ConfirmPending;        // repeat the last write once at ConfirmAt
        public RgbColor[]? ConfirmColors;  // null = read the colors from OpenRGB at that time
        public long ConfirmAt;
    }

    private readonly HeatBarConfig _config;
    private readonly Action<string> _log;
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _valueLock = new();
    private readonly float?[] _gaugeValues;
    private float? _enableValue;

    private Thread? _thread;
    private volatile bool _stopping;

    private OpenRgbClient? _client;
    private long _nextConnectAttempt;
    private bool _connectFailureLogged;
    private string _silentLogged = "";   // the skipped devices last written to the log
    private long _nextSilentCheck;       // when to ask the skipped devices again
    internal const int SilentCheckMs = 30_000;
    private List<ResolvedGauge> _gauges = [];
    private Dictionary<int, DeviceState> _devices = [];
    private bool _painted;          // gauges are (or may be) on the RAM, so idle must be restored
    private long _nextSendAllowed;

    // If Fan Control crashed while the gauges showed, they are still on the RAM when it starts again.
    // So on start, restore the idle lighting once, as soon as the Enable control is known to be off
    // (or Fan Control hasn't set it at all after StartupCleanupGraceMs).
    private bool _startupCleanupPending = true;
    private bool _enableReported;
    private long _startedAt;
    internal const int StartupCleanupGraceMs = 10_000;

    /// <summary>Number of LED updates sent to OpenRGB (for testing).</summary>
    public int UpdatesSent { get; private set; }

    public GaugeEngine(HeatBarConfig config, Action<string> log)
    {
        _config = config;
        _log = log;
        _gaugeValues = new float?[config.Gauges.Count];
    }

    public void SetEnable(float? value)
    {
        lock (_valueLock)
        {
            var first = !_enableReported;
            _enableReported = true;
            if (_enableValue == value && !first) return;
            _enableValue = value;
        }
        _wake.Set();
    }

    public void SetGauge(int index, float? value)
    {
        lock (_valueLock) { if (_gaugeValues[index] == value) return; _gaugeValues[index] = value; }
        _wake.Set();
    }

    public void Start()
    {
        if (_thread != null) return;
        _stopping = false;
        _startedAt = Environment.TickCount64;
        _thread = new Thread(Run) { IsBackground = true, Name = "HeatBar OpenRGB" };
        _thread.Start();
    }

    /// <summary>Stops the worker. It restores the idle lighting first if the gauges were showing.</summary>
    public void Stop(int timeoutMs = 4000)
    {
        var t = _thread;
        if (t == null) return;
        _stopping = true;
        _wake.Set();
        if (!t.Join(timeoutMs)) _log("Worker did not stop in time");
        _thread = null;
    }

    private void Run()
    {
        while (!_stopping)
        {
            var waitMs = 250;
            try
            {
                waitMs = Tick();
            }
            catch (Exception ex)
            {
                _log($"Lost connection to OpenRGB: {ex.Message}. Retrying every {_config.OpenRgb.RetrySeconds:0} s.");
                Disconnect();
                _connectFailureLogged = true;
            }
            _wake.WaitOne(Math.Max(10, waitMs));
        }

        try
        {
            if (_painted && EnsureConnected())
            {
                RestoreIdle();
                // Shutting down: wait (at most 1 s) for OpenRGB to apply the profile, then send the confirmation write.
                Thread.Sleep((int)(Math.Clamp(_config.ConfirmDelaySeconds, 0, 1) * 1000));
                foreach (var s in _devices.Values) s.ConfirmAt = 0;
                _nextSendAllowed = 0;
                while (SendDueConfirms(Environment.TickCount64) is int ms) Thread.Sleep(Math.Min(ms, 300));
                _log("Restored idle lighting");
            }
        }
        catch (Exception ex)
        {
            _log($"Could not restore idle lighting on shutdown: {ex.Message}");
        }
        Disconnect();
    }

    /// <summary>One pass of the worker. Returns how long to sleep before the next pass.</summary>
    private int Tick()
    {
        if (!EnsureConnected()) return 1000;
        var client = _client!;

        client.DrainNotifications();
        if (client.DeviceListChanged)
        {
            client.DeviceListChanged = false;
            _log("OpenRGB device list changed, finding the gauge devices again");
            ResolveAgain();
        }
        else if (client.SilentDevices.Count > 0 && Environment.TickCount64 >= _nextSilentCheck)
        {
            ResolveAgain();
        }

        float? enable;
        float?[] values;
        bool enableReported;
        lock (_valueLock) { enable = _enableValue; values = (float?[])_gaugeValues.Clone(); enableReported = _enableReported; }

        var active = enable.HasValue && enable.Value >= _config.EnableThresholdPercent;
        var now = Environment.TickCount64;

        if (!active)
        {
            if (_painted)
            {
                RestoreIdle();
                _painted = false;
                _startupCleanupPending = false;
                _log("Gauges off, idle lighting restored");
            }
            else if (_startupCleanupPending)
            {
                var graceLeft = StartupCleanupGraceMs - (now - _startedAt);
                if (!enableReported && graceLeft > 0)
                    return (int)Math.Min(graceLeft, 1000);   // wait for Fan Control's first Enable value
                _startupCleanupPending = false;
                RestoreIdle();
                _log("Started with the gauges off: idle lighting restored (clears any gauges left over from a crash)");
            }
            return SendDueConfirms(now) ?? 1000;
        }

        _startupCleanupPending = false;   // the gauges are about to be painted over the whole range anyway

        if (!_painted)
        {
            // Turning on: take fresh snapshots of the devices (LEDs outside the gauges keep their colors)
            // and switch them to direct mode.
            ResolveDevices();
            foreach (var (index, _) in _devices) client.SetCustomMode(index);
            _painted = true;
            _log("Gauges on");
        }

        var interval = (long)(1000.0 / _config.MaxUpdatesPerSecond);
        var keepAlive = (long)(_config.KeepAliveSeconds * 1000);
        foreach (var (index, state) in _devices)
        {
            var colors = (RgbColor[])state.Base.Clone();
            foreach (var g in _gauges.Where(g => g.DeviceIndex == index))
            {
                GaugeRenderer.Render(colors.AsSpan(g.Start, g.Count), values[g.GaugeIndex] ?? 0, g.Config, g.Empty, g.Fill, _config.SmoothFill);
            }

            var changed = state.LastSent == null || !colors.AsSpan().SequenceEqual(state.LastSent);
            var stale = keepAlive > 0 && now - state.LastSentAt >= keepAlive;
            if (!changed && !stale) continue;

            if (now < _nextSendAllowed) return (int)(_nextSendAllowed - now); // rate cap: come back later

            client.UpdateLeds(index, colors);
            UpdatesSent++;
            state.LastSent = colors;
            state.LastSentAt = now;
            ScheduleConfirm(state, colors, now);
            _nextSendAllowed = now + interval;
        }
        var wait = keepAlive > 0 ? (int)Math.Min(1000, keepAlive) : 1000;
        return Math.Min(wait, SendDueConfirms(now) ?? wait);
    }

    /// <summary>
    /// SMBus writes to RAM lighting are occasionally dropped by the hardware even though OpenRGB
    /// reports success, so each change is sent once more a moment later.
    /// </summary>
    /// <param name="colors">Colors to repeat, or null to repeat whatever OpenRGB reports for the device when the confirm is due.</param>
    private void ScheduleConfirm(DeviceState state, RgbColor[]? colors, long now)
    {
        if (_config.ConfirmDelaySeconds <= 0) return;
        state.ConfirmPending = true;
        state.ConfirmColors = colors;
        state.ConfirmAt = now + (long)(_config.ConfirmDelaySeconds * 1000);
    }

    /// <summary>Sends confirmation writes that are due. Returns ms until the next one, or null if none pending.</summary>
    private int? SendDueConfirms(long now)
    {
        long? next = null;
        foreach (var (index, state) in _devices)
        {
            if (!state.ConfirmPending) continue;
            var due = Math.Max(state.ConfirmAt, _nextSendAllowed);
            if (now >= due)
            {
                var colors = state.ConfirmColors ?? _client!.GetController(index).Colors.ToArray();
                if (colors.Length == state.Base.Length)
                {
                    _client!.UpdateLeds(index, colors);
                    UpdatesSent++;
                }
                state.ConfirmPending = false;
                state.ConfirmColors = null;
                _nextSendAllowed = now + (long)(1000.0 / _config.MaxUpdatesPerSecond);
            }
            else
            {
                next = next == null ? due : Math.Min(next.Value, due);
            }
        }
        return next == null ? null : (int)Math.Max(10, next.Value - now);
    }

    private bool EnsureConnected()
    {
        if (_client is { IsConnected: true }) return true;
        var now = Environment.TickCount64;
        if (now < _nextConnectAttempt) return false;
        _nextConnectAttempt = now + (long)(Math.Max(1, _config.OpenRgb.RetrySeconds) * 1000);

        var client = new OpenRgbClient { Cancelled = () => _stopping };
        try
        {
            client.Connect(_config.OpenRgb.Host, _config.OpenRgb.Port, _config.OpenRgb.ClientName);
        }
        catch (Exception ex)
        {
            client.Dispose();
            if (!_connectFailureLogged)
            {
                _log($"Can't reach OpenRGB at {_config.OpenRgb.Host}:{_config.OpenRgb.Port} ({ex.Message}). Is its SDK server running? Retrying every {_config.OpenRgb.RetrySeconds:0} s.");
                _connectFailureLogged = true;
            }
            return false;
        }

        _client = client;
        _connectFailureLogged = false;
        _log($"Connected to OpenRGB at {_config.OpenRgb.Host}:{_config.OpenRgb.Port} (protocol {client.ProtocolVersion})");
        ResolveDevices();
        InvalidateSent();
        return true;
    }

    private void Disconnect()
    {
        _client?.Dispose();
        _client = null;
        InvalidateSent();
    }

    private void InvalidateSent()
    {
        foreach (var d in _devices.Values) d.LastSent = null;
    }

    /// <summary>
    /// Finds the gauge devices again. If a gauge moved to another device while the gauges are showing, the
    /// idle lighting is restored first, so the old device does not keep a gauge; the next pass turns them on again.
    /// </summary>
    private void ResolveAgain()
    {
        var before = _devices.Keys.ToHashSet();
        ResolveDevices();
        InvalidateSent();
        if (before.SetEquals(_devices.Keys)) return;
        LogMapping();
        if (!_painted) return;
        RestoreIdle();
        _painted = false;
    }

    private void LogMapping()
    {
        foreach (var g in _gauges)
            _log($"Gauge '{g.Config.ControlName}' is now on OpenRGB device {_devices[g.DeviceIndex].Device}");
    }

    private void ResolveDevices()
    {
        var client = _client!;
        var all = client.GetAllControllers();
        _nextSilentCheck = Environment.TickCount64 + SilentCheckMs;
        var silent = string.Join(", ", client.SilentDevices.Order().Select(i => $"#{i}"));
        if (silent != _silentLogged)
        {
            _silentLogged = silent;
            _log(silent == ""
                ? "All OpenRGB devices answer again"
                : $"OpenRGB device(s) {silent} did not answer and are skipped. \"Index\" counts only the devices that answered, so check that the gauges are on the right ones.");
        }
        var gauges = new List<ResolvedGauge>();
        var devices = new Dictionary<int, DeviceState>();

        // Log problems and the mapping only on the first resolve, so the log doesn't repeat them every time the gauges turn on.
        var firstResolve = _devices.Count == 0;
        foreach (var p in GaugeLayout.Place(_config, all, msg => { if (firstResolve) _log(msg); }))
        {
            var (gc, dev, start, count) = (p.Config, p.Device, p.Start, p.Count);
            if (!devices.ContainsKey(dev.Index))
            {
                var baseColors = dev.Colors.Count == dev.LedCount ? dev.Colors.ToArray() : new RgbColor[dev.LedCount];
                devices[dev.Index] = new DeviceState { Device = dev, Base = baseColors };
            }

            gauges.Add(new ResolvedGauge
            {
                GaugeIndex = p.GaugeIndex, Config = gc, DeviceIndex = dev.Index, Start = start, Count = count,
                Empty = gc.EffectiveEmptyColor(), Fill = RgbColor.Parse(gc.FillColor),
            });

            if (firstResolve)
                _log($"Gauge '{gc.ControlName}' -> OpenRGB device {dev}, LEDs {start}..{start + count - 1}, fills from {gc.FillFrom}, style {gc.Style}{(gc.Style == GaugeStyle.Redline ? $" ({gc.Blend})" : "")}");
        }

        // Keep the previous "last sent" state when the same device is found again.
        foreach (var (idx, st) in devices)
            if (_devices.TryGetValue(idx, out var old) && old.Device.Name == st.Device.Name && old.Device.Location == st.Device.Location)
            {
                st.LastSent = old.LastSent;
                st.LastSentAt = old.LastSentAt;
            }

        _gauges = gauges;
        _devices = devices;
    }

    private void RestoreIdle()
    {
        var client = _client!;
        var idle = _config.Idle;

        if (!string.IsNullOrWhiteSpace(idle.ProfileName))
        {
            var profiles = client.GetProfiles();
            var match = profiles.FirstOrDefault(p => string.Equals(p, idle.ProfileName, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                client.LoadProfile(match);
                InvalidateSent();
                // The profile writes every device once. In case the hardware dropped that write, repeat it
                // on the gauge devices a moment later, with the colors OpenRGB then reports. (Reading them
                // right away isn't reliable: OpenRGB applies the profile shortly after the request.)
                var now = Environment.TickCount64;
                foreach (var state in _devices.Values) ScheduleConfirm(state, null, now);
                return;
            }
            _log($"OpenRGB profile \"{idle.ProfileName}\" not found (have: {string.Join(", ", profiles)}). Using the idle color instead.");
        }

        if (idle.Color == null)
        {
            _log("No idle color configured; leaving the RAM as it is.");
            return;
        }

        var color = RgbColor.Parse(idle.Color);
        var t = Environment.TickCount64;
        foreach (var (index, state) in _devices)
        {
            var colors = Enumerable.Repeat(color, state.Base.Length).ToArray();
            client.UpdateLeds(index, colors);
            state.LastSent = null;
            ScheduleConfirm(state, colors, t);
        }
    }
}
