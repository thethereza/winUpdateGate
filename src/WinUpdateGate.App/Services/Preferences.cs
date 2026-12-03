using System.IO;
using System.Text.Json;

namespace WinUpdateGate.Services;
public sealed record Preferences(string Theme = "System", int AcceptedDisclaimerVersion = 0)
{
    public const int CurrentDisclaimerVersion = 1;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NeedsDisclaimer => AcceptedDisclaimerVersion < CurrentDisclaimerVersion;
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinUpdateGateDesktop", "preferences.json");

    public static Preferences Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (IOException)
        {
            return new();
        }
        catch (JsonException)
        {
            return new();
        }
        catch (UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
    }
}
