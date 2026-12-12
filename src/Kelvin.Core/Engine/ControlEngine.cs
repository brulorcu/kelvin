using Kelvin.Core.Fans;
using Kelvin.Core.Hardware;
using Kelvin.Core.Lighting;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Engine;

/// <summary>
/// Ties sensors, safety, wiring probe, fan curves, pump, lighting and power mode together.
/// Single-threaded: callers serialize all calls.
/// </summary>
/// <remarks>
/// Pump protection: a channel whose effective role is Pump, whose saved role is Pump, or that the
/// last probe classified PumpLike, never gets less than <see cref="SafetyLimits.PumpMin"/>. A header once seen
/// PumpLike stays PumpLike when a later probe cannot read it. Everything else falls back to 100%.
/// </remarks>
public sealed class ControlEngine
{
    private const double StaticRetrySeconds = 5;

    private readonly ISensorSource _sensors;
    private readonly IFanController _fans;
    private readonly IRgbController _rgb;
    private readonly IPowerModeService _power;
    private readonly Func<AppSettings> _settings;

    private readonly SafetyMonitor _safety = new();
    private readonly WiringMonitor _monitor = new();
    private readonly Dictionary<string, (ChannelRole Role, ChannelRegulator Regulator)> _regulators = new();
    /// <summary>The percent that actually went out per channel on its last successful Set.</summary>
    private readonly Dictionary<string, double> _commanded = new();
    /// <summary>Empty-role channels that reported RPM > 0: managed as Case (P4).</summary>
    private readonly HashSet<string> _spunUpEmpty = new();
    /// <summary>Runtime suspects held at 100% until the next probe completes.</summary>
    private readonly HashSet<string> _held = new();
    private readonly ExponentialAverage _cpuFan = new(ResponseSpeeds.TimeConstantSeconds(ResponseSpeed.Normal));
    private readonly ExponentialAverage _gpuFan = new(ResponseSpeeds.TimeConstantSeconds(ResponseSpeed.Normal));

    private ProbeRunner? _probe;
    private IReadOnlyDictionary<string, ProbeClass>? _lastProbe;
    private WiringDecision? _decision;
    private bool _reprobeWanted;
    private double _secondsSinceProbeStart;
    private double _secondsSinceProbeEnd;
    private bool _pumpStopped;
    /// <summary>KABLO text of a runtime check (1 or 3) that fired; shown until a probe or a valid manual assignment settles it.</summary>
    private string? _suspectMessage;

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

    /// <summary>Raised after the engine changed the settings (saved wiring).</summary>
    public event Action? SettingsChanged;

    /// <summary>Receives every wiring decision change; null in tests.</summary>
    public Action<string>? Log { get; set; }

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
        // 1. Sensors.
        var settings = _settings();
        var snapshot = ReadSensors();
        var ids = ChannelIds();
        _secondsSinceProbeStart += seconds;
        _secondsSinceProbeEnd += seconds;

        // 2. Fan EMAs; the response setting applies live. Any non-finite value is missing.
        double tau = ResponseSpeeds.TimeConstantSeconds(settings.Response);
        _cpuFan.TimeConstantSeconds = tau;
        _gpuFan.TimeConstantSeconds = tau;
        double? cpuRaw = Finite(snapshot.CpuTempC);
        double? gpuRaw = Finite(snapshot.GpuTempC);
        double? cpuFan = cpuRaw is double c ? _cpuFan.Add(c, seconds) : null;
        double? gpuFan = gpuRaw is double g ? _gpuFan.Add(g, seconds) : null;
        _lastCpuAvg = cpuFan;

        // 3. Safety on raw values.
        var safety = _safety.Update(cpuRaw, gpuRaw, seconds);

        // 4./5. Probe, or the runtime wiring check.
        if (_probe is not null) FeedProbe(snapshot.Fans, seconds, settings);
        else WatchWiring(snapshot.Fans, WatchedRoles(EffectiveRoles(ids, settings), settings), seconds);
        if (_probe is null && ProbeDue()) StartProbe(ids);

        // 6.–8. Targets by effective role, then set the fans.
        bool probing = _probe is not null;
        var proposal = EffectiveRoles(ids, settings);
        var roles = RunRoles(proposal, settings);
        bool fullSpeed = safety.Emergency || safety.CpuLost || _pumpStopped
            || _decision?.Status == WiringStatus.ProbeFailed;
        bool pumpMissing = _decision?.Status == WiringStatus.PumpMissing;

