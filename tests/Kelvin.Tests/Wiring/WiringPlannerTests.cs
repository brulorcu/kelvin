using Kelvin.Core.Settings;
using Kelvin.Core.Localization;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Wiring;

public class WiringPlannerTests
{
    private const string CpuFan = "CPU Fan";
    private const string PumpFan = "Pump Fan";

    private static string Sys(int i) => $"System Fan #{i}";

    private static IEnumerable<string> AllIds()
    {
        yield return CpuFan;
        yield return PumpFan;
        for (var i = 1; i <= 6; i++) yield return Sys(i);
    }

    private static Dictionary<string, ChannelRole> LegacySaved() =>
        AllIds().ToDictionary(id => id, ChannelRoles.LegacyRoleOf);

    /// <summary>Probe of the 1.0 wiring as Kelvin expects it: the pump really is on "Pump Fan".</summary>
    private static Dictionary<string, ProbeClass> CorrectProbe()
    {
        var probe = new Dictionary<string, ProbeClass>
        {
            [CpuFan] = ProbeClass.Fan,
            [PumpFan] = ProbeClass.PumpLike,
            [Sys(1)] = ProbeClass.Fan,
        };
        for (var i = 2; i <= 6; i++) probe[Sys(i)] = ProbeClass.Empty;
        return probe;
    }

    /// <summary>The user's real 12.12 measurement: pump on "CPU Fan", radiator fans on "Pump Fan".</summary>
    private static Dictionary<string, ProbeClass> TodaysProbe()
    {
        var probe = new Dictionary<string, ProbeClass>
        {
            [CpuFan] = WiringClassifier.Classify(3850),
            [PumpFan] = WiringClassifier.Classify(1945),
            [Sys(1)] = ProbeClass.Fan,
        };
        for (var i = 2; i <= 6; i++) probe[Sys(i)] = ProbeClass.Empty;
        return probe;
    }

    [Fact]
    public void Classify_Thresholds()
    {
        Assert.Equal(ProbeClass.PumpLike, WiringClassifier.Classify(3850));
        Assert.Equal(ProbeClass.PumpLike, WiringClassifier.Classify(2600));
        Assert.Equal(ProbeClass.Fan, WiringClassifier.Classify(2599));
        Assert.Equal(ProbeClass.Fan, WiringClassifier.Classify(1));
        Assert.Equal(ProbeClass.Empty, WiringClassifier.Classify(0));
        Assert.Equal(ProbeClass.Unknown, WiringClassifier.Classify(null));
        Assert.Equal(ProbeClass.Unknown, WiringClassifier.Classify(double.NaN));
        Assert.Equal(ProbeClass.Unknown, WiringClassifier.Classify(double.PositiveInfinity));
    }

    [Fact]
    public void Decide_TodaysMiswiring_IsMismatchWithSwap()
    {
        var decision = WiringPlanner.Decide(TodaysProbe(), LegacySaved());

        Assert.Equal(WiringStatus.Mismatch, decision.Status);
        Assert.Equal(ChannelRole.Pump, decision.Effective[CpuFan]);
        Assert.Equal(ChannelRole.Radiator, decision.Effective[PumpFan]);
        Assert.Equal(ChannelRole.Case, decision.Effective[Sys(1)]);
        for (var i = 2; i <= 6; i++) Assert.Equal(ChannelRole.Empty, decision.Effective[Sys(i)]);
        Assert.True(decision.CanConfirm);
        Assert.Contains("CPU Fan", decision.Message.Render(Lang.Tr));
        Assert.Equal("Kablolar değişmiş görünüyor: pompa artık CPU Fan girişinde.", decision.Message.Render(Lang.Tr));
    }

    [Fact]
    public void Decide_CorrectWiring_Matches()
    {
        var saved = LegacySaved();
        var decision = WiringPlanner.Decide(CorrectProbe(), saved);

        Assert.Equal(WiringStatus.Match, decision.Status);
        Assert.Equal(saved, decision.Effective);
        Assert.False(decision.CanConfirm);
        Assert.Equal("", decision.Message.Render(Lang.Tr));
    }

