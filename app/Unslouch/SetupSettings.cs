using System.Text.Json.Serialization;

namespace Unslouch;

/// <summary>What you chose on the Camera setup page. Saved as a small JSON file.</summary>
public class SetupSettings
{
    private const string FileName = "setup.json";

    /// <summary>Null until you pick one or finish the setup.</summary>
    public string? CameraId { get; set; }

    /// <summary>The measurements of your neutral pose, as the service sent them. No picture.</summary>
    public Dictionary<string, double>? Neutral { get; set; }

    /// <summary>Until this is true, the app opens on the Camera setup page.</summary>
    [JsonIgnore]
    public bool IsDone => Neutral is not null;

    public static SetupSettings Load() => JsonFile.Load<SetupSettings>(FileName);

    /// <summary>Returns false if the file could not be written.</summary>
    public bool Save() => JsonFile.Save(FileName, this);
}