        var channels = new List<ChannelState>();
        foreach (var id in ids)
        {
            var reading = snapshot.Fans.FirstOrDefault(f => f.ChannelId == id);
            var role = roles[id];
            var probe = ProbeOf(id);
            bool pumpProtected = role == ChannelRole.Pump || probe == ProbeClass.PumpLike;

            if (role == ChannelRole.Empty && reading?.Rpm is double rpm && double.IsFinite(rpm) && rpm > 0)
                _spunUpEmpty.Add(id);
            var runAs = role == ChannelRole.Empty && _spunUpEmpty.Contains(id) ? ChannelRole.Case : role;
            bool managed = probing || runAs != ChannelRole.Empty || pumpProtected;

            double? target = null;
            if (managed)
            {
                bool full = probing || fullSpeed || _held.Contains(id) || (pumpMissing && role == ChannelRole.Pump);
                target = Target(id, runAs, pumpProtected, reading, settings, cpuFan, gpuFan, safety, full, seconds);
                Send(id, target.Value);
            }

            channels.Add(new ChannelState(
                id, ChannelRoles.DisplayName(runAs), runAs, probe, reading?.Rpm,
                target ?? reading?.Percent ?? 0, managed));
        }

        bool rgbOk = UpdateGauge(settings, cpuFan, seconds);
        RetryStaticLight(seconds);

