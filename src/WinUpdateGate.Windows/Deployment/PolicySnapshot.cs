using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using WinUpdateGate.Windows.Policy;

namespace WinUpdateGate.Windows.Deployment;
public static class PolicySnapshot
{
    public sealed record Value(string Key, string Name, bool Exists, RegistryValueKind Kind, string? Text, int Number);
    static string FilePath => Path.Combine(WindowsUpdatePolicy.Data, "original-settings.json");
    static string KeyStatePath => Path.Combine(WindowsUpdatePolicy.Data, "original-key-state.json");

    static readonly string UX = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", AU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
    static readonly string[] Pause = ["FlightSettingsMaxPauseDays", "PauseUpdatesStartTime", "PauseFeatureUpdatesStartTime", "PauseQualityUpdatesStartTime", "PauseUpdatesExpiryTime", "PauseFeatureUpdatesEndTime", "PauseQualityUpdatesEndTime"];
    public static void Save()
    {
        if (File.Exists(FilePath))
            return;
        var values = CaptureCurrent();
        Directory.CreateDirectory(WindowsUpdatePolicy.Data);
        File.WriteAllText(KeyStatePath, JsonSerializer.Serialize(new Dictionary<string, bool> { { UX, Registry.LocalMachine.OpenSubKey(UX)is not null }, { AU, Registry.LocalMachine.OpenSubKey(AU)is not null } }));
        File.WriteAllText(FilePath, JsonSerializer.Serialize(values));
    }

    public static List<Value> CaptureCurrent()
    {
        var values = new List<Value>();
        foreach (var pair in new[]
        {
            (UX, Pause),
            (AU, new[] { "NoAutoUpdate", "AUOptions" })
        }

        )
            foreach (var name in pair.Item2)
            {
                using var key = Registry.LocalMachine.OpenSubKey(pair.Item1);
                var v = key?.GetValue(name);
                var kind = v is null ? RegistryValueKind.String : key!.GetValueKind(name);
                values.Add(new(pair.Item1, name, v is not null, kind, v as string, v is int n ? n : 0));
            }

        return values;
    }

    public static void RestoreValues(IEnumerable<Value> values)
    {
        foreach (var v in values)
        {
            using var key = Registry.LocalMachine.CreateSubKey(v.Key);
            if (v.Exists)
                key.SetValue(v.Name, v.Kind == RegistryValueKind.DWord ? v.Number : v.Text!, v.Kind);
            else
                key.DeleteValue(v.Name, false);
        }
    }

    public static void ImportLegacy(string path)
    {
        if (File.Exists(FilePath))
            throw new InvalidOperationException("A desktop restore snapshot already exists; refusing to overwrite it.");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var values = ConvertLegacy(doc.RootElement);
        File.WriteAllText(KeyStatePath, JsonSerializer.Serialize(new Dictionary<string, bool> { { UX, true }, { AU, doc.RootElement.GetProperty("AUKeyExisted").GetBoolean() } }));
        File.WriteAllText(FilePath, JsonSerializer.Serialize(values));
    }

    public static List<Value> ConvertLegacy(JsonElement snapshot)
    {
        var values = new List<Value>();
        foreach (var pair in new[]
        {
            ("UX", UX),
            ("AU", AU)
        }

        )
            foreach (var item in snapshot.GetProperty(pair.Item1).EnumerateObject())
            {
                bool exists = item.Value.ValueKind != JsonValueKind.Null;
                bool number = item.Value.ValueKind == JsonValueKind.Number;
                values.Add(new(pair.Item2, item.Name, exists, number ? RegistryValueKind.DWord : RegistryValueKind.String, exists && !number ? item.Value.GetString() : null, number ? item.Value.GetInt32() : 0));
            }

        return values;
    }

    public static void Restore()
    {
        if (!File.Exists(FilePath))
            throw new InvalidOperationException("Original settings snapshot is missing; no policies were changed.");
        RestoreValues(JsonSerializer.Deserialize<List<Value>>(File.ReadAllText(FilePath))!);
        if (File.Exists(KeyStatePath))
            foreach (var pair in JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(KeyStatePath))!)
            {
                if (pair.Value)
                    continue;
                bool empty;
                using (var key = Registry.LocalMachine.OpenSubKey(pair.Key))
                    empty = key is not null && key.ValueCount == 0 && key.SubKeyCount == 0;
                if (empty)
                    Registry.LocalMachine.DeleteSubKey(pair.Key, false);
            }
    }

    public static void Validate()
    {
        var values = JsonSerializer.Deserialize<List<Value>>(File.ReadAllText(FilePath));
        if (values is null || values.Count == 0)
            throw new InvalidOperationException("Original settings snapshot is invalid; removal stopped.");
        if (File.Exists(KeyStatePath) && JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(KeyStatePath))is null)
            throw new InvalidOperationException("Original key-state snapshot is invalid; removal stopped.");
    }
}
