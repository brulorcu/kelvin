using Kelvin.Core.Fans;
using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;

namespace Kelvin.Core.Engine;

/// <summary>
/// Ties sensors, safety, fan curves, pump, lighting and power mode together.
/// Single-threaded: callers serialize all calls.
/// </summary>
public sealed class ControlEngine
{
    private const double AverageTimeConstantSeconds = 5; // TODO Task 7: replaced by response-speed EMA
    private const double StaticRetrySeconds = 5;

    private readonly ISensorSource _sensors;
    private readonly IFanController _fans;
    private readonly IRgbController _rgb;
    private readonly IPowerModeService _power;
    private readonly Func<AppSettings> _settings;

    private readonly SafetyMonitor _safety = new();
    private readonly Dictionary<string, ChannelRegulator> _regulators = new();
    private readonly HashSet<string> _managedCaseChannels = ["System Fan #1"];
    private ExponentialAverage _cpuAverage = new(AverageTimeConstantSeconds);
    private ExponentialAverage _gpuAverage = new(AverageTimeConstantSeconds);

    private double? _lastCpuAvg;
    private Rgb? _lastSentColor;
    private double _secondsSinceLightSend = double.PositiveInfinity;
    private bool _shutDown;
    private bool _staticLightPending;
    private double _secondsSinceStaticTry;
    private EngineState? _last;

    public ControlEngine(ISensorSource sensors, IFanController fans, IRgbController rgb, IPowerModeService power, Func<AppSettings> settings)
    {
        _sensors = sensors;
        _fans = fans;
        _rgb = rgb;
        _power = power;
        _settings = settings;
    }

    public event Action<EngineState>? Updated;

    public EngineState Tick(double seconds)
    {
        if (_shutDown) return _last ??= EmptyState();
        if (!double.IsFinite(seconds) || seconds < 0) seconds = 0;

        EngineState state;
        try
        {
            state = TickCore(seconds);
        }
        catch
        {
            state = FailSafe(); // unexpected fault (e.g. malformed settings): full speed, never hold
        }
        _last = state;
        Updated?.Invoke(state);
        return state;
    }

    private EngineState TickCore(double seconds)
    {

        var settings = _settings();
        var snapshot = ReadSensors();

        // Same "missing" definition for averages and safety: any non-finite value is missing.
        double? cpuRaw = Finite(snapshot.CpuTempC);
        double? gpuRaw = Finite(snapshot.GpuTempC);
        double? cpuAvg = cpuRaw is double c ? _cpuAverage.Add(c, 1) : null;
        double? gpuAvg = gpuRaw is double g ? _gpuAverage.Add(g, 1) : null;
        _lastCpuAvg = cpuAvg;

        var safety = _safety.Update(cpuRaw, gpuRaw, seconds);
        bool fullSpeed = safety.Emergency || safety.CpuLost;

        var channels = new List<ChannelState>();
        foreach (var id in ChannelIds())
        {
            var reading = snapshot.Fans.FirstOrDefault(f => f.ChannelId == id);
            var role = ChannelRoles.LegacyRoleOf(id);
            double? target = null;
            bool managed = IsManaged(id, role, reading);

            if (managed)
            {
                target = Target(id, role, reading, settings, cpuAvg, gpuAvg, safety, fullSpeed, seconds);
                try { _fans.Set(id, target.Value); }
                catch { /* one failing channel never stops the others */ }
            }

            channels.Add(new ChannelState(
                id,
                ChannelRoles.DisplayName(role),
                role,
                reading?.Rpm,
                target ?? reading?.Percent ?? 0,
                managed));
        }

        bool rgbOk = UpdateGauge(settings, cpuAvg, seconds);
        RetryStaticLight(seconds);

        return new EngineState(
            snapshot, cpuAvg, gpuAvg, safety, channels,
            LightColorOf(settings), FanModes.DisplayName(settings.FanMode), rgbOk && RgbIsAvailable());
    }

    /// <summary>Best effort: every channel to 100; regulators reset so recovery ramps down smoothly.</summary>
    private EngineState FailSafe()
    {
        var channels = new List<ChannelState>();
        foreach (var id in ChannelIds())
        {
            try { _fans.Set(id, 100); }
            catch { /* keep going */ }
            var role = ChannelRoles.LegacyRoleOf(id);
            channels.Add(new ChannelState(id, ChannelRoles.DisplayName(role), role, null, 100, true));
        }
        foreach (var regulator in _regulators.Values) regulator.Reset(100);

        return EmptyState() with { Channels = channels };
    }

    public void ApplyActiveProfile()
    {
        if (_shutDown) return;
        var settings = _settings();

        try { _power.TrySet(settings.PowerMode); }
        catch { /* power mode is best effort */ }

        var light = settings.Light;
        _staticLightPending = false;
        if (light.Effect == LightEffect.TemperatureGauge)
        {
            _lastSentColor = null;
            _secondsSinceLightSend = double.PositiveInfinity;
            if (_lastCpuAvg is double cpu && GaugeColor(settings, cpu) is Rgb color)
                SendGauge(color, light.Brightness);
        }
        else
        {
            TryApplyStaticLight();
        }
    }

    /// <summary>Static/Breathing/Off are one-shot; when the send fails they are retried (at most every 5 s) until one succeeds.</summary>
    private void TryApplyStaticLight()
    {
        var light = _settings().Light;
        if (light.Effect == LightEffect.TemperatureGauge) { _staticLightPending = false; return; }
        try
        {
            _rgb.Apply(light.Effect, light.Color, light.Brightness);
            _staticLightPending = false;
        }
        catch
        {
            _staticLightPending = true; // lighting never affects fan control
            _secondsSinceStaticTry = 0;
        }
    }

