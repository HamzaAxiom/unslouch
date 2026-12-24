namespace Unslouch;

/// <summary>Where Unslouch keeps its files: %LOCALAPPDATA%\Unslouch.</summary>
public static class AppFolder
{
    // Tests set UNSLOUCH_DATA_DIR so they never touch your real files.
    public static string PathTo(string fileName) => Path.Combine(
        Environment.GetEnvironmentVariable("UNSLOUCH_DATA_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unslouch"),
        fileName);
}
