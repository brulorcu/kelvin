using Kelvin.Core.Alerts;
using Kelvin.Core.Localization;
using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Engine;

public class ControlEngineLightAlertTests
{
    private const string Cpu = "CPU Fan";
    private const string Pump = "Pump Fan";
    private const string Case1 = "System Fan #1";
    private const string Case2 = "System Fan #2";
    private const int ProbeTicks = SafetyLimits.ProbeSeconds + 1;

    private static readonly Rgb Blue = new(0x3B, 0x82, 0xF6);
    private static readonly Rgb Yellow = new(0xFA, 0xCC, 0x15);
    private static readonly DateTime Now = new(2026, 12, 12, 21, 30, 0);

    private readonly FakeFans _fans = new(Cpu, Pump, Case1, Case2);
    private readonly FakeSensors _sensors;
    private readonly FakeRgb _rgb = new();
    private readonly FakePower _power = new();
    private readonly AppSettings _settings = AppSettings.CreateDefault();
    private readonly List<string> _log = new();

    public ControlEngineLightAlertTests()
    {
        _sensors = new FakeSensors(_fans) { Cpu = 60, Gpu = 50 };
    }

    private static double PumpRpm(double percent) => 2000 + 1850 * Math.Clamp((percent - 30) / 70, 0, 1);
    private static double RadiatorRpm(double percent) => 19.45 * percent;
    private static double CaseRpm(double percent) => 12 * percent;

    private void CorrectWiring() => _sensors.RpmFor = (id, p) => id switch
    {
        Cpu => RadiatorRpm(p),
        Pump => PumpRpm(p),
        Case1 => CaseRpm(p),
        _ => 0,
    };

    private void TodaysWiring() => _sensors.RpmFor = (id, p) => id switch
    {
        Cpu => PumpRpm(p),
        Pump => RadiatorRpm(p),
        Case1 => CaseRpm(p),
        _ => 0,
    };

    private void LegacySaved() => _settings.ChannelAssignments = new()
    {
        [Cpu] = ChannelRole.Radiator,
        [Pump] = ChannelRole.Pump,
        [Case1] = ChannelRole.Case,
        [Case2] = ChannelRole.Case,
    };

    private ControlEngine Engine()
    {
        var engine = new ControlEngine(_sensors, _fans, _rgb, _power, () => _settings, () => Now);
        engine.Log = _log.Add;
        return engine;
    }

    private static EngineState Run(ControlEngine engine, int ticks)
    {
        EngineState state = null!;
        for (int i = 0; i < ticks; i++) state = engine.Tick(1);
        return state;
    }

    private IEnumerable<string> AlertLines(string label) => _log.Where(l => l.StartsWith($"UYARI {label}:"));

    // ---- Light ----

    [Fact]
    public void Light_UsesLightEmaAndZones_NotRawSpikes()
    {
        var engine = Engine();
        var state = engine.Tick(1);
        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Equal((LightEffect.TemperatureGauge, Blue, 10), _rgb.LastApplied);
        Assert.Equal(Blue, state.LightColor);
        Assert.Equal(0, state.CpuZone);
        Assert.Equal(0, state.GpuZone);

        _sensors.Cpu = 80; // a Tctl spike: raw far into the yellow and red zones
        for (int i = 0; i < 3; i++)
        {
            state = engine.Tick(1);
            Assert.True(state.CpuLightC < 70, $"light EMA {state.CpuLightC}");
            Assert.Equal(0, state.CpuZone);
        }

        _sensors.Cpu = 60;
        state = Run(engine, 30);

        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Equal(Blue, state.LightColor);
        Assert.InRange(state.CpuLightC!.Value, 60, 62); // the spike still decays in the 20 s average
        Assert.Equal(50, state.GpuLightC!.Value, 0);
    }

    [Fact]
    public void Light_ZoneChange_FadesOverThreeTicks()
    {
        var engine = Engine();
        engine.Tick(1);
        Assert.Single(_rgb.Applied);

        // The light EMA crosses 72 (boundary 70 + 2) after ~33 s and must then stay there for 10 s.
        _sensors.Cpu = 75;
        var sendTicks = new List<int>();
        for (int tick = 1; tick <= 80; tick++)
        {
            int before = _rgb.Applied.Count;
            engine.Tick(1);
            if (_rgb.Applied.Count > before) sendTicks.Add(tick);
        }

        Assert.Equal(3, sendTicks.Count);
        Assert.Equal([sendTicks[0], sendTicks[0] + 1, sendTicks[0] + 2], sendTicks);
        Assert.True(sendTicks[0] > 40, $"fade started at {sendTicks[0]} s: no dwell");
        Assert.Equal(
            [new Rgb(123, 155, 171), new Rgb(186, 179, 96), Yellow],
            _rgb.Applied.Skip(1).Select(a => a.Color));
        Assert.All(_rgb.Applied, a => Assert.Equal(LightEffect.TemperatureGauge, a.Effect));
    }