    private void RetryStaticLight(double seconds)
    {
        if (!_staticLightPending) return;
        _secondsSinceStaticTry += seconds;
        if (_secondsSinceStaticTry >= StaticRetrySeconds) TryApplyStaticLight();
    }

    public void OnResume()
    {
        if (_shutDown) return;
        _cpuAverage = new ExponentialAverage(AverageTimeConstantSeconds);
        _gpuAverage = new ExponentialAverage(AverageTimeConstantSeconds);
        _lastCpuAvg = null;
        _regulators.Clear();
        ApplyActiveProfile();
    }

    public void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        try { _fans.ReleaseAll(); } catch { /* best effort on exit */ }
        try { _rgb.RestoreBackup(); } catch { /* best effort on exit */ }
    }

    private double Target(
        string id, ChannelRole role, FanReading? reading, AppSettings settings,
        double? cpuAvg, double? gpuAvg, SafetyState safety, bool fullSpeed, double seconds)
    {
        var regulator = RegulatorFor(id, role, reading);
        double target;
        try
        {
            if (fullSpeed)
            {
                regulator.Reset(100);
                return 100;
            }

            if (role == ChannelRole.Pump)
                return Math.Clamp((double)settings.PumpPercent, SafetyLimits.PumpMin, 100);

            regulator.Curve = CurveFor(role, settings).Sanitized(ChannelRoles.MinPercent(role));

            if (cpuAvg is not double cpu)
            {
                target = regulator.Current; // brief gap before CpuLost: hold
            }
            else
            {
                double temp = role == ChannelRole.Case
                    && settings.CaseFanSource == CaseFanSource.MaxCpuGpu
                    && !safety.GpuLost
                    && gpuAvg is double gpu
                        ? Math.Max(cpu, gpu)
                        : cpu;
                target = regulator.Update(temp, seconds);
            }
        }
        catch
        {
            target = double.NaN; // broken curve: fail safe below
        }

        if (!double.IsFinite(target))
        {
            regulator.Reset(100);
            return 100;
        }
        return target;
    }

    private ChannelRegulator RegulatorFor(string id, ChannelRole role, FanReading? reading)
    {
        if (_regulators.TryGetValue(id, out var regulator)) return regulator;

        double min = ChannelRoles.MinPercent(role);
        regulator = new ChannelRegulator(BuiltInFanModes.Default(FanMode.Balanced).Radiator, min);
        double start = reading?.Percent is double p && double.IsFinite(p) ? Math.Clamp(p, min, 100) : min;
        regulator.Reset(start);
        _regulators[id] = regulator;
        return regulator;
    }

    private bool IsManaged(string id, ChannelRole role, FanReading? reading)
    {
        if (role != ChannelRole.Case) return true;
        if (_managedCaseChannels.Contains(id)) return true;
        if (reading?.Rpm is not > 0) return false;

        _managedCaseChannels.Add(id); // newly spinning fan on an empty header: manage it like the case fans
        return true;
    }

    private static FanCurve CurveFor(ChannelRole role, AppSettings settings)
    {
        var defaults = BuiltInFanModes.Default(settings.FanMode);
        var curves = settings.FanModes.GetValueOrDefault(settings.FanMode);
        var curve = role == ChannelRole.Case ? curves?.Case : curves?.Radiator;
        if (curve?.Points is { Count: > 0 }) return curve;
        return role == ChannelRole.Case ? defaults.Case : defaults.Radiator;
    }

    private bool UpdateGauge(AppSettings settings, double? cpuAvg, double seconds)
    {
        _secondsSinceLightSend += seconds;
        var light = settings.Light;
        if (light.Effect != LightEffect.TemperatureGauge || cpuAvg is not double cpu) return true;

        if (GaugeColor(settings, cpu) is not Rgb color) return true; // invalid color stops: leave the light as is

        bool changed = _lastSentColor is not Rgb last
            || TemperatureColorScale.ShouldSend(last, color, LightingTiming.MinHueDelta);
        if (!changed || _secondsSinceLightSend < LightingTiming.MinIntervalSeconds) return true;

        return SendGauge(color, light.Brightness);
    }

    private static Rgb? GaugeColor(AppSettings settings, double cpuAvg)
    {
        try { return new TemperatureColorScale(settings.ColorStops).Evaluate(cpuAvg); }
        catch { return null; }
    }

    private bool SendGauge(Rgb color, int brightness)
    {
        try
        {
            _rgb.Apply(LightEffect.TemperatureGauge, color, brightness);
            _lastSentColor = color;
            _secondsSinceLightSend = 0;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private Rgb? LightColorOf(AppSettings settings) => settings.Light.Effect switch
    {
        LightEffect.TemperatureGauge => _lastSentColor,
        LightEffect.Off => null,
        _ => settings.Light.Color,
    };

    private bool RgbIsAvailable()
    {
        try { return _rgb.IsAvailable; }
        catch { return false; }
    }

    private SensorSnapshot ReadSensors()
    {
        try
        {
            var s = _sensors.Read();
            return s with { Fans = s.Fans ?? [], GpuFans = s.GpuFans ?? [] };
        }
        catch
        {
            return new SensorSnapshot(null, null, null, null, [], []);
        }
    }

    private IReadOnlyList<string> ChannelIds()
    {
        try { return _fans.Channels ?? []; }
        catch { return []; }
    }

    private static double? Finite(double? value) =>
        value is double v && double.IsFinite(v) ? v : null;

    private EngineState EmptyState() => new(
        new SensorSnapshot(null, null, null, null, [], []),
        null, null, new SafetyState(false, false, false), [], null, "", false);
}
