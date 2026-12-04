using Kelvin.Core.Engine;
using Kelvin.Core.Lighting;
using Kelvin.Core.Settings;

namespace Kelvin.Tests.Engine;

public class ControlEngineTests
{
    private const string Cpu = "CPU Fan";
    private const string Pump = "Pump Fan";
    private const string Case1 = "System Fan #1";
    private const string Case2 = "System Fan #2";
    private const string Case3 = "System Fan #3";

    private readonly FakeSensors _sensors = new();
    private readonly FakeFans _fans = new(Cpu, Pump, Case1, Case2, Case3);
    private readonly FakeRgb _rgb = new();
    private readonly FakePower _power = new();
    private readonly AppSettings _settings = AppSettings.CreateDefault();

    public ControlEngineTests()
    {
        _sensors.Rpm[Cpu] = 1200;
        _sensors.Rpm[Pump] = 2500;
        _sensors.Rpm[Case1] = 800;
        _sensors.Rpm[Case2] = 0;
        _sensors.Rpm[Case3] = 0;
    }

    private ControlEngine Engine() => new(_sensors, _fans, _rgb, _power, () => _settings);

    private Profile Active => _settings.Profiles.Single(p => p.Name == _settings.ActiveProfile);

    private static EngineState Run(ControlEngine engine, int ticks)
    {
        EngineState state = null!;
        for (int i = 0; i < ticks; i++) state = engine.Tick(1);
        return state;
    }

    private List<(string Id, double Percent)> CallsOfTick(ControlEngine engine)
    {
        int before = _fans.Calls.Count;
        engine.Tick(1);
        return _fans.Calls.Skip(before).ToList();
    }

    [Fact]
    public void Tick_ChannelState_MarksOnlyManagedChannels()
    {
        _sensors.Cpu = 50;
        var state = Run(Engine(), 2);

        Assert.False(state.Channels.Single(c => c.Id == Case3).Managed);
        Assert.True(state.Channels.Single(c => c.Id == Cpu).Managed);
        Assert.True(state.Channels.Single(c => c.Id == Pump).Managed);
        Assert.True(state.Channels.Single(c => c.Id == Case1).Managed);
    }

    [Fact]
    public void Tick_Normal_SetsRadiatorFromCurve()
    {
        _sensors.Cpu = 75;
        var state = Run(Engine(), 20);

        Assert.Equal(55, _fans.Last[Cpu], 3);
        Assert.Equal(55, state.Channels.Single(c => c.Id == Cpu).TargetPercent, 3);
        Assert.Equal(75, state.CpuAvgC!.Value, 3);
    }

    [Fact]
    public void Tick_PumpAlwaysProfileValue()
    {
        _settings.ActiveProfile = BuiltInProfiles.Quiet;
        var engine = Engine();

        for (int i = 0; i < 5; i++)
        {
            var calls = CallsOfTick(engine);
            Assert.Equal(100, calls.Single(c => c.Id == Pump).Percent);
        }

        Active.PumpPercent = 80;
        Assert.Equal(80, CallsOfTick(engine).Single(c => c.Id == Pump).Percent);

        Active.PumpPercent = 50; // below the safety floor
        Assert.Equal(80, CallsOfTick(engine).Single(c => c.Id == Pump).Percent);
    }

    [Fact]
    public void Tick_Emergency_AllChannels100Immediately()
    {
        _sensors.Cpu = 96;
        var engine = Engine();

        Run(engine, 2);
        Assert.True(_fans.Last[Cpu] < 100);

        var calls = CallsOfTick(engine);
        Assert.Equal(new[] { Cpu, Pump, Case1 }, calls.Select(c => c.Id).OrderBy(id => id));
        Assert.All(calls, c => Assert.Equal(100, c.Percent));
        Assert.True(engine.Tick(1).Safety.Emergency);
    }

    [Fact]
    public void Tick_Emergency_ReturnsToCurveSmoothly()
    {
        _sensors.Cpu = 96;
        var engine = Engine();
        Run(engine, 3);

        _sensors.Cpu = 60;
        Run(engine, 6); // average falls below 88, emergency released

        Assert.False(engine.Tick(1).Safety.Emergency);
        Assert.True(_fans.Last[Cpu] < 100);
        Assert.True(_fans.Last[Cpu] >= 60, "ramps down at most 5%/s, no jump to the curve");
    }

