using Kelvin.Core.Engine;
using Kelvin.Core.Localization;
using Kelvin.Core.Fans;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Engine;

public class ControlEngineTests
{
    private const string Cpu = "CPU Fan";
    private const string Pump = "Pump Fan";
    private const string Case1 = "System Fan #1";
    private const string Case2 = "System Fan #2";

    /// <summary>The probe starts on tick 1 (all to 100) and reads 6 s of RPM on ticks 2–7; tick 7 applies the decision.</summary>
    private const int ProbeTicks = SafetyLimits.ProbeSeconds + 1;

    private readonly FakeFans _fans = new(Cpu, Pump, Case1, Case2);
    private readonly FakeSensors _sensors;
    private readonly FakeRgb _rgb = new();
    private readonly FakePower _power = new();
    private readonly AppSettings _settings = AppSettings.CreateDefault();
    private bool _settingsBroken;

    public ControlEngineTests()
    {
        _sensors = new FakeSensors(_fans) { Cpu = 60, Gpu = 50 };
    }

    // Hardware as measured on 12.12: pump ~3850 at 100% (~2000 at 30%), radiator fans ~1945 at 100%.
    private static double PumpRpm(double percent) => 2000 + 1850 * Math.Clamp((percent - 30) / 70, 0, 1);
    private static double RadiatorRpm(double percent) => 19.45 * percent;
    private static double CaseRpm(double percent) => 12 * percent;

    /// <summary>Today's real machine: pump on "CPU Fan", radiator fans on "Pump Fan".</summary>
    private void TodaysWiring() => _sensors.RpmFor = (id, p) => id switch
    {
        Cpu => PumpRpm(p),
        Pump => RadiatorRpm(p),
        Case1 => CaseRpm(p),
        _ => 0,
    };

    private void CorrectWiring() => _sensors.RpmFor = (id, p) => id switch
    {
        Cpu => RadiatorRpm(p),
        Pump => PumpRpm(p),
        Case1 => CaseRpm(p),
        _ => 0,
    };

    /// <summary>The roles a migrated 1.0 settings file carries.</summary>
    private void LegacySaved() => _settings.ChannelAssignments = new()
    {
        [Cpu] = ChannelRole.Radiator,
        [Pump] = ChannelRole.Pump,
        [Case1] = ChannelRole.Case,
        [Case2] = ChannelRole.Case,
    };

    private ControlEngine Engine() => new(_sensors, _fans, _rgb, _power,
        () => _settingsBroken ? throw new InvalidOperationException("bad settings") : _settings);

    private static EngineState Run(ControlEngine engine, int ticks)
    {
        EngineState state = null!;
        for (int i = 0; i < ticks; i++) state = engine.Tick(1);
        return state;
    }

    private List<(string Id, double Percent)> CallsOfTick(ControlEngine engine, out EngineState state)
    {
        int before = _fans.Calls.Count;
        state = engine.Tick(1);
        return _fans.Calls.Skip(before).ToList();
    }

    private static ChannelState Channel(EngineState state, string id) => state.Channels.Single(c => c.Id == id);

    // 1
    [Fact]
    public void Engine_FirstTicks_ProbeAllChannelsAtFullSpeed()
    {
        LegacySaved();
        CorrectWiring();
        _sensors.Cpu = 40; // the curves would want far less than 100
        var engine = Engine();

        for (int tick = 1; tick < ProbeTicks; tick++)
        {
            var calls = CallsOfTick(engine, out var state);
            Assert.Equal(_fans.Channels.Order(), calls.Select(c => c.Id).Order());
            Assert.All(calls, c => Assert.Equal(100, c.Percent));
            Assert.True(state.Wiring.Probing, $"tick {tick}");
        }

        var done = engine.Tick(1);
        Assert.False(done.Wiring.Probing);
        Assert.Equal(WiringStatus.Match, done.Wiring.Status);
        Assert.Equal(ProbeClass.PumpLike, done.Wiring.Probe[Pump]);
        Assert.Equal(ProbeClass.Fan, done.Wiring.Probe[Cpu]);
        Assert.Equal(ProbeClass.Empty, done.Wiring.Probe[Case2]);
    }

