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
        string text = string.Join(", ", Active.Select(posture => posture.Name().ToLowerInvariant()));
        return char.ToUpper(text[0]) + text[1..];
    }
}

public static class PostureNames
{
    public static string Name(this Posture posture) => posture switch
    {
        Posture.ForwardHead => "Head forward",
        Posture.ForwardTorsoLean => "Leaning in",
        Posture.SlouchingDown => "Slouching down",
        Posture.LateralLean => "Leaning sideways",
        Posture.ShoulderAsymmetry => "Uneven shoulders",
        _ => posture.ToString(),
    };
}