    [Fact]
    public void Tick_CpuLost_AllChannels100()
    {
        var engine = Engine();
        Run(engine, 3);

        _sensors.Cpu = null;
        Run(engine, 2);
        Assert.True(_fans.Last[Cpu] < 100);

        var calls = CallsOfTick(engine);
        Assert.Equal(3, calls.Count);
        Assert.All(calls, c => Assert.Equal(100, c.Percent));
    }

    [Fact]
    public void Tick_CpuMissingBeforeLost_HoldsCurrent()
    {
        _sensors.Cpu = 75;
        var engine = Engine();
        Run(engine, 3);
        double before = _fans.Last[Cpu];

        _sensors.Cpu = null;
        engine.Tick(1);

        Assert.Equal(before, _fans.Last[Cpu], 3);
    }

    [Fact]
    public void Tick_SensorReadThrows_TreatedAsMissing()
    {
        _sensors.Throw = true;
        var state = Run(Engine(), 3);

        Assert.True(state.Safety.CpuLost);
        Assert.Null(state.CpuAvgC);
        Assert.All(new[] { Cpu, Pump, Case1 }, id => Assert.Equal(100, _fans.Last[id]));
    }

    [Theory]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void Tick_CpuNonFinite_TreatedAsLost_AllChannels100(double cpu)
    {
        _sensors.Cpu = cpu;
        var state = Run(Engine(), 3);

        Assert.True(state.Safety.CpuLost);
        Assert.All(new[] { Cpu, Pump, Case1 }, id => Assert.Equal(100, _fans.Last[id]));
    }

    [Fact]
    public void Tick_NullChannelNames_StillControlsEveryManagedChannel()
    {
        _settings.ChannelNames = null!;
        _sensors.Cpu = 75;
        var state = Run(Engine(), 20);

        Assert.Equal(55, _fans.Last[Cpu], 3); // normal curve control, no abort mid-loop
        Assert.True(_fans.Last.ContainsKey(Pump));
        Assert.True(_fans.Last.ContainsKey(Case1));
        Assert.Equal(Cpu, state.Channels.Single(c => c.Id == Cpu).DisplayName);
    }

    [Fact]
    public void Tick_SettingsThrows_AllChannels100()
    {
        var engine = new ControlEngine(_sensors, _fans, _rgb, _power, () => throw new InvalidOperationException("bad settings"));
        engine.Tick(1);

        Assert.All(_fans.Channels, id => Assert.Equal(100, _fans.Last[id]));
    }

    [Fact]
    public void Tick_FaultThenRecovery_RampsDownFrom100()
    {
        bool broken = false;
        var engine = new ControlEngine(_sensors, _fans, _rgb, _power,
            () => broken ? throw new InvalidOperationException("bad settings") : _settings);
        Run(engine, 5); // CPU 60 → radiator well below 100

        broken = true;
        engine.Tick(1);
        Assert.Equal(100, _fans.Last[Cpu]);

        broken = false;
        engine.Tick(1);
        Assert.Equal(95, _fans.Last[Cpu], 3); // 5%/s ramp, no jump back to the curve
    }

    [Fact]
    public void Tick_NullProfileCurves_AllChannels100()
    {
        Active.Curves = null!;
        Engine().Tick(1);

        Assert.All(_fans.Channels, id => Assert.Equal(100, _fans.Last[id]));
    }

    [Fact]
    public void Tick_GpuLost_CaseFollowsCpu()
    {
        _sensors.Cpu = 60;
        _sensors.Gpu = null;
        var state = Run(Engine(), 10);

        // Dengeli case curve: 50→30, 65→40 → 60 °C ≈ 36.67
        Assert.Equal(30 + 10 * (10 / 15.0), _fans.Last[Case1], 3);
        Assert.True(state.Safety.GpuLost);
    }

    [Fact]
    public void Tick_CaseFollowsMaxCpuGpu()
    {
        _sensors.Cpu = 60;
        _sensors.Gpu = 75;
        Run(Engine(), 15);

        Assert.Equal(60, _fans.Last[Case1], 3);
    }

    [Fact]
    public void Tick_CaseCpuOnly_IgnoresGpu()
    {
        _settings.CaseFanSource = CaseFanSource.CpuOnly;
        _sensors.Cpu = 60;
        _sensors.Gpu = 75;
        Run(Engine(), 15);

        Assert.Equal(30 + 10 * (10 / 15.0), _fans.Last[Case1], 3);
    }

