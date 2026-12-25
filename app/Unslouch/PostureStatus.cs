namespace Unslouch;

public enum PostureState
{
    /// <summary>The camera is off, because you paused or have not set it up yet.</summary>
    Paused,
    Starting,

    /// <summary>The camera is on, but there is no pose to compare with yet.</summary>
    NoNeutral,

    /// <summary>Nobody is in the picture, or not clearly enough.</summary>
    NoPerson,

    /// <summary>Everything works. This is the only state with a reading.</summary>
    Checking,
    Failed,
}

/// <summary>What the app knows right now, with the text that every page and the tray show.</summary>
public record PostureStatus(PostureState State, string Title, string Detail, PostureReading? Reading = null)
{
    public bool IsGood => Reading is { Active.Count: 0 };

    public bool IsBad => Reading is { Active.Count: > 0 };

    public static PostureStatus Checking(PostureReading reading) => new(
        PostureState.Checking, reading.Describe(), $"Held for {TimeText.Duration(reading.Duration)}", reading);

    public static PostureStatus Failed(string message) => new(PostureState.Failed, "Not working", message);

    public static readonly PostureStatus Paused = new(
        PostureState.Paused, "Paused", "The camera is off");

    public static readonly PostureStatus NotSetUp = new(
        PostureState.Paused, "Not set up yet", "Set your neutral pose in Camera setup");

    public static readonly PostureStatus Starting = new(
        PostureState.Starting, "Starting", "Turning on the camera");

    public static readonly PostureStatus NoNeutral = new(
        PostureState.NoNeutral, "No neutral pose yet", "Sit well, then set your neutral pose");

    public static readonly PostureStatus NoPerson = new(
        PostureState.NoPerson,
        "Can't see you",
        "Your head and both shoulders must be in the picture. Is the camera switched on?");
}