        // 9. State.
        return new EngineState(
            snapshot, cpuFan, gpuFan, safety, channels, WiringStateOf(proposal), _pumpStopped,
            settings.FanMode, settings.PowerMode, rgbOk && RgbIsAvailable());
    }

    /// <summary>Best effort: every channel to 100; regulators reset so recovery ramps down smoothly. Never feeds the probe.</summary>
    private EngineState FailSafe()
    {
        AppSettings? settings = null;
        try { settings = _settings(); } catch { /* the fault may be the settings themselves */ }

        var ids = ChannelIds();
        IReadOnlyDictionary<string, ChannelRole> roles;
        try { roles = EffectiveRoles(ids, settings); }
        catch { roles = ids.Distinct().ToDictionary(id => id, ChannelRoles.LegacyRoleOf); }

        var channels = new List<ChannelState>();
        foreach (var id in ids)
        {
            Send(id, 100);
            var role = roles.TryGetValue(id, out var r) ? r : ChannelRoles.LegacyRoleOf(id);
            channels.Add(new ChannelState(id, ChannelRoles.DisplayName(role), role, ProbeOf(id), null, 100, true));
        }
        ResetRegulators(100);

        return EmptyState() with
        {
            Channels = channels,
            Wiring = WiringStateOf(roles),
            PumpStopped = _pumpStopped,
            FanMode = settings?.FanMode ?? FanMode.Balanced,
            PowerMode = settings?.PowerMode ?? PowerMode.Balanced,
        };
    }

    // ---- Wiring ----

    private void StartProbe(IReadOnlyList<string> ids)
    {
        _probe = new ProbeRunner(ids);
        _secondsSinceProbeStart = 0;
        Log?.Invoke("Kablo ölçümü başladı: bütün fanlar %100.");
    }

    private void FeedProbe(IReadOnlyList<FanReading> fans, double seconds, AppSettings settings)
    {
        var probe = _probe!;
        probe.Add(fans, seconds);
        if (!probe.IsDone) return;

        _probe = null;
        _secondsSinceProbeEnd = 0;
        var raw = probe.Result();
        _lastProbe = KeepKnownPumps(_lastProbe, raw);
        _held.Clear();
        _spunUpEmpty.Clear();
        _reprobeWanted = false;
        _suspectMessage = null;
        // A probe that read nothing at all still fails (all fans 100%); otherwise known pumps count as seen.
        var basis = raw.Values.All(c => c == ProbeClass.Unknown) ? raw : _lastProbe;
        SetDecision(WiringPlanner.Decide(basis, settings.ChannelAssignments));
    }

    /// <summary>A header that was PumpLike and now reads nothing stays PumpLike: an RPM dropout must not unprotect the pump.</summary>
    private static IReadOnlyDictionary<string, ProbeClass> KeepKnownPumps(
        IReadOnlyDictionary<string, ProbeClass>? previous, IReadOnlyDictionary<string, ProbeClass> raw)
    {
        var merged = raw.ToDictionary(p => p.Key, p => p.Value);
        if (previous is null) return merged;
        foreach (var (id, cls) in previous)
            if (cls == ProbeClass.PumpLike && merged.TryGetValue(id, out var now) && now == ProbeClass.Unknown)
                merged[id] = ProbeClass.PumpLike;
        return merged;
    }

    private void WatchWiring(IReadOnlyList<FanReading> fans, IReadOnlyDictionary<string, ChannelRole> roles, double seconds)
    {
        var result = _monitor.Update(fans, roles, _commanded, seconds);
        if (result.PumpStopped != _pumpStopped)
            Log?.Invoke(result.PumpStopped ? "Pompa durdu: bütün fanlar %100." : "Pompa yeniden dönüyor.");
        _pumpStopped = result.PumpStopped;

        foreach (var id in result.Suspects)
        {
            // A Pump header that reads like a fan, where the last probe already saw a fan: the decision
            // already carries the warning, and re-probing would only repeat the same answer every 30 s.
            bool pumpHeader = roles.GetValueOrDefault(id) == ChannelRole.Pump;
            if (pumpHeader && ProbeOf(id) == ProbeClass.Fan) continue;

            if (_held.Add(id))
            {
                _suspectMessage = pumpHeader
                    ? "Pompa girişinde fan var gibi görünüyor."    // check 3
                    : $"{id} girişinde pompa var gibi görünüyor."; // check 1
                Log?.Invoke($"KABLO: {_suspectMessage} {id} %100, yeniden ölçülecek.");
            }
            _reprobeWanted = true;
        }
    }

    private bool ProbeDue()
    {
        if (_decision is null) return true; // the first probe
        if (_decision.Status == WiringStatus.ProbeFailed && _secondsSinceProbeEnd >= SafetyLimits.ProbeRetrySeconds) return true;
        return _reprobeWanted && _secondsSinceProbeStart >= SafetyLimits.ReprobeMinIntervalSeconds;
    }

    private void SetDecision(WiringDecision decision)
    {
        var old = _decision;
        _decision = decision;
        _monitor.Reset(); // roles changed: per-channel counters belong to the old roles
        _pumpStopped = false;

        bool changed = old is null || old.Status != decision.Status || old.Message != decision.Message
            || !SameRoles(old.Effective, decision.Effective);
        if (changed)
            Log?.Invoke($"Kablo kararı: {decision.Status}; " +
                string.Join(", ", decision.Effective.OrderBy(r => r.Key).Select(r => $"{r.Key}={r.Value}")) +
                (decision.Message.Length > 0 ? $" — {decision.Message}" : ""));
    }

    /// <summary>The roles the engine runs with: the decision (or, before it, the saved/legacy roles),
    /// completed with the default role for any channel it doesn't name.</summary>
    private Dictionary<string, ChannelRole> EffectiveRoles(IReadOnlyList<string> ids, AppSettings? settings)
    {
        var roles = new Dictionary<string, ChannelRole>();
        var source = _decision?.Effective ?? settings?.ChannelAssignments;
        if (source is not null)
            foreach (var (id, role) in source) roles[id] = role;

        foreach (var id in ids)
        {
            if (roles.ContainsKey(id)) continue;
            roles[id] = ProbeOf(id) is ProbeClass probe
                ? WiringPlanner.DefaultAssignment(new Dictionary<string, ProbeClass> { [id] = probe })[id]
                : ChannelRoles.LegacyRoleOf(id);
        }
        return roles;
    }

    /// <summary>
    /// The roles the runtime check watches: the run roles, except that a header which is Pump only through its saved
    /// role (R8) and that the last probe saw empty keeps its decision role (R9). The pump has left that header, so
    /// its 0 rpm must not raise POMPA DURDU; it still keeps the pump floor through the run roles.
    /// </summary>
    private Dictionary<string, ChannelRole> WatchedRoles(Dictionary<string, ChannelRole> effective, AppSettings settings)
    {
        var roles = RunRoles(effective, settings);
        foreach (var (id, role) in effective)
            if (role != ChannelRole.Pump && roles[id] == ChannelRole.Pump && ProbeOf(id) == ProbeClass.Empty)
                roles[id] = role;
        return roles;
    }

    /// <summary>The roles the fans run with: <paramref name="effective"/>, with every header saved as Pump kept as Pump
    /// until the user saves a different role (R8), so a saved pump never drops to a fan curve.</summary>
    private static Dictionary<string, ChannelRole> RunRoles(Dictionary<string, ChannelRole> effective, AppSettings settings)
    {
        if (settings.ChannelAssignments is not { } saved) return effective;
        var roles = new Dictionary<string, ChannelRole>(effective);
        foreach (var (id, role) in saved)
            if (role == ChannelRole.Pump) roles[id] = ChannelRole.Pump;
        return roles;
    }

    private ProbeClass? ProbeOf(string id) =>
        _lastProbe is not null && _lastProbe.TryGetValue(id, out var probe) ? probe : null;

    private WiringState WiringStateOf(IReadOnlyDictionary<string, ChannelRole> roles)
    {
        bool probing = _probe is not null || _decision is null;
        if (_suspectMessage is not null)
            return new WiringState(probing, WiringStatus.Mismatch, true, false, _suspectMessage, roles,
                _lastProbe ?? new Dictionary<string, ProbeClass>());

        var status = _decision?.Status ?? WiringStatus.Match;
        return new WiringState(
            probing,
            status,
            status is WiringStatus.Mismatch or WiringStatus.PumpMissing,
            !probing && _decision?.CanConfirm == true,
            _decision?.Message ?? "",
            roles,
            _lastProbe ?? new Dictionary<string, ProbeClass>());
    }

    /// <summary>"Doğru, kaydet": saves the decision's roles and clears the warning.</summary>
    public void ConfirmWiring()
    {
        if (_shutDown || _probe is not null || _suspectMessage is not null || _decision is not { CanConfirm: true }) return;

        var settings = _settings();
        var roles = EffectiveRoles(ChannelIds(), settings);
        settings.ChannelAssignments = new Dictionary<string, ChannelRole>(roles);
        SetDecision(new WiringDecision(WiringStatus.Match, new Dictionary<string, ChannelRole>(roles), false, ""));
        SettingsChanged?.Invoke();
    }

    /// <summary>"Elle düzelt": saves one header's role if the last probe allows it, and re-decides against that probe.
    /// A header saved as Pump runs as Pump (≥80%) whatever the decision proposes; the warning stays as the decision says.</summary>
    public bool TrySetRole(string channelId, ChannelRole role)
    {
        if (_shutDown || !Enum.IsDefined(role)) return false;
        var ids = ChannelIds();
        if (!ids.Contains(channelId)) return false;
        if (!ManualRoleRules.Allowed(ProbeOf(channelId) ?? ProbeClass.Unknown).Contains(role)) return false;

        var settings = _settings();
        var saved = settings.ChannelAssignments is { } current
            ? new Dictionary<string, ChannelRole>(current)
            : EffectiveRoles(ids, settings);
        saved[channelId] = role;
        settings.ChannelAssignments = saved;

        if (_lastProbe is not null) SetDecision(WiringPlanner.Decide(_lastProbe, saved));
        else _monitor.Reset();
        if (_decision?.Status == WiringStatus.Match) _suspectMessage = null;
        Log?.Invoke($"{channelId} rolü elle {role} yapıldı.");
        SettingsChanged?.Invoke();
        return true;
    }

    private static bool SameRoles(IReadOnlyDictionary<string, ChannelRole> a, IReadOnlyDictionary<string, ChannelRole> b) =>
        a.Count == b.Count && a.All(r => b.TryGetValue(r.Key, out var role) && role == r.Value);

    // ---- Fans ----

    private double Target(
        string id, ChannelRole role, bool pumpProtected, FanReading? reading, AppSettings settings,
        double? cpuFan, double? gpuFan, SafetyState safety, bool full, double seconds)
    {
        if (full)
        {
            ResetRegulator(id, 100);
            return 100;
        }

        double target;
        try
        {
            if (role == ChannelRole.Pump)
            {
                target = Math.Clamp((double)settings.PumpPercent, SafetyLimits.PumpMin, 100);
            }
            else
            {
                var regulator = RegulatorFor(id, role, reading);
                regulator.Curve = CurveFor(role, settings).Sanitized(ChannelRoles.MinPercent(role));

                if (cpuFan is not double cpu)
                {
                    target = regulator.Current; // brief gap before CpuLost: hold
                }
                else
                {
                    double temp = role == ChannelRole.Case
                        && settings.CaseFanSource == CaseFanSource.MaxCpuGpu
                        && !safety.GpuLost
                        && gpuFan is double gpu
                            ? Math.Max(cpu, gpu)
                            : cpu;
                    target = regulator.Update(temp, seconds);
                }
            }
        }
        catch
        {
            target = double.NaN; // broken curve: fail safe below
        }

        if (!double.IsFinite(target))
        {
            ResetRegulator(id, 100);
            return 100;
        }
        return pumpProtected ? Math.Max(target, SafetyLimits.PumpMin) : target;
    }

    private void Send(string id, double percent)
    {
        try
        {
            _fans.Set(id, percent);
            _commanded[id] = percent;
        }
        catch { /* one failing channel never stops the others */ }
    }

    private ChannelRegulator RegulatorFor(string id, ChannelRole role, FanReading? reading)
    {
        if (_regulators.TryGetValue(id, out var entry) && entry.Role == role) return entry.Regulator;

        // New channel or new role: start from what the channel runs at now, so it ramps instead of jumping.
        double min = ChannelRoles.MinPercent(role);
        var regulator = new ChannelRegulator(BuiltInFanModes.Default(FanMode.Balanced).Radiator, min);
        double start = _commanded.TryGetValue(id, out var sent) ? sent
            : reading?.Percent is double p && double.IsFinite(p) ? p
            : min;
        regulator.Reset(Math.Clamp(start, min, 100));
        _regulators[id] = (role, regulator);
        return regulator;
    }

    private void ResetRegulator(string id, double percent)
    {
        if (_regulators.TryGetValue(id, out var entry)) entry.Regulator.Reset(percent);
    }

    private void ResetRegulators(double percent)
    {
        foreach (var (_, regulator) in _regulators.Values) regulator.Reset(percent);
    }

    private static FanCurve CurveFor(ChannelRole role, AppSettings settings)
    {
        var defaults = BuiltInFanModes.Default(settings.FanMode);
        var curves = settings.FanModes?.GetValueOrDefault(settings.FanMode);
        var curve = role == ChannelRole.Case ? curves?.Case : curves?.Radiator;
        if (curve?.Points is { Count: > 0 }) return curve;
        return role == ChannelRole.Case ? defaults.Case : defaults.Radiator;
    }

    // ---- Settings, resume, shutdown ----

    /// <summary>Applies the power mode and the light.</summary>
    public void ApplySettings()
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

    /// <summary>After sleep: fresh averages and regulators. The wiring is not re-probed (cables don't change in sleep).</summary>
    public void OnResume()
    {
        if (_shutDown) return;
        _cpuFan.Reset();
        _gpuFan.Reset();
        _lastCpuAvg = null;
        _regulators.Clear();
        ApplySettings();
    }

    public void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        try { _fans.ReleaseAll(); } catch { /* best effort on exit */ }
        try { _rgb.RestoreBackup(); } catch { /* best effort on exit */ }
    }

    // ---- Light (interim; Task 8 replaces it with the light EMA, zones and fade) ----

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

    private bool UpdateGauge(AppSettings settings, double? cpuAvg, double seconds)
    {
        _secondsSinceLightSend += seconds;
        var light = settings.Light;
        if (light.Effect != LightEffect.TemperatureGauge || cpuAvg is not double cpu) return true;

        if (GaugeColor(settings, cpu) is not Rgb color) return true; // invalid color stops: leave the light as is

        if (_lastSentColor == color) return true;

        return SendGauge(color, light.Brightness);
    }

    private static Rgb? GaugeColor(AppSettings settings, double cpuAvg)
    {
        // TODO Task 8: replaced by the light EMA, a ZoneTracker owned by the engine and ColorFade.
        if (ColorZones.Validate(settings.ColorStops) is not null) return null;
        var zones = new ColorZones(settings.ColorStops);
        return zones.ColorOf(zones.ZoneOf(cpuAvg));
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

    // ---- Helpers ----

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
        try { return _fans.Channels?.Distinct().ToList() ?? []; }
        catch { return []; }
    }

    private static double? Finite(double? value) =>
        value is double v && double.IsFinite(v) ? v : null;

    private EngineState EmptyState() => new(
        new SensorSnapshot(null, null, null, null, [], []),
        null, null, new SafetyState(false, false, false), [],
        new WiringState(_probe is not null || _decision is null, _decision?.Status ?? WiringStatus.Match, false, false, "",
            new Dictionary<string, ChannelRole>(), new Dictionary<string, ProbeClass>()),
        false, FanMode.Balanced, PowerMode.Balanced, false);
}