    [Fact]
    public void Tick_NewSpinningChannel_GetsCaseCurve()
    {
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;

        Run(engine, 2);
        Assert.DoesNotContain(_fans.Calls, c => c.Id == Case2);
        Assert.False(Active.Curves.ContainsKey(Case2));

        _sensors.Rpm[Case2] = 900;
        Run(engine, 2);

        Assert.Contains(_fans.Calls, c => c.Id == Case2);
        Assert.Equal(Active.Curves[Case1].Points, Active.Curves[Case2].Points);
        Assert.NotSame(Active.Curves[Case1], Active.Curves[Case2]);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Tick_UnmanagedEmptyHeader_NeverSet()
    {
        _sensors.Percent[Case3] = 42;
        var state = Run(Engine(), 5);

        Assert.DoesNotContain(_fans.Calls, c => c.Id == Case3);
        var ch = state.Channels.Single(c => c.Id == Case3);
        Assert.Equal(42, ch.TargetPercent);
        Assert.Equal(ChannelRole.Case, ch.Role);
        Assert.Equal(Case3, ch.DisplayName);
        Assert.Equal("Radyatör Fanları", state.Channels.Single(c => c.Id == Cpu).DisplayName);
    }

    [Fact]
    public void Tick_MissingRadiatorCurve_UsesDengeliFallback()
    {
        _settings.ActiveProfile = BuiltInProfiles.Quiet; // Sessiz 75 °C → 40
        Active.Curves.Remove(Cpu);
        _sensors.Cpu = 75;
        Run(Engine(), 20);

        Assert.Equal(55, _fans.Last[Cpu], 3); // Dengeli 75 °C → 55
    }

    [Fact]
    public void Tick_RegulatorStartsFromHardwarePercent()
    {
        _sensors.Percent[Cpu] = 60;
        _sensors.Cpu = 75; // curve 55
        Engine().Tick(1);

        Assert.Equal(55, _fans.Last[Cpu], 3); // 60 → 55 within one 5%/s step
    }

    [Fact]
    public void Tick_SetFailureOnOneChannel_OthersStillSet()
    {
        _fans.Failing.Add(Cpu);
        Engine().Tick(1);

        Assert.Contains(_fans.Calls, c => c.Id == Cpu);
        Assert.True(_fans.Last.ContainsKey(Pump));
        Assert.True(_fans.Last.ContainsKey(Case1));
    }

    [Fact]
    public void Tick_GaugeSendsColorOnlyOnChange()
    {
        _sensors.Cpu = 70;
        var engine = Engine();

        var state = engine.Tick(1);
        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Equal(LightEffect.TemperatureGauge, _rgb.LastApplied!.Value.Effect);
        Assert.Equal(new Rgb(255, 180, 0), _rgb.LastApplied!.Value.Color);
        Assert.Equal(new Rgb(255, 180, 0), state.LightColor);

        engine.Tick(1);
        Assert.Equal(1, _rgb.ApplyCount);

        _sensors.Cpu = 100; // average jumps well past the hue threshold
        engine.Tick(1);
        Assert.Equal(2, _rgb.ApplyCount);
    }

    [Fact]
    public void Tick_GaugeRespectsMinInterval()
    {
        _sensors.Cpu = 55;
        var engine = Engine();
        engine.Tick(1);

        _sensors.Cpu = 100;
        engine.Tick(0.5);
        Assert.Equal(1, _rgb.ApplyCount);

        engine.Tick(0.5);
        Assert.Equal(2, _rgb.ApplyCount);
    }

    [Fact]
    public void Tick_RgbFailure_DoesNotAffectFans()
    {
        _rgb.Throw = true;
        var state = Engine().Tick(1);

        Assert.Equal(1, _rgb.ApplyCount);
        Assert.True(_fans.Last.ContainsKey(Cpu));
        Assert.True(_fans.Last.ContainsKey(Pump));
        Assert.True(_fans.Last.ContainsKey(Case1));
        Assert.False(state.RgbAvailable);
    }

    [Fact]
    public void Tick_StaticLight_NotSentByTick()
    {
        Active.Light = new LightSettings(LightEffect.Static, new Rgb(10, 20, 30), 5);
        var state = Run(Engine(), 3);

        Assert.Equal(0, _rgb.ApplyCount);
        Assert.Equal(new Rgb(10, 20, 30), state.LightColor);
        Assert.True(state.RgbAvailable);
        Assert.Equal(BuiltInProfiles.Balanced, state.ActiveProfile);
    }

    [Fact]
    public void StaticLight_FailedApply_RetriedOnLaterTicksUntilSuccess_ThenStops()
    {
        Active.Light = new LightSettings(LightEffect.Static, new Rgb(1, 2, 3), 4);
        var engine = Engine();
        _rgb.Throw = true;
        engine.ApplyActiveProfile();
        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Null(_rgb.LastApplied);

        Run(engine, 3); // under 5 s since the failure: no retry yet
        Assert.Equal(1, _rgb.ApplyCount);

        _rgb.Throw = false;
        Run(engine, 3); // 5 s passed: retry succeeds
        Assert.Equal(2, _rgb.ApplyCount);
        Assert.Equal((LightEffect.Static, new Rgb(1, 2, 3), 4), _rgb.LastApplied);

        Run(engine, 20); // applied once successfully: no more sends
        Assert.Equal(2, _rgb.ApplyCount);
    }

    [Fact]
    public void StaticLight_StillFailing_RetriesAtMostOncePerFiveSeconds()
    {
        Active.Light = new LightSettings(LightEffect.Breathing, new Rgb(1, 2, 3), 4);
        var engine = Engine();
        _rgb.Throw = true;
        engine.ApplyActiveProfile();

        Run(engine, 10);

        Assert.InRange(_rgb.ApplyCount, 2, 3);
    }

    [Fact]
    public void ApplyActiveProfile_SetsPowerModeAndLight()
    {
        _settings.ActiveProfile = BuiltInProfiles.Performance;
        Active.Light = new LightSettings(LightEffect.Static, new Rgb(255, 0, 0), 7);

        Engine().ApplyActiveProfile();

        Assert.Equal(new[] { PowerMode.Performance }, _power.Calls);
        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Equal((LightEffect.Static, new Rgb(255, 0, 0), 7), _rgb.LastApplied);
    }

    [Fact]
    public void ApplyActiveProfile_Gauge_ResendsColorImmediately()
    {
        _sensors.Cpu = 70;
        var engine = Engine();
        Run(engine, 2);
        Assert.Equal(1, _rgb.ApplyCount);

        engine.ApplyActiveProfile();

        Assert.Equal(2, _rgb.ApplyCount);
        Assert.Equal(LightEffect.TemperatureGauge, _rgb.LastApplied!.Value.Effect);
    }

    [Fact]
    public void Resume_ReappliesProfileAndLight()
    {
        _sensors.Cpu = 70;
        var engine = Engine();
        Run(engine, 2);
        Assert.Equal(1, _rgb.ApplyCount);

        engine.OnResume();
        Assert.Equal(new[] { PowerMode.Balanced }, _power.Calls);

        engine.Tick(1); // averages cleared: gauge sends on the first tick after resume
        Assert.Equal(2, _rgb.ApplyCount);
    }

    [Fact]
    public void Resume_StaticLight_AppliedOnce()
    {
        Active.Light = new LightSettings(LightEffect.Breathing, new Rgb(0, 255, 0), 3);
        var engine = Engine();
        engine.Tick(1);

        engine.OnResume();

        Assert.Equal(1, _rgb.ApplyCount);
        Assert.Equal((LightEffect.Breathing, new Rgb(0, 255, 0), 3), _rgb.LastApplied);
    }

    [Fact]
    public void Shutdown_ReleasesFansAndRestoresLights()
    {
        var engine = Engine();
        var last = engine.Tick(1);
        int calls = _fans.Calls.Count;

        engine.Shutdown();
        engine.Shutdown();

        Assert.Equal(1, _fans.ReleaseCount);
        Assert.Equal(1, _rgb.RestoreCount);
        Assert.Same(last, engine.Tick(1));
        Assert.Equal(calls, _fans.Calls.Count);
    }

    [Fact]
    public void Tick_RaisesUpdated()
    {
        var engine = Engine();
        EngineState? seen = null;
        engine.Updated += s => seen = s;

        var state = engine.Tick(1);

        Assert.Same(state, seen);
    }
}
