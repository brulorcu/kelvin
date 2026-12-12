namespace Kelvin.Core.Alerts;

public enum AlertKind { Cable, PumpStopped, Temperature, Emergency, FirstRun, ProbeFailed }

public sealed record AlertEvent(DateTime At, AlertKind Kind, string Text);
