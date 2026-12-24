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
public record PostureReading(IReadOnlyList<Posture> Active, TimeSpan Duration)
{
    /// <summary>For example "Sitting well" or "Leaning sideways, uneven shoulders".</summary>
    public string Describe()
    {
        if (Active.Count == 0)
        {
            return "Sitting well";
        }
        string text = string.Join(", ", Active.Select(posture => posture switch
        {
            Posture.ForwardHead => "head forward",
            Posture.ForwardTorsoLean => "leaning in",
            Posture.SlouchingDown => "slouching down",
            Posture.LateralLean => "leaning sideways",
            Posture.ShoulderAsymmetry => "uneven shoulders",
            _ => posture.ToString(),
        }));
        return char.ToUpper(text[0]) + text[1..];
    }
}

/// <summary>Totals for one day. Tracked leaves out time paused or away.</summary>
public record DaySummary(TimeSpan SittingWell, TimeSpan Tracked, int Reminders);
