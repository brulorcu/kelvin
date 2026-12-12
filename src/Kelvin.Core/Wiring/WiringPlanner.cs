using Kelvin.Core.Settings;

namespace Kelvin.Core.Wiring;

/// <summary>Compares a probe with the saved assignment and decides which roles to run with.</summary>
/// <remarks>Every channel the probe classified PumpLike is Pump in the effective roles, except when
/// the probe failed (no PumpLike channel then exists).</remarks>
public static class WiringPlanner
{
    public static WiringDecision Decide(
        IReadOnlyDictionary<string, ProbeClass> probe,
        IReadOnlyDictionary<string, ChannelRole>? saved)
    {
        if (probe.Values.All(c => c == ProbeClass.Unknown))
        {
            var fallback = saved is not null
                ? Copy(saved)
                : probe.Keys.ToDictionary(id => id, ChannelRoles.LegacyRoleOf);
            return new(WiringStatus.ProbeFailed, fallback, false, "Fan girişleri ölçülemedi — fanlar %100.");
        }

        if (saved is null)
            return new(WiringStatus.FirstRun, DefaultAssignment(probe), true, "Donanım tanındı. Doğru mu?");

        var pumpLike = probe.Where(p => p.Value == ProbeClass.PumpLike).Select(p => p.Key).ToList();
        if (pumpLike.Count == 0)
            return new(WiringStatus.PumpMissing, Copy(saved), false, "Pompa bulunamadı — pompa kablosunu kontrol et.");

        var savedPumps = saved.Where(s => s.Value == ChannelRole.Pump).Select(s => s.Key).ToList();
        var pumpsSavedAsPump = pumpLike.All(id => saved.GetValueOrDefault(id, ChannelRole.Empty) == ChannelRole.Pump);
        var savedPumpsStillPump = savedPumps.All(id =>
            probe.GetValueOrDefault(id, ProbeClass.Unknown) is ProbeClass.PumpLike or ProbeClass.Unknown);
        if (pumpsSavedAsPump && savedPumpsStillPump)
            return new(WiringStatus.Match, Copy(saved), false, "");

        return new(
            WiringStatus.Mismatch,
            Propose(probe, saved, pumpLike),
            true,
            $"Kablolar değişmiş görünüyor: pompa artık {string.Join(", ", pumpLike)} girişinde.");
    }

    public static Dictionary<string, ChannelRole> DefaultAssignment(IReadOnlyDictionary<string, ProbeClass> probe) =>
        probe.ToDictionary(p => p.Key, p => DefaultRole(p.Key, p.Value));

    private static ChannelRole DefaultRole(string id, ProbeClass probe) => probe switch
    {
        ProbeClass.PumpLike => ChannelRole.Pump,
        ProbeClass.Empty => ChannelRole.Empty,
        ProbeClass.Fan => id is "CPU Fan" or "Pump Fan" ? ChannelRole.Radiator : ChannelRole.Case,
        _ => ChannelRoles.LegacyRoleOf(id),
    };

    private static Dictionary<string, ChannelRole> Propose(
        IReadOnlyDictionary<string, ProbeClass> probe,
        IReadOnlyDictionary<string, ChannelRole> saved,
        List<string> pumpLike)
    {
        var proposal = Copy(saved);

        // A probed channel the saved assignment doesn't know starts from its default role.
        foreach (var (id, cls) in probe)
            proposal.TryAdd(id, DefaultRole(id, cls));

        // The fan that left the pump header inherits the role of the header the pump went to,
        // but only when exactly one pump moved and that role is one a spinning fan can have.
        var moved = pumpLike.Where(id => saved.GetValueOrDefault(id, ChannelRole.Empty) != ChannelRole.Pump).ToList();
        ChannelRole? inherited = moved.Count == 1
            && saved.TryGetValue(moved[0], out var role)
            && role is ChannelRole.Radiator or ChannelRole.Case
                ? role
                : null;

        foreach (var (id, cls) in probe)
        {
            switch (cls)
            {
                case ProbeClass.PumpLike:
                    proposal[id] = ChannelRole.Pump;
                    break;
                case ProbeClass.Fan when saved.GetValueOrDefault(id, ChannelRole.Empty) == ChannelRole.Pump:
                    proposal[id] = inherited ?? DefaultRole(id, cls);
                    break;
                case ProbeClass.Empty:
                    proposal[id] = ChannelRole.Empty;
                    break;
                // Fan channels not saved as Pump and Unknown channels keep their saved role.
            }
        }

        return proposal;
    }

    private static Dictionary<string, ChannelRole> Copy(IReadOnlyDictionary<string, ChannelRole> roles) =>
        roles.ToDictionary(r => r.Key, r => r.Value);
}