    [Fact]
    public void Decide_SavedPumpNowUnknown_StillMatches()
    {
        var probe = CorrectProbe();
        probe[CpuFan] = ProbeClass.PumpLike;
        probe[PumpFan] = ProbeClass.Unknown;
        var saved = LegacySaved();
        saved[CpuFan] = ChannelRole.Pump;

        var decision = WiringPlanner.Decide(probe, saved);

        Assert.Equal(WiringStatus.Match, decision.Status);
        Assert.Equal(saved, decision.Effective);
    }

    [Fact]
    public void Decide_NoSaved_FirstRunDefaultAssignment()
    {
        var probe = TodaysProbe();
        var decision = WiringPlanner.Decide(probe, null);

        Assert.Equal(WiringStatus.FirstRun, decision.Status);
        Assert.Equal(WiringPlanner.DefaultAssignment(probe), decision.Effective);
        Assert.Equal(ChannelRole.Pump, decision.Effective[CpuFan]);
        Assert.Equal(ChannelRole.Radiator, decision.Effective[PumpFan]);
        Assert.Equal(ChannelRole.Case, decision.Effective[Sys(1)]);
        for (var i = 2; i <= 6; i++) Assert.Equal(ChannelRole.Empty, decision.Effective[Sys(i)]);
        Assert.True(decision.CanConfirm);
        Assert.Equal("Donanım tanındı. Doğru mu?", decision.Message.Render(Lang.Tr));
    }

    [Fact]
    public void DefaultAssignment_MapsEveryClass()
    {
        var probe = new Dictionary<string, ProbeClass>
        {
            [CpuFan] = ProbeClass.Fan,
            [PumpFan] = ProbeClass.Unknown,
            [Sys(1)] = ProbeClass.PumpLike,
            [Sys(2)] = ProbeClass.Fan,
            [Sys(3)] = ProbeClass.Empty,
            [Sys(4)] = ProbeClass.Unknown,
        };

        var roles = WiringPlanner.DefaultAssignment(probe);

        Assert.Equal(ChannelRole.Radiator, roles[CpuFan]);
        Assert.Equal(ChannelRole.Pump, roles[PumpFan]);
        Assert.Equal(ChannelRole.Pump, roles[Sys(1)]);
        Assert.Equal(ChannelRole.Case, roles[Sys(2)]);
        Assert.Equal(ChannelRole.Empty, roles[Sys(3)]);
        Assert.Equal(ChannelRole.Case, roles[Sys(4)]);
    }

    [Fact]
    public void Decide_NoPumpLike_PumpMissingKeepsSaved()
    {
        var probe = CorrectProbe();
        probe[PumpFan] = ProbeClass.Fan;
        var saved = LegacySaved();

        var decision = WiringPlanner.Decide(probe, saved);

        Assert.Equal(WiringStatus.PumpMissing, decision.Status);
        Assert.Equal(saved, decision.Effective);
        Assert.False(decision.CanConfirm);
        Assert.Equal("Pompa bulunamadı — pompa kablosunu kontrol et.", decision.Message.Render(Lang.Tr));
    }

    [Fact]
    public void Decide_AllUnknown_ProbeFailed()
    {
        var probe = AllIds().ToDictionary(id => id, _ => ProbeClass.Unknown);
        var saved = LegacySaved();
        saved[CpuFan] = ChannelRole.Pump;
        saved[PumpFan] = ChannelRole.Radiator;

        var withSaved = WiringPlanner.Decide(probe, saved);
        Assert.Equal(WiringStatus.ProbeFailed, withSaved.Status);
        Assert.Equal(saved, withSaved.Effective);
        Assert.False(withSaved.CanConfirm);
        Assert.Equal("Fan girişleri ölçülemedi — fanlar %100.", withSaved.Message.Render(Lang.Tr));

        var fresh = WiringPlanner.Decide(probe, null);
        Assert.Equal(WiringStatus.ProbeFailed, fresh.Status);
        Assert.Equal(LegacySaved(), fresh.Effective);
        Assert.False(fresh.CanConfirm);
    }

