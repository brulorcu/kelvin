using Kelvin.Core.Localization;
using Kelvin.Core.Settings;

namespace Kelvin.Core.Wiring;

public enum WiringStatus { Match, FirstRun, Mismatch, PumpMissing, ProbeFailed }

/// <summary>The outcome of comparing a probe with the saved assignment: the roles to run with now, and what to tell the user.</summary>
public sealed record WiringDecision(
    WiringStatus Status,
    IReadOnlyDictionary<string, ChannelRole> Effective,
    bool CanConfirm,
    Phrase Message);
