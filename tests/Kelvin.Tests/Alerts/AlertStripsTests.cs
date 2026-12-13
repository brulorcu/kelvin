using Kelvin.Core.Alerts;
using Kelvin.Core.Engine;
using Kelvin.Core.Hardware;
using Kelvin.Core.Localization;
using Kelvin.Core.Safety;
using Kelvin.Core.Settings;
using Kelvin.Core.Wiring;

namespace Kelvin.Tests.Alerts;

public class AlertStripsTests
{
    private const string Fault = "Donanıma erişilemiyor (PawnIO sürücüsü kurulu mu?) — fanlar BIOS denetiminde.";
    private static readonly Phrase FaultPhrase = Phrase.Of("text_hardware_fault");

    private static WiringState Wiring(bool probing = false, WiringStatus status = WiringStatus.Match, bool cable = false,
        bool canConfirm = false, Phrase? message = null) =>
        new(probing, status, cable, canConfirm, message ?? Phrase.Empty,
            new Dictionary<string, ChannelRole>(), new Dictionary<string, ProbeClass>());

    private static EngineState State(WiringState? wiring = null, bool emergency = false, bool cpuLost = false,
        bool pumpStopped = false, bool hot = false, Phrase? hotText = null) =>
        new(new SensorSnapshot(null, null, null, null, [], []), null, null,
            new SafetyState(emergency, cpuLost, false), [], wiring ?? Wiring(), pumpStopped,
            FanMode.Balanced, PowerMode.Balanced, false, null, null, null, null, null, hot, hotText ?? Phrase.Empty, []);

    [Fact]
    public void Calm_NoStrips()
    {
        Assert.Empty(AlertStrips.For(State(), null, msiConflict: false, Lang.Tr));
        Assert.Empty(AlertStrips.For(null, null, msiConflict: false, Lang.Tr));
    }