    // 2
    [Fact]
    public void Engine_TodaysMiswiring_RaisesCableWarningAndProtectsPump()
    {
        LegacySaved();
        TodaysWiring();
        _sensors.Cpu = 60;
        var engine = Engine();

        var state = Run(engine, ProbeTicks - 1);
        Assert.Equal(100, _fans.Last[Pump]); // the probe ran it at full speed

        state = engine.Tick(1); // the probe completes and its decision applies
        Assert.True(state.Wiring.CableWarning);
        Assert.Equal(WiringStatus.Mismatch, state.Wiring.Status);
        Assert.True(state.Wiring.CanConfirm);
        Assert.Equal(ChannelRole.Pump, state.Wiring.Effective[Cpu]);
        Assert.Equal(ChannelRole.Radiator, state.Wiring.Effective[Pump]);
        Assert.Equal(ChannelRole.Radiator, _settings.ChannelAssignments![Cpu]); // saved stays until confirmed

        state = Run(engine, 60);

        Assert.True(state.Wiring.CableWarning);
        Assert.All(_fans.Calls.Where(c => c.Id == Cpu), c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"CPU Fan at {c.Percent}"));
        // R8: "Pump Fan" is still saved as Pump, so it keeps the pump floor until "Doğru, kaydet".
        Assert.Equal(ChannelRole.Pump, Channel(state, Pump).Role);
        Assert.All(_fans.Calls.Where(c => c.Id == Pump), c => Assert.Equal(100, c.Percent));

