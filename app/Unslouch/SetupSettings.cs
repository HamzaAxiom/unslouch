namespace Unslouch;

/// <summary>What you chose on the Camera setup page. Saved as a small JSON file.</summary>
public class SetupSettings
{
    // Made-up data has its own file, so the real setup is asked for once the camera works.
    private const string FileName = "setup-demo.json";

    /// <summary>Null until you pick one or finish the setup.</summary>
    public string? CameraId { get; set; }

    /// <summary>Until this is true, the app opens on the Camera setup page.</summary>
    public bool IsDone { get; set; }

    public static SetupSettings Load() => JsonFile.Load<SetupSettings>(FileName);

    /// <summary>Returns false if the file could not be written.</summary>
    public bool Save() => JsonFile.Save(FileName, this);
}