    [Fact]
    public void Light_InvalidStops_LeavesLightUnchanged()
    {
        var engine = Engine();
        engine.Tick(1);
        Assert.Equal(1, _rgb.ApplyCount);

        _settings.ColorStops = [new(50, Blue), new(52, Yellow), new(90, Blue)]; // gap < 5 °C
        _sensors.Cpu = 85;
        var state = Run(engine, 60);
        engine.ApplySettings();

        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Equal(Blue, state.LightColor);
        Assert.Null(state.CpuZone);
        Assert.Null(state.GpuZone);
        Assert.Single(_power.Calls); // the rest of ApplySettings still runs
    }

    [Fact]
    public void Light_StaticEffect_RetriedEvery5s()
    {
        _settings.Light = new LightSettings(LightEffect.Static, new Rgb(1, 2, 3), 4);
        var engine = Engine();
        _rgb.Throw = true;
        engine.ApplySettings();
        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Null(_rgb.LastApplied);

        Run(engine, 3); // under 5 s since the failure: no retry yet
        Assert.Equal(1, _rgb.ApplyCount);

        _rgb.Throw = false;
        var state = Run(engine, 3); // 5 s passed: the retry succeeds
        Assert.Equal(2, _rgb.ApplyCount);
        Assert.Equal((LightEffect.Static, new Rgb(1, 2, 3), 4), _rgb.LastApplied);
        Assert.Equal(new Rgb(1, 2, 3), state.LightColor);

        Run(engine, 20); // applied once successfully: no more sends
        Assert.Equal(2, _rgb.ApplyCount);
    }

    [Fact]
    public void Light_BrightnessChange_ResendsCurrentColour()
    {
        var engine = Engine();
        Run(engine, 5);
        Assert.Equal(1, _rgb.ApplyCount);

        _settings.Light = _settings.Light with { Brightness = 3 };
        engine.ApplySettings();

        Assert.Equal(2, _rgb.ApplyCount);
        Assert.Equal((LightEffect.TemperatureGauge, Blue, 3), _rgb.LastApplied);
        Run(engine, 10);
        Assert.Equal(2, _rgb.ApplyCount);
    }

    [Fact]
    public void Light_GaugeSendFailure_DoesNotAffectFansAndIsRetried()
    {
        _rgb.Throw = true;
        var engine = Engine();
        var state = engine.Tick(1);
        Assert.False(state.RgbAvailable);
        Assert.Equal(_fans.Channels.Order(), _fans.Last.Keys.Order());

        _rgb.Throw = false;
        state = Run(engine, 5);
        Assert.True(state.RgbAvailable);
        Assert.Equal((LightEffect.TemperatureGauge, Blue, 10), _rgb.LastApplied);
    }

    // ---- Alerts ----

    [Fact]
    public void Alerts_CableRaise_LoggedOnce()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        var state = Run(engine, ProbeTicks + 30);

        Assert.True(state.Wiring.CableWarning);
        var cable = Assert.Single(state.Alerts, a => a.Kind == AlertKind.Cable);
        Assert.Equal(Now, cable.At);
        Assert.Equal(state.Wiring.Message, cable.Text);
        Assert.Single(AlertLines("KABLO"));

