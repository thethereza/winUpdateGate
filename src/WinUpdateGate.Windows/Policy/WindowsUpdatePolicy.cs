using System.IO;
using System.Security.Principal;
using Microsoft.Win32;

namespace WinUpdateGate.Windows.Policy;
public static class WindowsUpdatePolicy
{
    public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinUpdateGateDesktop");
    internal const string UX = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
    internal const string AU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
    internal static readonly string[] PauseNames = ["PauseUpdatesStartTime", "PauseFeatureUpdatesStartTime", "PauseQualityUpdatesStartTime", "PauseUpdatesExpiryTime", "PauseFeatureUpdatesEndTime", "PauseQualityUpdatesEndTime"];
    public static bool Elevated => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    public static bool RebootPending => Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")is not null || Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")is not null;

    public static string ProtectionStatus()
    {
        using var au = Registry.LocalMachine.OpenSubKey(AU);
        using var ux = Registry.LocalMachine.OpenSubKey(UX);
        bool policy = Convert.ToInt32(au?.GetValue("NoAutoUpdate", 0)) == 1;
        bool pause = new[]
        {
            "PauseUpdatesExpiryTime",
            "PauseFeatureUpdatesEndTime",
            "PauseQualityUpdatesEndTime"
        }.All(n => DateTime.TryParse(ux?.GetValue(n)?.ToString(), out var d) && d.ToUniversalTime() > DateTime.UtcNow);
        using var os = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var edition = os?.GetValue("EditionID")?.ToString() ?? "";
        bool supportsPolicy = edition.StartsWith("Professional") || edition.StartsWith("Enterprise") || edition.StartsWith("Education");
        if (pause && !supportsPolicy)
            return "Pause configured · blocking is unverified on this Windows edition";
        return policy && pause ? "Automatic updates blocked" : policy ? "Protection incomplete · update policy disabled, pause missing" : "Automatic-update protection is not active";
    }

    public static void Block()
    {
        if (!Elevated)
            throw new UnauthorizedAccessException("Administrator access is required.");
        using var ux = Registry.LocalMachine.CreateSubKey(UX);
        using var au = Registry.LocalMachine.CreateSubKey(AU);
        ux.SetValue("FlightSettingsMaxPauseDays", 3500, RegistryValueKind.DWord);
        foreach (var name in PauseNames)
            ux.SetValue(name, name.Contains("Start") ? DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ssZ") : "2035-01-01T00:00:00Z");
        au.SetValue("NoAutoUpdate", 1, RegistryValueKind.DWord);
        au.SetValue("AUOptions", 2, RegistryValueKind.DWord);
        var marker = Path.Combine(Data, "recovery.json");
        if (File.Exists(marker))
            File.Delete(marker);
    }

    public static void Unblock()
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(Data, "recovery.json"), DateTimeOffset.UtcNow.ToString("O"));
        using var ux = Registry.LocalMachine.CreateSubKey(UX);
        using var au = Registry.LocalMachine.CreateSubKey(AU);
        foreach (var n in PauseNames)
            ux.DeleteValue(n, false);
        au.SetValue("NoAutoUpdate", 0, RegistryValueKind.DWord);
    }
}
