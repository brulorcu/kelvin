using Kelvin.Core.Alerts;
using Kelvin.Core.Engine;
using Kelvin.Core.Hardware;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Alerts;

public class AlertStripsTests
{
    private const string Fault = "Donanıma erişilemiyor (PawnIO sürücüsü kurulu mu?) — fanlar BIOS denetiminde.";

    private static WiringState Wiring(bool probing = false, WiringStatus status = WiringStatus.Match, bool cable = false,
        bool canConfirm = false, string message = "") =>
        new(probing, status, cable, canConfirm, message,
            new Dictionary<string, ChannelRole>(), new Dictionary<string, ProbeClass>());

    private static EngineState State(WiringState? wiring = null, bool emergency = false, bool cpuLost = false,
        bool pumpStopped = false, bool hot = false, string hotText = "") =>
        new(new SensorSnapshot(null, null, null, null, [], []), null, null,
            new SafetyState(emergency, cpuLost, false), [], wiring ?? Wiring(), pumpStopped,
            FanMode.Balanced, PowerMode.Balanced, false, null, null, null, null, null, hot, hotText, []);

    [Fact]
    public void Calm_NoStrips()
    {
        Assert.Empty(AlertStrips.For(State(), null, msiConflict: false));
        Assert.Empty(AlertStrips.For(null, null, msiConflict: false));
    }

    [Fact]
    public void Emergency_SitsAboveTemperature()
    {
        var strips = AlertStrips.For(State(emergency: true, hot: true, hotText: "İşlemci 96° — 10 sn'dir yüksek."), null, false);

        Assert.Equal([StripKind.Emergency, StripKind.Temperature], strips.Select(s => s.Kind));
        Assert.Equal(new AlertStrip(StripKind.Emergency, StripTone.Red, "ACİL DURUM", "Acil durum: bütün fanlar %100"), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.Temperature, StripTone.Red, "SICAKLIK", "İşlemci 96° — 10 sn'dir yüksek."), strips[1]);
    }

    [Fact]
    public void Cable_TextFromWiringMessage_ConfirmFollowsCanConfirm()
    {
        var message = "Kablolar değişmiş görünüyor: pompa artık CPU Fan girişinde.";

        var confirmable = AlertStrips.For(State(Wiring(status: WiringStatus.Mismatch, cable: true, canConfirm: true, message: message)), null, false);
        var held = AlertStrips.For(State(Wiring(status: WiringStatus.PumpMissing, cable: true, message: "Pompa bulunamadı — pompa kablosunu kontrol et.")), null, false);

        Assert.Equal(new AlertStrip(StripKind.Cable, StripTone.Amber, "KABLO", message, CanConfirm: true, CanFix: true), Assert.Single(confirmable));
        Assert.Equal(new AlertStrip(StripKind.Cable, StripTone.Amber, "KABLO", "Pompa bulunamadı — pompa kablosunu kontrol et.",
            CanConfirm: false, CanFix: true), Assert.Single(held));
    }

    [Fact]
    public void Probing_ShowsBlueProbeStrip()
    {
        var strip = Assert.Single(AlertStrips.For(State(Wiring(probing: true)), null, false));

        Assert.Equal(new AlertStrip(StripKind.Probing, StripTone.Blue, "ÖLÇÜM", "Donanım tanınıyor… fanlar birkaç saniye tam hızda"), strip);
    }

    [Fact]
    public void FirstRun_BlueWithBothButtons_HiddenWhileProbing()
    {
        var firstRun = Wiring(status: WiringStatus.FirstRun, canConfirm: true, message: "Donanım tanındı. Doğru mu?");

        var strip = Assert.Single(AlertStrips.For(State(firstRun), null, false));
        var probing = AlertStrips.For(State(firstRun with { Probing = true, CanConfirm = false }), null, false);

        Assert.Equal(new AlertStrip(StripKind.FirstRun, StripTone.Blue, "İLK TANIMA", "Donanım tanındı. Doğru mu?",
            CanConfirm: true, CanFix: true), strip);
        Assert.Equal([StripKind.Probing], probing.Select(s => s.Kind));
    }

    [Fact]
    public void ProbeFailed_BlueWithEngineMessage()
    {
        var strip = Assert.Single(AlertStrips.For(
            State(Wiring(status: WiringStatus.ProbeFailed, message: "Fan girişleri ölçülemedi — fanlar %100.")), null, false));

        Assert.Equal(new AlertStrip(StripKind.ProbeFailed, StripTone.Blue, "ÖLÇÜM", "Fan girişleri ölçülemedi — fanlar %100."), strip);
    }

    [Fact]
    public void PumpStoppedAndSensorLoss_Red()
    {
        var strips = AlertStrips.For(State(pumpStopped: true, cpuLost: true), null, false);

        Assert.Equal(new AlertStrip(StripKind.PumpStopped, StripTone.Red, "POMPA DURDU", "Pompa durdu: bütün fanlar %100."), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.SensorLost, StripTone.Red, "UYARI", "CPU sıcaklığı okunamıyor — fanlar %100'de."), strips[1]);
    }

    [Fact]
    public void AllActive_SeverityOrder_RedThenAmberThenBlue()
    {
        var state = State(Wiring(probing: true, status: WiringStatus.Mismatch, cable: true, message: "kablo"),
            emergency: true, cpuLost: true, pumpStopped: true, hot: true, hotText: "sıcak");

        Assert.Equal(
            [StripKind.PumpStopped, StripKind.Emergency, StripKind.Temperature, StripKind.SensorLost, StripKind.Cable,
             StripKind.Probing, StripKind.MsiConflict],
            AlertStrips.For(state, null, msiConflict: true).Select(s => s.Kind));
    }

    [Fact]
    public void HardwareFault_HidesEngineStrips_KeepsMsi()
    {
        var state = State(Wiring(probing: true), emergency: true, cpuLost: true);

        var strips = AlertStrips.For(state, Fault, msiConflict: true);

        Assert.Equal(new AlertStrip(StripKind.HardwareFault, StripTone.Red, "HATA", Fault), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.MsiConflict, StripTone.Amber, "MSI CENTER ÇALIŞIYOR",
            "MSI Center ayarlarınızı ezebilir; kaldırmanız önerilir.", Closable: true), strips[1]);
        Assert.Equal(2, strips.Count);
    }

    [Fact]
    public void SameLayout_IgnoresTextOnly()
    {
        var cable = Wiring(status: WiringStatus.Mismatch, cable: true, canConfirm: true, message: "kablo");
        var at91 = AlertStrips.For(State(cable, hot: true, hotText: "İşlemci 91°"), null, false);
        var at92 = AlertStrips.For(State(cable, hot: true, hotText: "İşlemci 92°"), null, false);
        var noConfirm = AlertStrips.For(State(cable with { CanConfirm = false }, hot: true, hotText: "İşlemci 92°"), null, false);
        var cooled = AlertStrips.For(State(cable), null, false);

        Assert.True(AlertStrips.SameLayout(at91, at92));
        Assert.False(AlertStrips.SameLayout(at92, noConfirm)); // a button went away
        Assert.False(AlertStrips.SameLayout(at92, cooled));    // a strip went away
    }
}
