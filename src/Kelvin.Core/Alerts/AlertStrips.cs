using Kelvin.Core.Engine;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Alerts;

public enum StripKind { HardwareFault, PumpStopped, Emergency, Temperature, SensorLost, Cable, Probing, FirstRun, ProbeFailed, MsiConflict }

public enum StripTone { Red, Amber, Blue }

/// <summary>One warning strip above the pages.</summary>
/// <param name="CanConfirm">Shows "Doğru, kaydet".</param>
/// <param name="CanFix">Shows "Elle düzelt".</param>
/// <param name="Closable">The user may close it for this session (only the MSI conflict).</param>
public sealed record AlertStrip(StripKind Kind, StripTone Tone, string Title, string Text,
    bool CanConfirm = false, bool CanFix = false, bool Closable = false);

/// <summary>The warning strips to show now, most severe first: red, then amber, then blue, then the MSI note.</summary>
public static class AlertStrips
{
    private const string EmergencyText = "Acil durum: bütün fanlar %100";
    private const string PumpStoppedText = "Pompa durdu: bütün fanlar %100.";
    private const string ProbingText = "Donanım tanınıyor… fanlar birkaç saniye tam hızda";
    private const string SensorLostText = "CPU sıcaklığı okunamıyor — fanlar %100'de.";
    private const string MsiText = "MSI Center ayarlarınızı ezebilir; kaldırmanız önerilir.";

    /// <param name="hardwareFault">The host's fault text. While set nothing is controlled, so the engine's strips
    /// (stale or meaningless then) are left out.</param>
    /// <param name="msiConflict">MSI Center is running and the user has not closed its strip.</param>
    public static IReadOnlyList<AlertStrip> For(EngineState? state, string? hardwareFault, bool msiConflict)
    {
        var strips = new List<AlertStrip>();
        if (hardwareFault is not null)
            strips.Add(new(StripKind.HardwareFault, StripTone.Red, "HATA", hardwareFault));
        else if (state is not null)
            AddEngineStrips(state, strips);

        if (msiConflict)
            strips.Add(new(StripKind.MsiConflict, StripTone.Amber, "MSI CENTER ÇALIŞIYOR", MsiText, Closable: true));
        return strips;
    }

    /// <summary>
    /// True when the two lists show the same strips with the same buttons, so only texts differ (the SICAKLIK text
    /// carries live degrees). The window then updates texts in place instead of recreating the buttons.
    /// </summary>
    public static bool SameLayout(IReadOnlyList<AlertStrip> a, IReadOnlyList<AlertStrip> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First with { Text = "" } == p.Second with { Text = "" });

    private static void AddEngineStrips(EngineState state, List<AlertStrip> strips)
    {
        var wiring = state.Wiring;

        if (state.PumpStopped)
            strips.Add(new(StripKind.PumpStopped, StripTone.Red, "POMPA DURDU", PumpStoppedText));
        if (state.Safety.Emergency)
            strips.Add(new(StripKind.Emergency, StripTone.Red, "ACİL DURUM", EmergencyText));
        if (state.TemperatureWarning)
            strips.Add(new(StripKind.Temperature, StripTone.Red, "SICAKLIK", state.TemperatureText));
        if (state.Safety.CpuLost)
            strips.Add(new(StripKind.SensorLost, StripTone.Red, "UYARI", SensorLostText));

        if (wiring.CableWarning)
            strips.Add(new(StripKind.Cable, StripTone.Amber, "KABLO", wiring.Message, wiring.CanConfirm, CanFix: true));

        if (wiring.Probing)
            strips.Add(new(StripKind.Probing, StripTone.Blue, "ÖLÇÜM", ProbingText));
        else if (wiring.Status == WiringStatus.FirstRun && !wiring.CableWarning)
            strips.Add(new(StripKind.FirstRun, StripTone.Blue, "İLK TANIMA", wiring.Message, wiring.CanConfirm, CanFix: true));
        else if (wiring.Status == WiringStatus.ProbeFailed)
            strips.Add(new(StripKind.ProbeFailed, StripTone.Blue, "ÖLÇÜM", wiring.Message));
    }
}
