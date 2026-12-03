using System.IO;
using System.Security.Principal;
using System.Text.Json;
using WinUpdateGate.Windows.Deployment;
using WinUpdateGate.Windows.Policy;

namespace WinUpdateGate.Windows.Background;
public static partial class BackgroundService
{
    public static void Setup(string source, bool packageManaged = false)
    {
        if (!WindowsUpdatePolicy.Elevated)
            throw new UnauthorizedAccessException("Setup requires administrator access.");
        if (LegacyActive())
            throw new InvalidOperationException("The legacy PowerShell deployment is active. Setup stopped to avoid competing tasks. Use the documented migration procedure first.");
        if (packageManaged)
            RequireProtected();
        bool upgrading = Installed;
        var previousManifest = upgrading ? File.ReadAllText(Path.Combine(InstalledDirectory, "installed.json")) : null;
        if (upgrading)
        {
            using var manifest = JsonDocument.Parse(previousManifest!);
            if (!string.Equals(manifest.RootElement.GetProperty("User").GetString(), WindowsIdentity.GetCurrent().Name, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Run setup from the Windows administrator account that originally installed this app.");
            if (!packageManaged)
                throw new InvalidOperationException("Use the packaged installer to upgrade this installation.");
        }

        Directory.CreateDirectory(InstalledDirectory);
        Directory.CreateDirectory(WindowsUpdatePolicy.Data);
        // Restrict writes before copying any executable into an elevated task location.
        Check("icacls.exe", InstalledDirectory, "/inheritance:r", "/grant:r", "*S-1-5-18:(OI)(CI)F", "*S-1-5-32-544:(OI)(CI)F", "*S-1-5-32-545:(OI)(CI)RX");
        Check("icacls.exe", WindowsUpdatePolicy.Data, "/inheritance:r", "/grant:r", "*S-1-5-18:(OI)(CI)F", "*S-1-5-32-544:(OI)(CI)F");
        if (!packageManaged)
            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(InstalledDirectory, Path.GetFileName(file)), true);
        var rollbackPolicy = PolicySnapshot.CaptureCurrent();
        PolicySnapshot.Save();
        string exe = Path.Combine(InstalledDirectory, "WinUpdateGate.exe");
        string user = WindowsIdentity.GetCurrent().Name;
        var scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        dynamic service = scheduler;
        service.Connect();
        dynamic root = service.GetFolder("\\");
        var taskNames = new[]
        {
            WorkerTask,
            "WinUpdateGateDesktop-BootGuard",
            "WinUpdateGateDesktop-DailyPrompt"
        };
        var previousTasks = new Dictionary<string, string>();
        if (upgrading)
            foreach (var name in taskNames)
            {
                try
                {
                    previousTasks[name] = (string)root.GetTask(name).Xml;
                }
                catch (System.Runtime.InteropServices.COMException ex)when ((uint)ex.HResult == 0x80070002)
                {
                }
            }

        string promptTime = upgrading ? ReadSchedule() : "12:00";
        void Register(string name, string mode, bool system, int triggerType)
        {
            dynamic task = service.NewTask(0);
            task.RegistrationInfo.Description = "Win Update Gate desktop update control";
            task.Principal.UserId = system ? "SYSTEM" : user;
            task.Principal.LogonType = system ? 5 : 3;
            task.Principal.RunLevel = system || mode == "--worker" ? 1 : 0;
            task.Settings.MultipleInstances = 2;
            task.Settings.ExecutionTimeLimit = "PT0S";
            task.Settings.DisallowStartIfOnBatteries = false;
            task.Settings.StopIfGoingOnBatteries = false;
            task.Settings.Enabled = true;
            task.Settings.StartWhenAvailable = triggerType == 2;
            dynamic action = task.Actions.Create(0);
            action.Path = exe;
            action.Arguments = mode;
            if (triggerType != 0)
            {
                dynamic trigger = task.Triggers.Create(triggerType);
                if (triggerType == 2)
                {
                    trigger.StartBoundary = DateTime.Today.Add(TimeOnly.ParseExact(promptTime, "HH:mm").ToTimeSpan()).ToString("s");
                    trigger.DaysInterval = 1;
                }
            }

            var sid = WindowsIdentity.GetCurrent().User!.Value;
            root.RegisterTaskDefinition(name, task, 6, system ? "SYSTEM" : user, null, system ? 5 : 3, $"D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;{sid})");
        }

        try
        {
            Register(WorkerTask, "--worker", false, 0);
            Register("WinUpdateGateDesktop-BootGuard", "--boot-guard", true, 8);
            Register("WinUpdateGateDesktop-DailyPrompt", "--daily", false, 2);
            WindowsUpdatePolicy.Block();
            File.WriteAllText(Path.Combine(InstalledDirectory, "installed.json"), JsonSerializer.Serialize(new { User = user, InstalledAt = DateTimeOffset.Now, PackageManaged = packageManaged }));
            if (!packageManaged)
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
                dynamic shortcut = shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Win Update Gate.lnk"));
                shortcut.TargetPath = exe;
                shortcut.WorkingDirectory = InstalledDirectory;
                shortcut.Save();
                using var uninstall = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinUpdateGateDesktop");
                uninstall.SetValue("DisplayName", "Win Update Gate");
                uninstall.SetValue("DisplayVersion", "1.0.0");
                uninstall.SetValue("InstallLocation", InstalledDirectory);
                uninstall.SetValue("UninstallString", $"\"{exe}\" --remove");
                uninstall.SetValue("NoModify", 1);
                uninstall.SetValue("NoRepair", 1);
            }
        }
        catch
        {
            foreach (var name in new[]
            {
                WorkerTask,
                "WinUpdateGateDesktop-BootGuard",
                "WinUpdateGateDesktop-DailyPrompt"
            }

            )
                Run("schtasks.exe", "/Delete", "/TN", name, "/F");
            foreach (var pair in previousTasks)
            {
                dynamic definition = service.NewTask(0);
                definition.XmlText = pair.Value;
                root.RegisterTaskDefinition(pair.Key, definition, 6, definition.Principal.UserId, null, definition.Principal.LogonType);
            }

            if (previousManifest is not null)
                File.WriteAllText(Path.Combine(InstalledDirectory, "installed.json"), previousManifest);
            else
                File.Delete(Path.Combine(InstalledDirectory, "installed.json"));
            if (!packageManaged)
            {
                File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Win Update Gate.lnk"));
                Microsoft.Win32.Registry.LocalMachine.DeleteSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinUpdateGateDesktop", false);
            }

            PolicySnapshot.RestoreValues(rollbackPolicy);
            throw;
        }
    }

