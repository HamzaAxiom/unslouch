using System.Text.Json;

namespace Unslouch;

/// <summary>Small settings files in the app's folder.</summary>
public static class JsonFile
{
    /// <summary>Falls back to the defaults if the file is missing or damaged.</summary>
    public static T Load<T>(string fileName) where T : new()
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(AppFolder.PathTo(fileName))) ?? new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    /// <summary>Returns false if the file could not be written.</summary>
    public static bool Save<T>(string fileName, T settings)
    {
        try
        {
            string path = AppFolder.PathTo(fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(settings));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
