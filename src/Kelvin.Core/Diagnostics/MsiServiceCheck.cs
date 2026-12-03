namespace Kelvin.Core.Diagnostics;

/// <summary>Detects MSI services that could override Kelvin's settings (warn only, never touched).</summary>
public static class MsiServiceCheck
{
    public static readonly IReadOnlyList<string> ServiceNames =
        ["MSI_Center_Service", "Mystic_Light_Service", "MSI_Case_Service"];

    public static IReadOnlyList<string> RunningConflicts(Func<string, bool> isRunning)
    {
        var result = new List<string>();
        foreach (var name in ServiceNames)
        {
            try { if (isRunning(name)) result.Add(name); }
            catch { /* unknown state: do not warn */ }
        }
        return result;
    }
}