    public static bool LegacyActive()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        foreach (var name in new[]
        {
            "WU-DailyPrompt",
            "WU-BootGuard"
        }

        )
        {
            try
            {
                if ((bool)folder.GetTask(name).Enabled)
                    return true;
            }
            catch (System.Runtime.InteropServices.COMException ex)when ((uint)ex.HResult == 0x80070002)
            {
            }
        }

        return false;
    }

    public static void MigrateLegacy(string source, bool packageManaged = false)
    {
        if (!WindowsUpdatePolicy.Elevated)
            throw new UnauthorizedAccessException("Migration requires administrator access.");
        if (Installed)
            throw new InvalidOperationException("A desktop installation already exists.");
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        var names = new[]
        {
            "WU-DailyPrompt",
            "WU-BootGuard"
        };
        foreach (var name in names)
            if ((int)folder.GetTask(name).State == 4)
                throw new InvalidOperationException("Close the legacy update dialog and wait for all legacy operations to finish before migrating.");
        var legacySnapshot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinUpdateGate", "restore-point.json");
        if (!File.Exists(legacySnapshot))
            throw new InvalidOperationException("Legacy original settings snapshot is missing.");
        Directory.CreateDirectory(WindowsUpdatePolicy.Data);
        Check("icacls.exe", WindowsUpdatePolicy.Data, "/inheritance:r", "/grant:r", "*S-1-5-18:(OI)(CI)F", "*S-1-5-32-544:(OI)(CI)F");
        var backup = Path.Combine(WindowsUpdatePolicy.Data, "legacy-backup", DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ"));
        Directory.CreateDirectory(backup);
        File.Copy(legacySnapshot, Path.Combine(backup, "restore-point.json"), false);
        foreach (var name in names)
            File.WriteAllText(Path.Combine(backup, name + ".xml"), (string)folder.GetTask(name).Xml);
        if (!File.Exists(Path.Combine(WindowsUpdatePolicy.Data, "original-settings.json")))
            PolicySnapshot.ImportLegacy(legacySnapshot);
        var enabled = names.ToDictionary(n => n, n => (bool)folder.GetTask(n).Enabled);
        try
        {
            foreach (var name in names)
                folder.GetTask(name).Enabled = false;
            Setup(source, packageManaged);
        }
        catch
        {
            foreach (var name in names)
                folder.GetTask(name).Enabled = enabled[name];
            WindowsUpdatePolicy.Block();
            throw;
        }
    }

    public static void Remove()
    {
        RequireProtected();
        using var operation = new Mutex(false, @"Global\WinUpdateGateDesktopOperation");
        bool acquired;
        try
        {
            acquired = operation.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        if (!acquired)
            throw new InvalidOperationException("An update operation is active. Wait for it to finish before removing the app.");
        try
        {
            if (!File.Exists(Path.Combine(WindowsUpdatePolicy.Data, "original-settings.json")))
                throw new InvalidOperationException("Original settings snapshot is missing; removal stopped.");
            PolicySnapshot.Validate();
            Run("schtasks.exe", "/End", "/TN", WorkerTask);
            dynamic scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            scheduler.Connect();
            dynamic folder = scheduler.GetFolder("\\");
            foreach (var name in new[]
            {
                WorkerTask,
                "WinUpdateGateDesktop-BootGuard",
                "WinUpdateGateDesktop-DailyPrompt"
            }

            )
            {
                bool exists;
                try
                {
                    var task = folder.GetTask(name);
                    exists = true;
                }
                catch (System.Runtime.InteropServices.COMException ex)when ((uint)ex.HResult == 0x80070002)
                {
                    exists = false;
                }

                if (exists)
                    Check("schtasks.exe", "/Delete", "/TN", name, "/F");
            }

            PolicySnapshot.Restore();
            File.Delete(Path.Combine(InstalledDirectory, "installed.json"));
            File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Win Update Gate.lnk"));
            Microsoft.Win32.Registry.LocalMachine.DeleteSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinUpdateGateDesktop", false);
        // Leave files and logs for audit; no recursive deletion from a computed path.
        }
        finally
        {
            operation.ReleaseMutex();
        }
    }
}