        // The user fixes the roles by hand: the warning clears and is not raised again.
        Assert.True(engine.TrySetRole(Cpu, ChannelRole.Pump));
        Assert.True(engine.TrySetRole(Pump, ChannelRole.Radiator));
        state = Run(engine, 10);
        Assert.False(state.Wiring.CableWarning);
        Assert.Single(state.Alerts, a => a.Kind == AlertKind.Cable);
        Assert.Single(AlertLines("KABLO"));
    }

    [Fact]
    public void Alerts_FirstCableAlert_IsTheProbeDecision()
    {
        // Today's miswiring, with the pump already spinning fast under BIOS control before Kelvin starts.
        LegacySaved();
        _sensors.RpmFor = (id, p) => id switch
        {
            Cpu => 3850,
            Pump => RadiatorRpm(p),
            Case1 => CaseRpm(p),
            _ => 0,
        };
        var engine = Engine();
        var state = Run(engine, ProbeTicks + 30);

        var cable = Assert.Single(state.Alerts, a => a.Kind == AlertKind.Cable);
        Assert.Equal("Kablolar değişmiş görünüyor: pompa artık CPU Fan girişinde.", cable.Text.Render(Lang.Tr));
        Assert.Single(AlertLines("KABLO"));
        // Pump protection unchanged: the pump header never went below the floor, the probe ran it at 100.
        Assert.All(_fans.Calls.Where(c => c.Id == Cpu), c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"CPU Fan at {c.Percent}"));
        Assert.All(_fans.Calls.Take(_fans.Channels.Count), c => Assert.Equal(100, c.Percent));
        Assert.Equal(ChannelRole.Pump, state.Wiring.Effective[Cpu]);
    }

    [Fact]
    public void Alerts_TemperatureWarning_DoesNotChangeFanTargets()
    {
        // Two identical machines; only one GPU is hot. Case fans follow the CPU only, so the fans must not differ.
        LegacySaved();
        CorrectWiring();
        _settings.CaseFanSource = CaseFanSource.CpuOnly;
        var coolFans = new FakeFans(Cpu, Pump, Case1, Case2);
        var coolSensors = new FakeSensors(coolFans) { Cpu = 60, Gpu = 50, RpmFor = _sensors.RpmFor };
        var cool = new ControlEngine(coolSensors, coolFans, new FakeRgb(), new FakePower(), () => _settings, () => Now);

        _sensors.Gpu = 86;
        var hot = Engine();

        EngineState hotState = null!, coolState = null!;
        for (int tick = 1; tick <= ProbeTicks + 30; tick++)
        {
            hotState = hot.Tick(1);
            coolState = cool.Tick(1);
        }

        Assert.True(hotState.TemperatureWarning);
        Assert.Equal("Ekran kartı 86° — 10 sn'dir yüksek.", hotState.TemperatureText.Render(Lang.Tr));
        Assert.False(coolState.TemperatureWarning);
        Assert.Equal("", coolState.TemperatureText.Render(Lang.Tr));
        Assert.False(hotState.Safety.Emergency);
        Assert.Equal(coolFans.Calls, _fans.Calls);
        Assert.True(_fans.Last[Case1] < 100);

        var alert = Assert.Single(hotState.Alerts, a => a.Kind == AlertKind.Temperature);
        Assert.Equal("Ekran kartı 86° — 10 sn'dir yüksek.", alert.Text.Render(Lang.Tr));
        Assert.Single(AlertLines("SICAKLIK"));

        _sensors.Gpu = 70; // cooled down: clears on its own
        var state = hot.Tick(1);
        Assert.False(state.TemperatureWarning);
        Assert.Equal("", state.TemperatureText.Render(Lang.Tr));
    }

    [Fact]
    public void Alerts_PumpStoppedAndEmergency_Logged()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Pump ? 0 : correct(id, p);
        var state = Run(engine, SafetyLimits.PumpStoppedSeconds + 10);
        Assert.True(state.PumpStopped);
        var stopped = Assert.Single(state.Alerts, a => a.Kind == AlertKind.PumpStopped);
        Assert.Equal("Pompa durdu: bütün fanlar %100.", stopped.Text.Render(Lang.Tr));
        Assert.Single(AlertLines("POMPA DURDU"));

        _sensors.RpmFor = correct;
        Assert.False(engine.Tick(1).PumpStopped);

        _sensors.Cpu = 96; // emergency after 3 s; the 10 s temperature warning is not due yet
        state = Run(engine, SafetyLimits.EmergencySeconds + 5);

        Assert.True(state.Safety.Emergency);
        Assert.Equal([AlertKind.Emergency, AlertKind.PumpStopped], state.Alerts.Select(a => a.Kind)); // newest first
        Assert.Equal("Acil durum: bütün fanlar %100", state.Alerts[0].Text.Render(Lang.Tr));
        Assert.Single(AlertLines("ACİL DURUM"));
    }

    [Fact]
    public void PumpStopped_RoleChange_StaysLatchedUntilPumpSpins()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Pump ? 0 : correct(id, p);
        Assert.True(Run(engine, SafetyLimits.PumpStoppedSeconds).PumpStopped);

        // A role change re-decides the wiring; the pump is still stopped, so all fans stay at 100.
        Assert.True(engine.TrySetRole(Case1, ChannelRole.Case));
        for (int i = 0; i < 2 * SafetyLimits.PumpStoppedSeconds; i++)
        {
            int before = _fans.Calls.Count;
            var state = engine.Tick(1);
            Assert.True(state.PumpStopped, $"latch dropped after {i + 1} s");
            Assert.All(_fans.Calls.Skip(before), c => Assert.Equal(100, c.Percent));
        }
        Assert.Single(AlertLines("POMPA DURDU"));

        _sensors.RpmFor = correct; // the pump spins again
        var after = engine.Tick(1);
        Assert.False(after.PumpStopped);
        Assert.Single(after.Alerts, a => a.Kind == AlertKind.PumpStopped);
    }

    [Fact]
    public void Alerts_FirstRunAndAlertsSnapshot()
    {
        CorrectWiring(); // nothing saved: first run
        var engine = Engine();
        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.FirstRun, state.Wiring.Status);
        var first = Assert.Single(state.Alerts);
        Assert.Equal(AlertKind.FirstRun, first.Kind);

        var snapshot = state.Alerts;
        _sensors.Cpu = 96;
        var later = Run(engine, SafetyLimits.EmergencySeconds + 1);
        Assert.Equal(2, later.Alerts.Count);
        Assert.Single(snapshot); // a published state never changes under its reader
    }
}