        // After confirming, the radiator fans on "Pump Fan" leave the floor and fall at 2 %/s to their curve.
        engine.ConfirmWiring();
        int from = _fans.Calls.Count;
        state = Run(engine, 60);
        Assert.False(state.Wiring.CableWarning);
        Assert.Equal(ChannelRole.Radiator, Channel(state, Pump).Role);
        Assert.All(_fans.Calls.Where(c => c.Id == Cpu), c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"CPU Fan at {c.Percent}"));

        var pumpHeader = _fans.Calls.Skip(from).Where(c => c.Id == Pump).Select(c => c.Percent).ToList();
        Assert.Equal(98, pumpHeader[0], 3);
        double previous = 100;
        foreach (var percent in pumpHeader)
        {
            Assert.True(previous - percent <= 2 + 1e-9, $"fell {previous - percent} in one second");
            previous = percent;
        }
        // Dengeli radiator curve at 60 °C: 25 + 10 * 10/15
        Assert.Equal(25 + 10 * (10 / 15.0), pumpHeader[^1], 3);
    }

    // 3
    [Fact]
    public void Engine_ConfirmWiring_SavesAndClearsWarning()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;
        Run(engine, ProbeTicks);

        engine.ConfirmWiring();

        Assert.Equal(1, changed);
        Assert.Equal(new Dictionary<string, ChannelRole>
        {
            [Cpu] = ChannelRole.Pump,
            [Pump] = ChannelRole.Radiator,
            [Case1] = ChannelRole.Case,
            [Case2] = ChannelRole.Empty,
        }, _settings.ChannelAssignments);

        var state = Run(engine, 40);
        Assert.False(state.Wiring.CableWarning);
        Assert.Equal(WiringStatus.Match, state.Wiring.Status);
        Assert.False(state.Wiring.CanConfirm);
        Assert.False(state.Wiring.Probing);
        Assert.Equal(ChannelRole.Pump, Channel(state, Cpu).Role);
        Assert.Equal(100, _fans.Last[Cpu]);
    }

    [Fact]
    public void Engine_ConfirmWiring_WithoutProposal_DoesNothing()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;
        Run(engine, ProbeTicks); // Match: nothing to confirm

        engine.ConfirmWiring();

        Assert.Equal(0, changed);
    }

    // 4
    [Fact]
    public void Engine_TrySetRole_PumpLikeToCase_Rejected()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;
        Run(engine, ProbeTicks);

        Assert.False(engine.TrySetRole(Cpu, ChannelRole.Case));
        Assert.False(engine.TrySetRole(Cpu, ChannelRole.Radiator));
        Assert.False(engine.TrySetRole(Cpu, ChannelRole.Empty));

        Assert.Equal(0, changed);
        Assert.Equal(ChannelRole.Radiator, _settings.ChannelAssignments![Cpu]);
        var state = engine.Tick(1);
        Assert.Equal(ChannelRole.Pump, state.Wiring.Effective[Cpu]);
        Assert.Equal(100, _fans.Last[Cpu]);
    }

    [Fact]
    public void Engine_TrySetRole_ValidManualFix_SavesAndClearsWarningWhenMatch()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;
        Run(engine, ProbeTicks);

        Assert.True(engine.TrySetRole(Cpu, ChannelRole.Pump));
        Assert.True(engine.Tick(1).Wiring.CableWarning); // "Pump Fan" is still saved as Pump but carries fans

        Assert.True(engine.TrySetRole(Pump, ChannelRole.Radiator));
        var state = engine.Tick(1);

        Assert.Equal(2, changed);
        Assert.False(state.Wiring.CableWarning);
        Assert.Equal(WiringStatus.Match, state.Wiring.Status);
        Assert.Equal(ChannelRole.Pump, _settings.ChannelAssignments![Cpu]);
        Assert.Equal(ChannelRole.Radiator, _settings.ChannelAssignments[Pump]);
    }

    [Fact]
    public void Engine_TrySetRole_UnknownChannel_Rejected()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks);

        Assert.False(engine.TrySetRole("System Fan #9", ChannelRole.Case));
        Assert.False(_settings.ChannelAssignments!.ContainsKey("System Fan #9"));
    }

    // 5
    [Fact]
    public void Engine_ProbeFailed_AllFullAndRetriesAfter30s()
    {
        LegacySaved();
        _sensors.RpmFor = (_, _) => null; // no tachometer reading at all
        _sensors.Cpu = 40;
        var engine = Engine();

        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.ProbeFailed, state.Wiring.Status);
        Assert.False(state.Wiring.Probing);
        Assert.False(state.Wiring.CableWarning);
        Assert.Equal("Fan girişleri ölçülemedi — fanlar %100.", state.Wiring.Message.Render(Lang.Tr));

        for (int second = 1; second < SafetyLimits.ProbeRetrySeconds; second++)
        {
            var calls = CallsOfTick(engine, out state);
            Assert.False(state.Wiring.Probing, $"retried after {second} s");
            Assert.NotEmpty(calls);
            Assert.All(calls, c => Assert.Equal(100, c.Percent));
        }

        state = engine.Tick(1);
        Assert.True(state.Wiring.Probing);

        CorrectWiring(); // the tachometers come back: the retry succeeds
        state = Run(engine, SafetyLimits.ProbeSeconds);
        Assert.False(state.Wiring.Probing);
        Assert.Equal(WiringStatus.Match, state.Wiring.Status);
    }

    // 6
    [Fact]
    public void Engine_RuntimeSuspect_FullThenReprobe()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);
        Assert.True(_fans.Last[Case1] < 100);

        // A pump-like RPM shows up on a case header.
        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Case1 ? 3850 : correct(id, p);
        var state = engine.Tick(1);

        Assert.Equal(100, _fans.Last[Case1]);
        Assert.True(state.Wiring.Probing);
        Assert.True(state.Wiring.CableWarning); // KABLO at once, not only after the re-probe
        Assert.Equal("System Fan #1 girişinde pompa var gibi görünüyor.", state.Wiring.Message.Render(Lang.Tr));
        Assert.False(state.Wiring.CanConfirm);

        _sensors.RpmFor = correct; // it was a glitch: the re-probe matches again
        state = Run(engine, SafetyLimits.ProbeSeconds);
        Assert.False(state.Wiring.Probing);
        Assert.Equal(WiringStatus.Match, state.Wiring.Status);
        Assert.False(state.Wiring.CableWarning);

        Run(engine, 3);
        _sensors.RpmFor = (id, p) => id == Case2 ? 3850 : correct(id, p);
        // The re-probe started 9 s ago: a second suspect holds its channel at 100 but does not re-probe yet.
        for (int sinceReprobe = 9 + 1; sinceReprobe < SafetyLimits.ReprobeMinIntervalSeconds; sinceReprobe++)
        {
            state = engine.Tick(1);
            Assert.False(state.Wiring.Probing, $"re-probed {sinceReprobe} s after the last one");
            Assert.Equal(100, _fans.Last[Case2]);
            Assert.True(state.Wiring.CableWarning);
        }

        state = engine.Tick(1);
        Assert.True(state.Wiring.Probing);
    }

    [Fact]
    public void Engine_PumpMissing_SavedPumpFullAndNoReprobeLoop()
    {
        LegacySaved();
        _sensors.RpmFor = (id, p) => id is Cpu or Pump ? RadiatorRpm(p) : CaseRpm(p); // no pump tachometer anywhere
        _settings.PumpPercent = 80; // the saved pump header still runs at 100
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;

        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.PumpMissing, state.Wiring.Status);
        Assert.True(state.Wiring.CableWarning);
        Assert.False(state.Wiring.CanConfirm);
        Assert.Equal("Pompa bulunamadı — pompa kablosunu kontrol et.", state.Wiring.Message.Render(Lang.Tr));

        engine.ConfirmWiring(); // no proposal to confirm
        Assert.Equal(0, changed);

        // The saved pump header reads like a fan at ≥80%; the probe already said so, so no re-probe loop.
        for (int i = 0; i < 90; i++)
        {
            state = engine.Tick(1);
            Assert.False(state.Wiring.Probing, $"re-probed at {i} s");
            Assert.True(state.Wiring.CableWarning);
            Assert.Equal(100, _fans.Last[Pump]);
        }
    }

    [Fact]
    public void Engine_FanOnPumpHeader_RaisesCableWarningAtOnceAndReprobes()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Pump ? RadiatorRpm(p) : correct(id, p); // fans on the pump header

        EngineState state;
        for (int second = 1; second < SafetyLimits.PumpFanSuspectSeconds; second++)
        {
            state = engine.Tick(1);
            Assert.False(state.Wiring.CableWarning, $"warned after {second} s");
        }

        state = engine.Tick(1);
        Assert.True(state.Wiring.CableWarning);
        Assert.Equal(WiringStatus.Mismatch, state.Wiring.Status);
        Assert.Equal("Pompa girişinde fan var gibi görünüyor.", state.Wiring.Message.Render(Lang.Tr));
        Assert.True(state.Wiring.Probing);
        Assert.Equal(100, _fans.Last[Pump]);

        state = Run(engine, SafetyLimits.ProbeSeconds); // the re-probe finds no pump anywhere
        Assert.False(state.Wiring.Probing);
        Assert.Equal(WiringStatus.PumpMissing, state.Wiring.Status);
        Assert.True(state.Wiring.CableWarning);
    }

    [Fact]
    public void Engine_ManualPumpOnFanHeader_HeldAtPumpMinAndWarningStays()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        Assert.Equal(WiringStatus.Mismatch, Run(engine, ProbeTicks).Wiring.Status);

        Assert.True(engine.TrySetRole(Pump, ChannelRole.Pump)); // allowed: the probe saw fans there
        int from = _fans.Calls.Count;

        for (int i = 0; i < 60; i++)
        {
            var state = engine.Tick(1);
            Assert.True(state.Wiring.CableWarning);
            Assert.False(state.Wiring.Probing, $"re-probed at {i} s");
            Assert.Equal(ChannelRole.Pump, Channel(state, Pump).Role);
        }
        var pumpHeader = _fans.Calls.Skip(from).Where(c => c.Id == Pump).ToList();
        Assert.Equal(60, pumpHeader.Count);
        Assert.All(pumpHeader, c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"manual pump at {c.Percent}"));
        Assert.All(_fans.Calls.Where(c => c.Id == Cpu), c => Assert.True(c.Percent >= SafetyLimits.PumpMin));
    }

    [Fact]
    public void Engine_Restart_SavedPumpOnFanHeader_StaysAtPumpMin()
    {
        LegacySaved();
        CorrectWiring();
        var first = Engine();
        Run(first, ProbeTicks);
        Assert.True(first.TrySetRole(Cpu, ChannelRole.Pump)); // the probe saw fans there: allowed, saved
        first.Shutdown();

        // Kelvin starts again with that saved assignment; "Pump Fan" probes PumpLike, "CPU Fan" probes Fan.
        var engine = Engine();
        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.Mismatch, state.Wiring.Status);
        int from = _fans.Calls.Count;

        for (int i = 0; i < 60; i++)
        {
            state = engine.Tick(1);
            Assert.True(state.Wiring.CableWarning);
            Assert.Equal(ChannelRole.Pump, Channel(state, Cpu).Role);
        }
        var saved = _fans.Calls.Skip(from).Where(c => c.Id == Cpu).ToList();
        Assert.Equal(60, saved.Count);
        Assert.All(saved, c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"saved pump at {c.Percent}"));
    }

    [Fact]
    public void Engine_ReprobeWithPumpRpmDropout_KeepsPumpProtected()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);

        var todays = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Case1 ? 3850 : todays(id, p);
        Assert.True(engine.Tick(1).Wiring.Probing); // a runtime suspect starts a re-probe

        _sensors.RpmFor = (id, p) => id == Cpu ? null : todays(id, p); // the pump's tachometer drops out
        var state = Run(engine, SafetyLimits.ProbeSeconds);
        Assert.False(state.Wiring.Probing);
        Assert.Equal(ProbeClass.PumpLike, state.Wiring.Probe[Cpu]);
        Assert.Equal(ChannelRole.Pump, state.Wiring.Effective[Cpu]);
        Assert.True(state.Wiring.CableWarning);

        Run(engine, 60);
        Assert.All(_fans.Calls.Where(c => c.Id == Cpu), c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"pump at {c.Percent}"));
    }

    // 7 (Review Focus 4)
    [Fact]
    public void Engine_ReprobeMatchingSaved_ClearsCableWarning()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        var state = Run(engine, ProbeTicks + 40);
        Assert.True(state.Wiring.CableWarning);

        CorrectWiring(); // the user fixes the cables while Kelvin runs

        for (int i = 0; i < 30; i++) state = engine.Tick(1);

        Assert.False(state.Wiring.Probing);
        Assert.False(state.Wiring.CableWarning);
        Assert.Equal(WiringStatus.Match, state.Wiring.Status);
        Assert.Equal(ChannelRole.Pump, state.Wiring.Effective[Pump]);
        Assert.Equal(ChannelRole.Radiator, state.Wiring.Effective[Cpu]);
        Assert.Equal(ChannelRole.Radiator, _settings.ChannelAssignments![Cpu]); // nothing was saved
        Assert.Equal(ProbeClass.PumpLike, state.Wiring.Probe[Pump]);
    }

    // 8 (Review Focus 5)
    [Fact]
    public void Engine_EmergencyDuringProbe_StaysFullAndProbeCompletes()
    {
        LegacySaved();
        TodaysWiring();
        _sensors.Cpu = 96;
        var engine = Engine();

        EngineState state = null!;
        for (int tick = 1; tick <= ProbeTicks; tick++)
        {
            var calls = CallsOfTick(engine, out state);
            Assert.All(calls, c => Assert.Equal(100, c.Percent));
        }

        Assert.True(state.Safety.Emergency);
        Assert.False(state.Wiring.Probing);
        Assert.Equal(WiringStatus.Mismatch, state.Wiring.Status);
        Assert.Equal(ProbeClass.PumpLike, state.Wiring.Probe[Cpu]);
        Assert.Equal(ProbeClass.Fan, state.Wiring.Probe[Pump]);

        var after = CallsOfTick(engine, out state);
        Assert.True(state.Safety.Emergency);
        Assert.All(after, c => Assert.Equal(100, c.Percent));
    }

    [Fact]
    public void Engine_FailSafeTickDuringProbe_NotFedAndProbeCompletes()
    {
        LegacySaved();
        TodaysWiring();
        var engine = Engine();
        Run(engine, 3);

        _settingsBroken = true;
        var calls = CallsOfTick(engine, out var failed);
        Assert.All(calls, c => Assert.Equal(100, c.Percent));
        Assert.True(failed.Wiring.Probing);
        _settingsBroken = false;

        // The fail-safe tick did not count: the probe still needs its full 6 s of readings.
        var state = Run(engine, ProbeTicks - 3 - 1);
        Assert.True(state.Wiring.Probing);
        Assert.All(_fans.Channels, id => Assert.Equal(100, _fans.Last[id]));

        state = engine.Tick(1);
        Assert.False(state.Wiring.Probing);
        Assert.Equal(WiringStatus.Mismatch, state.Wiring.Status);
        Assert.Equal(ProbeClass.PumpLike, state.Wiring.Probe[Cpu]);
        Assert.Equal(ProbeClass.Fan, state.Wiring.Probe[Pump]);
    }

    // 9
    [Fact]
    public void Engine_PumpStopped_AllFull()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);
        Assert.True(_fans.Last[Cpu] < 100);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Pump ? 0 : correct(id, p);

        EngineState state;
        for (int second = 1; second < SafetyLimits.PumpStoppedSeconds; second++)
        {
            state = engine.Tick(1);
            Assert.False(state.PumpStopped, $"stopped after {second} s");
        }

        var calls = CallsOfTick(engine, out state);
        Assert.True(state.PumpStopped);
        Assert.Equal(_fans.Channels.Order(), calls.Select(c => c.Id).Order());
        Assert.All(calls, c => Assert.Equal(100, c.Percent));

        _sensors.RpmFor = correct; // the pump runs again: the warning clears on its own
        state = engine.Tick(1);
        Assert.False(state.PumpStopped);
    }

    [Fact]
    public void Engine_RoleChange_ResetsWiringMonitor()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Pump ? 0 : correct(id, p);
        Run(engine, SafetyLimits.PumpStoppedSeconds - 1);

        // A manual assignment re-decides the roles: the runtime counters start over.
        Assert.True(engine.TrySetRole(Case1, ChannelRole.Case));
        Assert.False(engine.Tick(1).PumpStopped);
        Assert.True(Run(engine, SafetyLimits.PumpStoppedSeconds - 1).PumpStopped);
    }

    [Fact]
    public void Engine_PumpMovedOffEmptySavedPumpHeader_NoPumpStopped()
    {
        LegacySaved();
        // The pump moved to "CPU Fan"; "Pump Fan" (saved Pump) is now empty.
        _sensors.RpmFor = (id, p) => id switch { Cpu => PumpRpm(p), Case1 => CaseRpm(p), _ => 0 };
        var engine = Engine();
        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.Mismatch, state.Wiring.Status);
        Assert.Equal(ProbeClass.Empty, state.Wiring.Probe[Pump]);

        for (int i = 0; i < 2 * SafetyLimits.PumpStoppedSeconds + 5; i++)
        {
            state = engine.Tick(1);
            Assert.False(state.PumpStopped, $"POMPA DURDU after {i + 1} s");
        }
        Assert.True(_fans.Last[Case1] < 100, "no all-100");
        Assert.True(state.Wiring.CableWarning);
        Assert.All(_fans.Calls.Where(c => c.Id == Cpu), c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"pump at {c.Percent}"));
        Assert.All(_fans.Calls.Where(c => c.Id == Pump), c => Assert.True(c.Percent >= SafetyLimits.PumpMin)); // R8 floor kept
    }

    [Fact]
    public void Engine_PumpMissing_SavedPumpHeaderAtZero_StillRaisesPumpStopped()
    {
        LegacySaved();
        _sensors.RpmFor = (id, p) => id switch { Cpu => RadiatorRpm(p), Case1 => CaseRpm(p), _ => 0 }; // no pump anywhere
        var engine = Engine();
        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.PumpMissing, state.Wiring.Status);

        for (int second = 1; second < SafetyLimits.PumpStoppedSeconds; second++)
            Assert.False(engine.Tick(1).PumpStopped);

        var calls = CallsOfTick(engine, out state);
        Assert.True(state.PumpStopped);
        Assert.All(calls, c => Assert.Equal(100, c.Percent));
    }

    // 10
    [Fact]
    public void Engine_CaseChannelsFollowCaseCurveOfActiveFanMode()
    {
        LegacySaved();
        CorrectWiring();
        _sensors.Cpu = 60;
        _sensors.Gpu = 75;
        var engine = Engine();
        var state = Run(engine, ProbeTicks + 60);

        // Dengeli: case curve at max(60, 75) = 75 → 60; radiator at 60 → 31.67.
        Assert.Equal(60, _fans.Last[Case1], 3);
        Assert.Equal(60, Channel(state, Case1).TargetPercent, 3);
        Assert.Equal(25 + 10 * (10 / 15.0), _fans.Last[Cpu], 3);
        Assert.Equal(100, _fans.Last[Pump]);

        _settings.FanMode = FanMode.Performance;
        state = Run(engine, 20);

        // Performans: case curve at 75 → 87.5; radiator at 60 → 50.
        Assert.Equal(87.5, _fans.Last[Case1], 3);
        Assert.Equal(50, _fans.Last[Cpu], 3);
        Assert.Equal(FanMode.Performance, state.FanMode);
    }

    [Fact]
    public void Engine_CaseCpuOnly_IgnoresGpu()
    {
        LegacySaved();
        CorrectWiring();
        _settings.CaseFanSource = CaseFanSource.CpuOnly;
        _sensors.Cpu = 60;
        _sensors.Gpu = 75;
        Run(Engine(), ProbeTicks + 60);

        Assert.Equal(30 + 10 * (10 / 15.0), _fans.Last[Case1], 3); // Dengeli case curve at 60
    }

    [Fact]
    public void Engine_EditedCurveOfActiveMode_IsUsed()
    {
        LegacySaved();
        CorrectWiring();
        _settings.FanModes[FanMode.Balanced].Radiator = new FanCurve([new CurvePoint(40, 45), new CurvePoint(80, 45)]);
        _sensors.Cpu = 60;
        Run(Engine(), ProbeTicks + 60);

        Assert.Equal(45, _fans.Last[Cpu], 3);
    }

    // 11
    [Fact]
    public void Engine_ResponseSetting_ChangesEmaLive()
    {
        LegacySaved();
        CorrectWiring();
        _sensors.Cpu = 60;
        var engine = Engine();
        Assert.Equal(60, Run(engine, ProbeTicks).CpuFanC!.Value, 6);

        _sensors.Cpu = 70;
        _settings.Response = ResponseSpeed.Fast;
        double expected = 60 + (1 - Math.Exp(-1 / 6.0)) * 10;
        Assert.Equal(expected, engine.Tick(1).CpuFanC!.Value, 6);

        _settings.Response = ResponseSpeed.Calm;
        expected += (1 - Math.Exp(-1 / 30.0)) * (70 - expected);
        Assert.Equal(expected, engine.Tick(1).CpuFanC!.Value, 6);

        // The tick's real length is used, not a fixed second...
        expected += (1 - Math.Exp(-1.5 / 30.0)) * (70 - expected);
        Assert.Equal(expected, engine.Tick(1.5).CpuFanC!.Value, 6);

        // ...up to SafetyLimits.MaxTickSeconds: a longer gap counts as 1.5 s.
        expected += (1 - Math.Exp(-SafetyLimits.MaxTickSeconds / 30.0)) * (70 - expected);
        Assert.Equal(expected, engine.Tick(300).CpuFanC!.Value, 6);
    }

    // 12 (P4)
    [Fact]
    public void Engine_EmptyRoleWithRpm_ManagedAsCase()
    {
        LegacySaved();
        _settings.ChannelAssignments![Case2] = ChannelRole.Empty;
        CorrectWiring();
        _sensors.Cpu = 60;
        _sensors.Gpu = 50;
        var engine = Engine();
        var state = Run(engine, ProbeTicks);
        Assert.Equal(WiringStatus.Match, state.Wiring.Status);

        int from = _fans.Calls.Count;
        state = Run(engine, 5);
        Assert.DoesNotContain(_fans.Calls.Skip(from), c => c.Id == Case2);
        Assert.False(Channel(state, Case2).Managed);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Case2 ? CaseRpm(p) : correct(id, p); // a fan is plugged in
        state = Run(engine, 60);

        Assert.True(Channel(state, Case2).Managed);
        Assert.Equal(ChannelRole.Case, Channel(state, Case2).Role);
        Assert.Equal(_fans.Last[Case1], _fans.Last[Case2], 3);
        Assert.Equal(ChannelRole.Empty, _settings.ChannelAssignments[Case2]);
    }

    [Fact]
    public void Engine_ChannelMissingFromSaved_GetsDefaultRole()
    {
        _settings.ChannelAssignments = new() { [Cpu] = ChannelRole.Radiator, [Pump] = ChannelRole.Pump };
        CorrectWiring();
        _sensors.Cpu = 60;
        _sensors.Gpu = 50;
        var engine = Engine();
        var state = Run(engine, ProbeTicks + 60);

        Assert.Equal(WiringStatus.Match, state.Wiring.Status);
        Assert.Equal(ChannelRole.Case, state.Wiring.Effective[Case1]);
        Assert.Equal(ChannelRole.Empty, state.Wiring.Effective[Case2]);
        Assert.True(Channel(state, Case1).Managed);
        Assert.Equal(30 + 10 * (10 / 15.0), _fans.Last[Case1], 3); // Dengeli case curve at 60
    }

    [Fact]
    public void Engine_FirstRun_AppliesDefaultsAndAsksForConfirmation()
    {
        _settings.ChannelAssignments = null;
        TodaysWiring();
        var engine = Engine();
        int changed = 0;
        engine.SettingsChanged += () => changed++;

        var state = Run(engine, ProbeTicks);

        Assert.Equal(WiringStatus.FirstRun, state.Wiring.Status);
        Assert.False(state.Wiring.CableWarning);
        Assert.True(state.Wiring.CanConfirm);
        Assert.Equal(ChannelRole.Pump, state.Wiring.Effective[Cpu]);
        Assert.Equal(ChannelRole.Radiator, state.Wiring.Effective[Pump]);
        Assert.Null(_settings.ChannelAssignments);

        engine.ConfirmWiring();
        Assert.Equal(1, changed);
        Assert.Equal(ChannelRole.Pump, _settings.ChannelAssignments![Cpu]);
        Assert.Equal(WiringStatus.Match, engine.Tick(1).Wiring.Status);
    }

    // The invariant: a pump-protected channel gets ≥ PumpMin every tick, in every mode and every fail-safe path.
    [Theory]
    [InlineData(FanMode.Quiet, true)]
    [InlineData(FanMode.Balanced, true)]
    [InlineData(FanMode.Performance, true)]
    [InlineData(FanMode.Quiet, false)]
    [InlineData(FanMode.Balanced, false)]
    [InlineData(FanMode.Performance, false)]
    public void Engine_PumpProtected_NeverBelowPumpMin(FanMode mode, bool miswired)
    {
        LegacySaved();
        if (miswired) TodaysWiring(); else CorrectWiring();
        string pumpHeader = miswired ? Cpu : Pump;
        _settings.FanMode = mode;
        _settings.PumpPercent = 50; // below the floor
        _sensors.Cpu = 30; // every curve at its minimum
        var engine = Engine();

        Run(engine, ProbeTicks + 40);
        _sensors.Cpu = 96;
        Run(engine, 10); // emergency
        _sensors.Cpu = 30;
        Run(engine, 40);
        _settingsBroken = true;
        Run(engine, 2); // fail-safe
        _settingsBroken = false;
        Run(engine, 40);
        _sensors.Cpu = null;
        Run(engine, 5); // CPU lost
        _sensors.Cpu = 30;
        Run(engine, 40);
        engine.OnResume();
        Run(engine, 20);

        var pumpCalls = _fans.Calls.Where(c => c.Id == pumpHeader).ToList();
        Assert.True(pumpCalls.Count > 150);
        Assert.All(pumpCalls, c => Assert.True(c.Percent >= SafetyLimits.PumpMin, $"pump at {c.Percent}"));
        Assert.Equal(SafetyLimits.PumpMin, pumpCalls[^1].Percent);
    }

    // 13: the kept 1.0 safety rules.
    [Fact]
    public void Engine_CpuLost_AllChannels100()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 20);
        Assert.True(_fans.Last[Cpu] < 100);

        _sensors.Cpu = null;
        Run(engine, SafetyLimits.LostTicks - 1);
        Assert.True(_fans.Last[Cpu] < 100, "a brief gap holds the current speed");

        var calls = CallsOfTick(engine, out var state);
        Assert.True(state.Safety.CpuLost);
        Assert.Equal(4, calls.Count);
        Assert.All(calls, c => Assert.Equal(100, c.Percent));
    }

    [Fact]
    public void Engine_TickException_AllChannels100_ThenRampsDown()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);
        Assert.True(_fans.Last[Cpu] < 90);

        _settingsBroken = true;
        engine.Tick(1);
        Assert.All(_fans.Channels, id => Assert.Equal(100, _fans.Last[id]));

        _settingsBroken = false;
        engine.Tick(1);
        Assert.Equal(98, _fans.Last[Cpu], 3); // down at 2 %/s, no jump back to the curve
    }

    [Fact]
    public void Engine_NaNTarget_Channel100()
    {
        LegacySaved();
        CorrectWiring();
        _settings.FanModes[FanMode.Balanced].Radiator = new FanCurve([new CurvePoint(50, double.NaN)]);
        var engine = Engine();
        Run(engine, ProbeTicks + 10);

        Assert.Equal(100, _fans.Last[Cpu]);
        Assert.True(_fans.Last[Case1] < 100);
    }

    [Fact]
    public void Engine_SensorReadThrows_TreatedAsLost()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 20);

        _sensors.Throw = true;
        var state = Run(engine, SafetyLimits.LostTicks);

        Assert.True(state.Safety.CpuLost);
        Assert.Null(state.CpuFanC);
        Assert.All(new[] { Cpu, Pump, Case1 }, id => Assert.Equal(100, _fans.Last[id]));
    }

    [Fact]
    public void Engine_SetFailureOnOneChannel_OthersStillSet()
    {
        LegacySaved();
        CorrectWiring();
        _fans.Failing.Add(Cpu);
        Engine().Tick(1);

        Assert.Contains(_fans.Calls, c => c.Id == Cpu);
        Assert.Equal(100, _fans.Last[Pump]);
        Assert.Equal(100, _fans.Last[Case1]);
    }

    [Fact]
    public void ApplySettings_SetsPowerMode()
    {
        _settings.PowerMode = PowerMode.Performance;

        Engine().ApplySettings();

        Assert.Equal(new[] { PowerMode.Performance }, _power.Calls);
    }

    [Fact]
    public void Resume_DoesNotReprobe()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 40);
        double before = _fans.Last[Cpu];

        engine.OnResume();
        var state = engine.Tick(1);

        Assert.False(state.Wiring.Probing);
        Assert.True(_fans.Last[Cpu] < 100);
        Assert.Equal(before, _fans.Last[Cpu], 3);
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

    // Sleep or a stalled sensor read: the first tick after it can carry hundreds of seconds.
    [Fact]
    public void Tick_LongGap_PumpAtZeroForOneSample_NotPumpStopped()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Run(engine, ProbeTicks + 10);

        var correct = _sensors.RpmFor!;
        _sensors.RpmFor = (id, p) => id == Pump ? 0 : correct(id, p); // the pump is still spinning up after wake
        var state = engine.Tick(300);

        Assert.False(state.PumpStopped);
        Assert.False(state.Safety.Emergency);
    }

    [Fact]
    public void Tick_LongGap_ProbeNotFinishedBySingleSample()
    {
        LegacySaved();
        CorrectWiring();
        var engine = Engine();
        Assert.True(engine.Tick(1).Wiring.Probing); // tick 1 starts the probe

        var state = engine.Tick(300);

        Assert.True(state.Wiring.Probing);
        Assert.True(state.Wiring.Probe.Count == 0, "the probe classified from one sample");
    }
}
