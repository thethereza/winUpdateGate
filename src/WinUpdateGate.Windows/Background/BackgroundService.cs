using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using WinUpdateGate.Core;
using WinUpdateGate.Windows.Policy;
using WinUpdateGate.Windows.Update;

namespace WinUpdateGate.Windows.Background;
public static partial class BackgroundService
{
    public const string WorkerTask = "WinUpdateGateDesktop-Worker";
    public static string InstalledDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WinUpdateGateDesktop");
    static string Pipe => "WinUpdateGateDesktop-" + WindowsIdentity.GetCurrent().User!.Value;
    public static bool Installed => File.Exists(Path.Combine(InstalledDirectory, "installed.json"));

    public static async Task<Reply> Call(Request request, Action<string>? progress = null)
    {
        if (!Installed)
        {
            if (request.Operation == "history")
                return await Task.Run(() => WindowsUpdateEngine.Execute(request));
            return new(false, "Background access is not configured. Run the installer again to complete setup. Preview mode provides sample data only.");
        }

        try
        {
            using var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
            var connecting = Stopwatch.StartNew();
            while (!pipe.IsConnected)
            {
                // Task Scheduler can still consider the previous worker running
                // after its reply. Retry activation once that process has exited.
                if (Run("schtasks.exe", "/Run", "/TN", WorkerTask) != 0)
                    return new(false, "Could not start the background worker. Check the installed task configuration.");
                try
                {
                    await pipe.ConnectAsync(1000);
                }
                catch (TimeoutException) when (connecting.Elapsed < TimeSpan.FromSeconds(15))
                {
                }
            }
            using var reader = new StreamReader(pipe);
            using var writer = new StreamWriter(pipe)
            {
                AutoFlush = true
            };
            await writer.WriteLineAsync(JsonSerializer.Serialize(request));
            while (await reader.ReadLineAsync()is string line)
            {
                var msg = JsonSerializer.Deserialize<WireMessage>(line)!;
                if (msg.Result is not null)
                    return msg.Result;
                if (msg.Progress is not null)
                    progress?.Invoke(msg.Progress);
            }

            return new(false, "The background worker disconnected. Check protection status before retrying.");
        }
        catch (Exception e)
        {
            return new(false, e.Message);
        }
    }

    public sealed record WireMessage(string? Progress = null, Reply? Result = null);
    public static async Task Worker()
    {
        RequireProtected();
        using var gate = new Semaphore(1, 1, @"Local\WinUpdateGateDesktopWorker");
        if (!gate.WaitOne(0))
            return;
        try
        {
            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
            using var pipe = NamedPipeServerStreamAcl.Create(Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await pipe.WaitForConnectionAsync(timeout.Token);
            using var reader = new StreamReader(pipe);
            using var writer = new StreamWriter(pipe)
            {
                AutoFlush = true
            };
            var line = await reader.ReadLineAsync();
            if (line is null || line.Length > 262144)
                return;
            var request = JsonSerializer.Deserialize<Request>(line)!;
            if (request.Updates?.Count > 500)
                throw new InvalidOperationException("Too many updates selected.");
            void Send(WireMessage message)
            {
                try
                {
                    writer.WriteLine(JsonSerializer.Serialize(message));
                }
                catch (IOException)
                {
                }
            }

            var reply = request.Version != 1 ? new Reply(false, "Unsupported protocol version.") : request.Operation == "schedule" ? ChangeSchedule(request.Time) : WindowsUpdateEngine.Execute(request, p => Send(new(p)));
            Send(new(Result: reply));
        }
        finally
        {
            gate.Release();
        }
    }

    public static void RequireProtected()
    {
        if (!WindowsUpdatePolicy.Elevated || !Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\').Equals(InstalledDirectory, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Background operations require the protected installed copy and administrator access.");
    }

    static Reply ChangeSchedule(string? time)
    {
        if (!TimeOnly.TryParseExact(time, "HH:mm", out var parsed))
            return new(false, "Enter a time in 24-hour HH:mm format.");
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        dynamic task = folder.GetTask("WinUpdateGateDesktop-DailyPrompt").Definition;
        task.Triggers.Item(1).StartBoundary = DateTime.Today.Add(parsed.ToTimeSpan()).ToString("s");
        string user = WindowsIdentity.GetCurrent().Name;
        folder.RegisterTaskDefinition("WinUpdateGateDesktop-DailyPrompt", task, 6, user, null, 3, $"D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;{WindowsIdentity.GetCurrent().User!.Value})");
        return new(true, $"Daily prompt scheduled for {parsed:HH:mm}.");
    }

    public static string ReadSchedule()
    {
        if (!Installed)
            return "12:00";
        try
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            service.Connect();
            string boundary = service.GetFolder("\\").GetTask("WinUpdateGateDesktop-DailyPrompt").Definition.Triggers.Item(1).StartBoundary;
            return DateTime.Parse(boundary).ToString("HH:mm");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException || (uint)ex.HResult == 0x80070002)
        {
            return "12:00";
        }
    }

    static void Check(string exe, params string[] args)
    {
        if (Run(exe, args) != 0)
            throw new InvalidOperationException($"{exe} failed.");
    }

    public static int Run(string exe, params string[] args)
    {
        using var p = new Process
        {
            StartInfo = new(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        foreach (var a in args)
            p.StartInfo.ArgumentList.Add(a);
        p.Start();
        p.WaitForExit();
        return p.ExitCode;
    }
}