    [Fact]
    public void Decide_UnknownChannelKeepsSavedRole()
    {
        var probe = TodaysProbe();
        probe[Sys(1)] = ProbeClass.Unknown;
        probe[Sys(2)] = ProbeClass.Unknown;
        var saved = LegacySaved();
        saved[Sys(2)] = ChannelRole.Empty;

        var decision = WiringPlanner.Decide(probe, saved);

        Assert.Equal(WiringStatus.Mismatch, decision.Status);
        Assert.Equal(ChannelRole.Case, decision.Effective[Sys(1)]);
        Assert.Equal(ChannelRole.Empty, decision.Effective[Sys(2)]);
        Assert.Equal(ChannelRole.Pump, decision.Effective[CpuFan]);
    }

    [Fact]
    public void Decide_TwoPumpLikeMoved_FallsBackToDefaultFanRule()
    {
        var probe = new Dictionary<string, ProbeClass>
        {
            [CpuFan] = ProbeClass.PumpLike,
            [PumpFan] = ProbeClass.Fan,
            [Sys(1)] = ProbeClass.PumpLike,
            [Sys(2)] = ProbeClass.Fan,
        };
        var saved = new Dictionary<string, ChannelRole>
        {
            [CpuFan] = ChannelRole.Case,
            [PumpFan] = ChannelRole.Pump,
            [Sys(1)] = ChannelRole.Radiator,
            [Sys(2)] = ChannelRole.Pump,
        };

        var decision = WiringPlanner.Decide(probe, saved);

        Assert.Equal(WiringStatus.Mismatch, decision.Status);
        Assert.Equal(ChannelRole.Pump, decision.Effective[CpuFan]);
        Assert.Equal(ChannelRole.Pump, decision.Effective[Sys(1)]);
        Assert.Equal(ChannelRole.Radiator, decision.Effective[PumpFan]);
        Assert.Equal(ChannelRole.Case, decision.Effective[Sys(2)]);
        Assert.Equal("Kablolar değişmiş görünüyor: pompa artık CPU Fan, System Fan #1 girişinde.", decision.Message.Render(Lang.Tr));
    }

    [Fact]
    public void Decide_SavedPumpNowEmpty_BecomesEmpty()
    {
        var probe = TodaysProbe();
        probe[PumpFan] = ProbeClass.Empty;

        var decision = WiringPlanner.Decide(probe, LegacySaved());

        Assert.Equal(WiringStatus.Mismatch, decision.Status);
        Assert.Equal(ChannelRole.Pump, decision.Effective[CpuFan]);
        Assert.Equal(ChannelRole.Empty, decision.Effective[PumpFan]);
    }

    [Fact]
    public void Decide_EveryPumpLikeChannelIsPumpInEffective()
    {
        foreach (var saved in new Dictionary<string, ChannelRole>?[] { null, LegacySaved() })
        {
            var probe = TodaysProbe();
            var decision = WiringPlanner.Decide(probe, saved);
            foreach (var (id, cls) in probe)
            {
                if (cls == ProbeClass.PumpLike) Assert.Equal(ChannelRole.Pump, decision.Effective[id]);
            }
        }
    }

    [Fact]
    public void ManualRules_PumpLikeOnlyPump()
    {
        Assert.Equal([ChannelRole.Pump], ManualRoleRules.Allowed(ProbeClass.PumpLike));
        Assert.Equal("Bu girişte pompa var (≈3850 devir).", ManualRoleRules.Reason(ProbeClass.PumpLike)?.Render(Lang.Tr));

        ChannelRole[] all = [ChannelRole.Radiator, ChannelRole.Pump, ChannelRole.Case, ChannelRole.Empty];
        foreach (var cls in new[] { ProbeClass.Fan, ProbeClass.Empty, ProbeClass.Unknown })
        {
            Assert.Equal(all, ManualRoleRules.Allowed(cls));
            Assert.Null(ManualRoleRules.Reason(cls));
        }
    }
}
