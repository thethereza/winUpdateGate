using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using WinUpdateGate.Core;
using static WinUpdateGate.Windows.Policy.WindowsUpdatePolicy;

namespace WinUpdateGate.Windows.Update;
public static class WindowsUpdateEngine
{
    static object NewCom(string name) => Activator.CreateInstance(Type.GetTypeFromProgID(name) ?? throw new InvalidOperationException("Windows Update is unavailable."))!;
    static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
            Marshal.FinalReleaseComObject(value);
    }

    public static Reply Execute(Request request, Action<string>? progress = null)
    {
        if (request.Version != 1)
            return new(false, "Unsupported protocol version. Update the desktop and installed worker together.");
        if (!new[]
        {
            "scan",
            "hidden",
            "history",
            "operations",
            "install",
            "hide",
            "restore",
            "block",
            "unblock"
        }.Contains(request.Operation))
            return new(false, "Unknown operation.");
        using var gate = new Mutex(false, @"Global\WinUpdateGateDesktopOperation");
        bool acquired = false;
        try
        {
            try
            {
                acquired = gate.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
                return new(false, "Another operation is running. Wait for it to finish.");
            Reply result;
            if (request.Operation == "block")
            {
                Block();
                result = new(true, "Automatic-update protection restored.");
            }
            else if (request.Operation == "unblock")
            {
                Unblock();
                result = new(true, "Updates unblocked until you restore protection or restart.");
            }
            else if (request.Operation == "history")
                result = History();
            else if (request.Operation == "operations")
                result = OperationHistory();
            else if (request.Operation is "scan" or "hidden")
                result = Search(request.Operation == "hidden", null, progress);
            else
                result = Search(false, request, progress);
            Log(request.Operation, result.Message);
            return result;
        }
        catch (Exception e)
        {
            Log(request.Operation, e.Message);
            return new(false, e.Message);
        }
        finally
        {
            if (acquired)
                gate.ReleaseMutex();
        }
    }

    static Reply Search(bool hidden, Request? action, Action<string>? progress)
    {
        object? sessionObject = null, searchObject = null, resultObject = null;
        bool restoreBlock = false;
        bool localHiddenSearch = hidden && action is null;
        try
        {
            using var os = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var edition = os?.GetValue("EditionID")?.ToString() ?? "";
            if (!localHiddenSearch && Elevated && (edition.StartsWith("Professional") || edition.StartsWith("Enterprise") || edition.StartsWith("Education")))
            {
                Directory.CreateDirectory(Data);
                File.WriteAllText(Path.Combine(Data, "recovery.json"), "Scan in progress");
                restoreBlock = true;
                using var au = Registry.LocalMachine.CreateSubKey(AU);
                au.SetValue("NoAutoUpdate", 1, RegistryValueKind.DWord);
                using var ux = Registry.LocalMachine.CreateSubKey(UX);
                foreach (var n in PauseNames)
                    ux.DeleteValue(n, false);
            }

            progress?.Invoke(localHiddenSearch ? "Reading hidden updates from this computer…" : "Scanning Microsoft Update…");
            sessionObject = NewCom("Microsoft.Update.Session");
            dynamic session = sessionObject;
            session.ClientApplicationID = "WinUpdateGateDesktop";
            searchObject = session.CreateUpdateSearcher();
            dynamic search = searchObject;
            search.Online = !localHiddenSearch;
            search.IncludePotentiallySupersededUpdates = hidden || action?.Operation == "restore";
            resultObject = search.Search(action is null ? $"IsInstalled=0 and IsHidden={(hidden ? 1 : 0)}" : "(IsInstalled=0 and IsHidden=0) or (IsInstalled=0 and IsHidden=1)");
            dynamic result = resultObject;
            if ((int)result.ResultCode != 2)
                throw new InvalidOperationException($"Scan did not complete successfully (code {result.ResultCode}).");
            var rows = new List<UpdateRow>();
            var chosen = new List<object>();
            for (int i = 0; i < (int)result.Updates.Count; i++)
            {
                dynamic u = result.Updates.Item(i);
                if (string.IsNullOrWhiteSpace((string)u.Title))
                {
                    Release(u);
                    continue;
                }

                var row = new UpdateRow
                {
                    Id = (string)u.Identity.UpdateID,
                    Revision = (int)u.Identity.RevisionNumber,
                    Title = (string)u.Title,
                    Category = Classify(u),
                    Size = (bool)u.IsDownloaded ? "Cached" : FormatSize((decimal)u.MaxDownloadSize),
                    Hidden = (bool)u.IsHidden,
                    State = (bool)u.IsHidden ? "Hidden" : (bool)u.IsDownloaded ? "Downloaded" : "Available"
                };
                rows.Add(row);
                if (action?.Updates?.Any(x => x.Id == row.Id && x.Revision == row.Revision) == true)
                    chosen.Add(u);
                else
                    Release(u);
            }

            if (action is null)
                return new(true, $"{rows.Count} {(hidden ? "hidden" : "available")} update(s).", rows);
            try
            {
                UpdateSelection.Validate(action.Updates, rows);
                if (chosen.Count != action.Updates!.Count)
                    return new(false, "The selection changed or an update is already installed. Refresh the list before continuing.");
                if (action.Operation is "hide" or "restore")
                {
                    foreach (dynamic u in chosen)
                        u.IsHidden = action.Operation == "hide";
                    return new(true, action.Operation == "hide" ? "Selected updates hidden." : "Selected updates restored.");
                }

                if (restoreBlock)
                {
                    Block();
                    restoreBlock = false;
                }

                if (action.AllowUnblock)
                {
                    Unblock();
                    restoreBlock = true;
                }

                object? collObject = null, dlObject = null, installerObject = null;
                try
                {
                    collObject = NewCom("Microsoft.Update.UpdateColl");
                    dynamic coll = collObject;
                    foreach (dynamic u in chosen)
                    {
                        if ((bool)u.IsHidden)
                            u.IsHidden = false;
                        if (!(bool)u.EulaAccepted)
                            u.AcceptEula();
                        coll.Add(u);
                    }

                    progress?.Invoke("Downloading selected updates…");
                    dlObject = session.CreateUpdateDownloader();
                    dynamic dl = dlObject;
                    dl.Updates = coll;
                    dynamic download = dl.Download();
                    if ((int)download.ResultCode != 2)
                        throw new InvalidOperationException($"Download failed or partially completed (code {download.ResultCode}). Refresh before retrying.");
                    progress?.Invoke("Installing selected updates…");
                    installerObject = session.CreateUpdateInstaller();
                    dynamic installer = installerObject;
                    installer.Updates = coll;
                    dynamic install;
                    try
                    {
                        install = installer.Install();
                    }
                    catch (COMException ex)
                    {
                        return new(false, $"Windows rejected installation: {ex.Message} (0x{ex.HResult:X8}).", CanRetryUnblocked: !action.AllowUnblock);
                    }

                    var lines = new List<string>();
                    bool success = true;
                    for (int i = 0; i < chosen.Count; i++)
                    {
                        int rc = (int)install.GetUpdateResult(i).ResultCode;
                        dynamic u = chosen[i];
                        lines.Add($"{u.Title}: result {rc}");
                        if (rc != 2)
                            success = false;
                    }

                    return new(success, string.Join(Environment.NewLine, lines) + ((bool)install.RebootRequired ? "\nA restart is required." : ""), CanRetryUnblocked: !success && !action.AllowUnblock);
                }
                finally
                {
                    Release(installerObject);
                    Release(dlObject);
                    Release(collObject);
                    if (action.AllowUnblock)
                        Block();
                }
            }
            finally
            {
                foreach (var u in chosen)
                    Release(u);
            }
        }
        finally
        {
            try
            {
                if (restoreBlock)
                    Block();
            }
            finally
            {
                Release(resultObject);
                Release(searchObject);
                Release(sessionObject);
            }
        }
    }

    public static string FormatSize(decimal bytes) => bytes < 1024 ? $"{bytes:0} B" : bytes < 1048576 ? $"{bytes / 1024:0.#} KB" : bytes < 1073741824 ? $"{bytes / 1048576:0.#} MB" : $"{bytes / 1073741824:0.#} GB";
    static string Classify(dynamic update)
    {
        if ((int)update.Type == 2)
            return "Driver";
        for (int i = 0; i < (int)update.Categories.Count; i++)
        {
            dynamic category = update.Categories.Item(i);
            try
            {
                if (string.Equals((string)category.CategoryID, "0fa1201d-4330-4fa8-8ae9-b877473b6441", StringComparison.OrdinalIgnoreCase))
                    return "Security";
            }
            finally
            {
                Release(category);
            }
        }

        return "Software";
    }

    static Reply OperationHistory()
    {
        var path = Path.Combine(Data, "operations.log");
        var rows = File.Exists(path) ? File.ReadLines(path).TakeLast(200).Reverse().Select(line => new UpdateRow { Title = line, Category = "Application", State = "Recorded" }).ToList() : [];
        return new(true, $"{rows.Count} application log entries.", rows);
    }

    static Reply History()
    {
        object? sessionObject = null, searchObject = null;
        try
        {
            sessionObject = NewCom("Microsoft.Update.Session");
            dynamic session = sessionObject;
            searchObject = session.CreateUpdateSearcher();
            dynamic search = searchObject;
            int count = Math.Min((int)search.GetTotalHistoryCount(), 200);
            var rows = new List<UpdateRow>();
            if (count > 0)
            {
                dynamic history = search.QueryHistory(0, count);
                for (int i = 0; i < count; i++)
                {
                    dynamic h = history.Item(i);
                    rows.Add(new() { Title = (string)h.Title, Category = "History", Size = ((DateTime)h.Date).ToShortDateString(), State = ((int)h.ResultCode) switch
                    {
                        2 => "Succeeded",
                        3 => "Partial success",
                        4 => "Failed",
                        5 => "Aborted",
                        _ => "Other"
                    } });
                    Release(h);
                }

                Release(history);
            }

            return new(true, $"{rows.Count} Windows Update history entries.", rows);
        }
        finally
        {
            Release(searchObject);
            Release(sessionObject);
        }
    }

    static void Log(string operation, string message)
    {
        try
        {
            Directory.CreateDirectory(Data);
            File.AppendAllText(Path.Combine(Data, "operations.log"), $"{DateTimeOffset.Now:O} [{operation}] {message}\n");
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