    [Fact]
    public void Emergency_SitsAboveTemperature()
    {
        var strips = AlertStrips.For(State(emergency: true, hot: true, hotText: Phrase.Of("temp_cpu_high", "96")), null, false, Lang.Tr);

        Assert.Equal([StripKind.Emergency, StripKind.Temperature], strips.Select(s => s.Kind));
        Assert.Equal(new AlertStrip(StripKind.Emergency, StripTone.Red, "ACİL DURUM", "Acil durum: bütün fanlar %100"), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.Temperature, StripTone.Red, "SICAKLIK", "İşlemci 96° — 10 sn'dir yüksek."), strips[1]);
    }

    [Fact]
    public void Cable_TextFromWiringMessage_ConfirmFollowsCanConfirm()
    {
        var message = Phrase.Of("wiring_mismatch", "CPU Fan");

        var confirmable = AlertStrips.For(State(Wiring(status: WiringStatus.Mismatch, cable: true, canConfirm: true, message: message)), null, false, Lang.Tr);
        var held = AlertStrips.For(State(Wiring(status: WiringStatus.PumpMissing, cable: true, message: Phrase.Of("wiring_pump_missing"))), null, false, Lang.Tr);

        Assert.Equal(new AlertStrip(StripKind.Cable, StripTone.Amber, "KABLO", "Kablolar değişmiş görünüyor: pompa artık CPU Fan girişinde.", CanConfirm: true, CanFix: true), Assert.Single(confirmable));
        Assert.Equal(new AlertStrip(StripKind.Cable, StripTone.Amber, "KABLO", "Pompa bulunamadı — pompa kablosunu kontrol et.",
            CanConfirm: false, CanFix: true), Assert.Single(held));
    }

    [Fact]
    public void Probing_ShowsBlueProbeStrip()
    {
        var strip = Assert.Single(AlertStrips.For(State(Wiring(probing: true)), null, false, Lang.Tr));

        Assert.Equal(new AlertStrip(StripKind.Probing, StripTone.Blue, "ÖLÇÜM", "Donanım tanınıyor… fanlar birkaç saniye tam hızda"), strip);
    }

    [Fact]
    public void FirstRun_BlueWithBothButtons_HiddenWhileProbing()
    {
        var firstRun = Wiring(status: WiringStatus.FirstRun, canConfirm: true, message: Phrase.Of("wiring_first_run"));

        var strip = Assert.Single(AlertStrips.For(State(firstRun), null, false, Lang.Tr));
        var probing = AlertStrips.For(State(firstRun with { Probing = true, CanConfirm = false }), null, false, Lang.Tr);

        Assert.Equal(new AlertStrip(StripKind.FirstRun, StripTone.Blue, "İLK TANIMA", "Donanım tanındı. Doğru mu?",
            CanConfirm: true, CanFix: true), strip);
        Assert.Equal([StripKind.Probing], probing.Select(s => s.Kind));
    }

    [Fact]
    public void ProbeFailed_BlueWithEngineMessage()
    {
        var strip = Assert.Single(AlertStrips.For(
            State(Wiring(status: WiringStatus.ProbeFailed, message: Phrase.Of("wiring_probe_failed"))), null, false, Lang.Tr));

        Assert.Equal(new AlertStrip(StripKind.ProbeFailed, StripTone.Blue, "ÖLÇÜM", "Fan girişleri ölçülemedi — fanlar %100."), strip);
    }

    [Fact]
    public void PumpStoppedAndSensorLoss_Red()
    {
        var strips = AlertStrips.For(State(pumpStopped: true, cpuLost: true), null, false, Lang.Tr);

        Assert.Equal(new AlertStrip(StripKind.PumpStopped, StripTone.Red, "POMPA DURDU", "Pompa durdu: bütün fanlar %100."), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.SensorLost, StripTone.Red, "UYARI", "CPU sıcaklığı okunamıyor — fanlar %100'de."), strips[1]);
    }

    [Fact]
    public void AllActive_SeverityOrder_RedThenAmberThenBlue()
    {
        var state = State(Wiring(probing: true, status: WiringStatus.Mismatch, cable: true, message: Phrase.Of("kablo")),
            emergency: true, cpuLost: true, pumpStopped: true, hot: true, hotText: Phrase.Of("sıcak"));

        Assert.Equal(
            [StripKind.PumpStopped, StripKind.Emergency, StripKind.Temperature, StripKind.SensorLost, StripKind.Cable,
             StripKind.Probing, StripKind.MsiConflict],
            AlertStrips.For(state, null, msiConflict: true, Lang.Tr).Select(s => s.Kind));
    }

    [Fact]
    public void HardwareFault_HidesEngineStrips_KeepsMsi()
    {
        var state = State(Wiring(probing: true), emergency: true, cpuLost: true);

        var strips = AlertStrips.For(state, FaultPhrase, msiConflict: true, Lang.Tr);

        Assert.Equal(new AlertStrip(StripKind.HardwareFault, StripTone.Red, "HATA", Fault), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.MsiConflict, StripTone.Amber, "MSI CENTER ÇALIŞIYOR",
            "MSI Center ayarlarınızı ezebilir; kaldırmanız önerilir.", Closable: true), strips[1]);
        Assert.Equal(2, strips.Count);
    }

    [Fact]
    public void SameLayout_IgnoresTextOnly()
    {
        var cable = Wiring(status: WiringStatus.Mismatch, cable: true, canConfirm: true, message: Phrase.Of("kablo"));
        var at91 = AlertStrips.For(State(cable, hot: true, hotText: Phrase.Of("temp_cpu_high", "91")), null, false, Lang.Tr);
        var at92 = AlertStrips.For(State(cable, hot: true, hotText: Phrase.Of("temp_cpu_high", "92")), null, false, Lang.Tr);
        var noConfirm = AlertStrips.For(State(cable with { CanConfirm = false }, hot: true, hotText: Phrase.Of("temp_cpu_high", "92")), null, false, Lang.Tr);
        var cooled = AlertStrips.For(State(cable), null, false, Lang.Tr);

        Assert.True(AlertStrips.SameLayout(at91, at92));
        Assert.False(AlertStrips.SameLayout(at92, noConfirm)); // a button went away
        Assert.False(AlertStrips.SameLayout(at92, cooled));    // a strip went away
    }

    [Fact]
    public void English_TitlesAndTexts()
    {
        var state = State(Wiring(status: WiringStatus.Mismatch, cable: true, canConfirm: true,
                message: Phrase.Of("wiring_mismatch", "CPU Fan")),
            pumpStopped: true, hot: true, hotText: Phrase.Of("temp_gpu_high", "86"));

        var strips = AlertStrips.For(state, null, msiConflict: true, Lang.En);

        Assert.Equal(new AlertStrip(StripKind.PumpStopped, StripTone.Red, "PUMP STOPPED", "Pump stopped: all fans at 100%."), strips[0]);
        Assert.Equal(new AlertStrip(StripKind.Temperature, StripTone.Red, "TEMPERATURE", "GPU 86° — too hot for 10 s."), strips[1]);
        Assert.Equal(new AlertStrip(StripKind.Cable, StripTone.Amber, "CABLES",
            "Cabling seems to have changed: the pump is now on CPU Fan.", CanConfirm: true, CanFix: true), strips[2]);
        Assert.Equal("MSI CENTER IS RUNNING", strips[3].Title);
        Assert.Equal("ERROR", AlertStrips.For(null, FaultPhrase, false, Lang.En)[0].Title);
    }
}
