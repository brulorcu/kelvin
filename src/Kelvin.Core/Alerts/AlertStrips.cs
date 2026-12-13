using Kelvin.Core.Engine;
using Kelvin.Core.Localization;
using Kelvin.Core.Wiring;

namespace Kelvin.Core.Alerts;

public enum StripKind { HardwareFault, PumpStopped, Emergency, Temperature, SensorLost, Cable, Probing, FirstRun, ProbeFailed, MsiConflict }

public enum StripTone { Red, Amber, Blue }

/// <summary>One warning strip above the pages, with its texts in the language shown.</summary>
/// <param name="CanConfirm">Shows "Doğru, kaydet".</param>
/// <param name="CanFix">Shows "Elle düzelt".</param>
/// <param name="Closable">The user may close it for this session (only the MSI conflict).</param>
public sealed record AlertStrip(StripKind Kind, StripTone Tone, string Title, string Text,
    bool CanConfirm = false, bool CanFix = false, bool Closable = false);

/// <summary>The warning strips to show now, most severe first: red, then amber, then blue, then the MSI note.</summary>
public static class AlertStrips
{
    /// <param name="hardwareFault">The host's fault text. While set nothing is controlled, so the engine's strips
    /// (stale or meaningless then) are left out.</param>
    /// <param name="msiConflict">MSI Center is running and the user has not closed its strip.</param>
    /// <param name="lang">The language of the texts.</param>
    public static IReadOnlyList<AlertStrip> For(EngineState? state, Phrase? hardwareFault, bool msiConflict, Lang lang)
    {
        var strips = new List<AlertStrip>();
        if (hardwareFault is not null)
            strips.Add(new(StripKind.HardwareFault, StripTone.Red, Strings.Get(lang, "alert_error"), hardwareFault.Render(lang)));
        else if (state is not null)
            AddEngineStrips(state, strips, lang);

        if (msiConflict)
            strips.Add(new(StripKind.MsiConflict, StripTone.Amber, Strings.Get(lang, "alert_msi"), Strings.Get(lang, "text_msi"),
                Closable: true));
        return strips;
    }

    /// <summary>
    /// True when the two lists show the same strips with the same buttons, so only texts differ (the SICAKLIK text
    /// carries live degrees). The window then updates texts in place instead of recreating the buttons.
    /// </summary>
    public static bool SameLayout(IReadOnlyList<AlertStrip> a, IReadOnlyList<AlertStrip> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First with { Text = "" } == p.Second with { Text = "" });

    private static void AddEngineStrips(EngineState state, List<AlertStrip> strips, Lang lang)
    {
        var wiring = state.Wiring;

        if (state.PumpStopped)
            strips.Add(new(StripKind.PumpStopped, StripTone.Red, Strings.Get(lang, "alert_pump_stopped"), Strings.Get(lang, "text_pump_stopped")));
        if (state.Safety.Emergency)
            strips.Add(new(StripKind.Emergency, StripTone.Red, Strings.Get(lang, "alert_emergency"), Strings.Get(lang, "text_emergency")));
        if (state.TemperatureWarning)
            strips.Add(new(StripKind.Temperature, StripTone.Red, Strings.Get(lang, "alert_temperature"), state.TemperatureText.Render(lang)));
        if (state.Safety.CpuLost)
            strips.Add(new(StripKind.SensorLost, StripTone.Red, Strings.Get(lang, "alert_warning"), Strings.Get(lang, "text_sensor_lost")));

        if (wiring.CableWarning)
            strips.Add(new(StripKind.Cable, StripTone.Amber, Strings.Get(lang, "alert_cable"), wiring.Message.Render(lang), wiring.CanConfirm, CanFix: true));

        if (wiring.Probing)
            strips.Add(new(StripKind.Probing, StripTone.Blue, Strings.Get(lang, "alert_probe"), Strings.Get(lang, "text_probing")));
        else if (wiring.Status == WiringStatus.FirstRun && !wiring.CableWarning)
            strips.Add(new(StripKind.FirstRun, StripTone.Blue, Strings.Get(lang, "alert_first_run"), wiring.Message.Render(lang), wiring.CanConfirm, CanFix: true));
        else if (wiring.Status == WiringStatus.ProbeFailed)
            strips.Add(new(StripKind.ProbeFailed, StripTone.Blue, Strings.Get(lang, "alert_probe"), wiring.Message.Render(lang)));
    }
}
