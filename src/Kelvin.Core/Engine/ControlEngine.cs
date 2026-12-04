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
    private const int AverageWindow = 5;
    private const double StaticRetrySeconds = 5;
    private const string RadiatorChannel = "CPU Fan";
    private const string CaseTemplateChannel = "System Fan #1";

    private readonly ISensorSource _sensors;
    private readonly IFanController _fans;
    private readonly IRgbController _rgb;
    private readonly IPowerModeService _power;
    private readonly Func<AppSettings> _settings;

    private readonly SafetyMonitor _safety = new();
    private readonly Dictionary<string, ChannelRegulator> _regulators = new();
    private RollingAverage _cpuAverage = new(AverageWindow);
    private RollingAverage _gpuAverage = new(AverageWindow);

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

    /// <summary>Raised when the engine changed the settings (e.g. added a curve for a newly spinning fan).</summary>
    public event Action? SettingsChanged;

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
        var profile = ActiveProfileOf(settings);
        var snapshot = ReadSensors();

        // Same "missing" definition for averages and safety: any non-finite value is missing.
        double? cpuRaw = Finite(snapshot.CpuTempC);
        double? gpuRaw = Finite(snapshot.GpuTempC);
        double? cpuAvg = cpuRaw is double c ? _cpuAverage.Add(c) : null;
        double? gpuAvg = gpuRaw is double g ? _gpuAverage.Add(g) : null;
        _lastCpuAvg = cpuAvg;

        var safety = _safety.Update(cpuRaw, gpuRaw, seconds);
        bool fullSpeed = safety.Emergency || safety.CpuLost;

        var channels = new List<ChannelState>();
        foreach (var id in ChannelIds())
        {
            var reading = snapshot.Fans.FirstOrDefault(f => f.ChannelId == id);
            var role = ChannelRoles.RoleOf(id);
            double? target = null;
            bool managed = IsManaged(id, role, reading, profile, settings);

            if (managed)
            {
                target = Target(id, role, reading, profile, settings, cpuAvg, gpuAvg, safety, fullSpeed, seconds);
                try { _fans.Set(id, target.Value); }
                catch { /* one failing channel never stops the others */ }
            }

            channels.Add(new ChannelState(
                id,
                settings.ChannelNames?.GetValueOrDefault(id) ?? id,
                role,
                reading?.Rpm,
                target ?? reading?.Percent ?? 0,
                managed));
        }

        bool rgbOk = UpdateGauge(profile, settings, cpuAvg, seconds);
        RetryStaticLight(seconds);

        return new EngineState(
            snapshot, cpuAvg, gpuAvg, safety, channels,
            LightColorOf(profile), profile.Name, rgbOk && RgbIsAvailable());
    }

    /// <summary>Best effort: every channel to 100; regulators reset so recovery ramps down smoothly.</summary>
    private EngineState FailSafe()
    {
        var channels = new List<ChannelState>();
        foreach (var id in ChannelIds())
        {
            try { _fans.Set(id, 100); }
            catch { /* keep going */ }
            channels.Add(new ChannelState(id, id, ChannelRoles.RoleOf(id), null, 100, true));
        }
        foreach (var regulator in _regulators.Values) regulator.Reset(100);

        return EmptyState() with { Channels = channels };
    }

    public void ApplyActiveProfile()
    {
        if (_shutDown) return;
        var settings = _settings();
        var profile = ActiveProfileOf(settings);

        try { _power.TrySet(profile.PowerMode); }
        catch { /* power mode is best effort */ }

        var light = profile.Light;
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
        var light = ActiveProfileOf(_settings()).Light;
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
        _cpuAverage = new RollingAverage(AverageWindow);
        _gpuAverage = new RollingAverage(AverageWindow);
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
        string id, ChannelRole role, FanReading? reading, Profile profile, AppSettings settings,
        double? cpuAvg, double? gpuAvg, SafetyState safety, bool fullSpeed, double seconds)
    {
        var regulator = RegulatorFor(id, reading);
        double target;
        try
        {
            if (fullSpeed)
            {
                regulator.Reset(100);
                return 100;
            }

            if (role == ChannelRole.Pump)
                return Math.Clamp((double)profile.PumpPercent, SafetyLimits.PumpMin, 100);

            regulator.Curve = CurveFor(id, role, profile).Sanitized(ChannelRoles.MinPercent(id));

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

    private ChannelRegulator RegulatorFor(string id, FanReading? reading)
    {
        if (_regulators.TryGetValue(id, out var regulator)) return regulator;

        double min = ChannelRoles.MinPercent(id);
        regulator = new ChannelRegulator(DefaultCurve(RadiatorChannel), min);
        double start = reading?.Percent is double p && double.IsFinite(p) ? Math.Clamp(p, min, 100) : min;
        regulator.Reset(start);
        _regulators[id] = regulator;
        return regulator;
    }

    private bool IsManaged(string id, ChannelRole role, FanReading? reading, Profile profile, AppSettings settings)
    {
        if (role != ChannelRole.Case) return true;
        if (Usable(profile.Curves.GetValueOrDefault(id))) return true;
        if (reading?.Rpm is not > 0) return false;

        // Newly spinning fan on an empty header: give it a copy of the case curve.
        var template = profile.Curves.GetValueOrDefault(CaseTemplateChannel);
        if (!Usable(template)) template = DefaultCurve(CaseTemplateChannel);
        profile.Curves[id] = new FanCurve(template!.Points.ToList());
        SettingsChanged?.Invoke();
        return true;
    }

    private static FanCurve CurveFor(string id, ChannelRole role, Profile profile)
    {
        var curve = profile.Curves.GetValueOrDefault(id);
        if (Usable(curve)) return curve!;
        if (role == ChannelRole.Case)
        {
            var template = profile.Curves.GetValueOrDefault(CaseTemplateChannel);
            return Usable(template) ? template! : DefaultCurve(CaseTemplateChannel);
        }
        return DefaultCurve(RadiatorChannel);
    }

    private static bool Usable(FanCurve? curve) => curve?.Points is { Count: > 0 };

    private static FanCurve DefaultCurve(string channel) =>
        BuiltInProfiles.Default(BuiltInProfiles.Balanced).Curves[channel];

    private bool UpdateGauge(Profile profile, AppSettings settings, double? cpuAvg, double seconds)
    {
        _secondsSinceLightSend += seconds;
        var light = profile.Light;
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

    private Rgb? LightColorOf(Profile profile) => profile.Light.Effect switch
    {
        LightEffect.TemperatureGauge => _lastSentColor,
        LightEffect.Off => null,
        _ => profile.Light.Color,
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

    private static Profile ActiveProfileOf(AppSettings settings) =>
        settings.Profiles.FirstOrDefault(p => p.Name == settings.ActiveProfile)
        ?? settings.Profiles.FirstOrDefault(p => p.Name == BuiltInProfiles.Balanced)
        ?? settings.Profiles.FirstOrDefault()
        ?? BuiltInProfiles.Default(BuiltInProfiles.Balanced);

    private EngineState EmptyState() => new(
        new SensorSnapshot(null, null, null, null, [], []),
        null, null, new SafetyState(false, false, false), [], null, "", false);
}
