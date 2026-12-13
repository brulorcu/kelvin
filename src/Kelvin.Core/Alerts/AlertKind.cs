using Kelvin.Core.Localization;

namespace Kelvin.Core.Alerts;

public enum AlertKind { Cable, PumpStopped, Temperature, Emergency, FirstRun, ProbeFailed }

/// <summary>One raise. <paramref name="Text"/> is kept as a key and arguments, so the log re-renders in the language shown.</summary>
public sealed record AlertEvent(DateTime At, AlertKind Kind, Phrase Text);
