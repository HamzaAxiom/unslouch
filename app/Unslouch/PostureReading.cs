namespace Unslouch;

/// <summary>The same five labels as the Python code.</summary>
public enum Posture
{
    ForwardHead,
    ForwardTorsoLean,
    SlouchingDown,
    LateralLean,
    ShoulderAsymmetry,
}

/// <summary>One posture update. An empty list means neutral.</summary>
/// <param name="Active">Everything noticed right now. There can be more than one.</param>
/// <param name="Duration">How long this posture has been held.</param>
public record PostureReading(IReadOnlyList<Posture> Active, TimeSpan Duration);

/// <summary>Totals for one day. Tracked leaves out time paused or away.</summary>
public record DaySummary(TimeSpan SittingWell, TimeSpan Tracked, int Reminders);
