using System.Windows;
using WinUpdateGate.Core;
using WinUpdateGate.Services;
using WinUpdateGate.Views;
using WinUpdateGate.Windows.Background;
using WinUpdateGate.Windows.Policy;
using WinUpdateGate.Windows.Update;

namespace WinUpdateGate;
public partial class App : Application
{
    public static bool Preview { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Preview = e.Args.Contains("--preview");
        if (e.Args.Any(a => a is "--package-configure" or "--package-remove"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                BackgroundService.RequireProtected();
                if (e.Args.Contains("--package-remove"))
                    BackgroundService.Remove();
                else if (e.Args.Contains("--migrate-legacy") && BackgroundService.LegacyActive())
                    BackgroundService.MigrateLegacy(AppContext.BaseDirectory, true);
                else
                    BackgroundService.Setup(AppContext.BaseDirectory, true);
                try
                {
                    System.IO.File.Delete(System.IO.Path.Combine(WindowsUpdatePolicy.Data, "setup-error.txt"));
                }
                catch (System.IO.IOException)
                {
                }

                Shutdown(0);
            }
            catch (Exception ex)
            {
                try
                {
                    System.IO.Directory.CreateDirectory(WindowsUpdatePolicy.Data);
                    System.IO.File.WriteAllText(System.IO.Path.Combine(WindowsUpdatePolicy.Data, "setup-error.txt"), ex.Message);
                    System.IO.File.WriteAllText(System.IO.Path.Combine(WindowsUpdatePolicy.Data, "setup-error-details.txt"), ex.ToString());
                }
                catch
                {
                }

                Shutdown(1);
            }

            return;
        }

        if (e.Args.Contains("--remove") && System.IO.File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "unins000.exe")))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(AppContext.BaseDirectory, "unins000.exe")) { UseShellExecute = true });
            Shutdown();
            return;
        }

        if (e.Args.Contains("--remove") && !WindowsUpdatePolicy.Elevated)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--remove") { UseShellExecute = true, Verb = "runas" });
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Win Update Gate");
            }

            Shutdown();
            return;
        }

        if (e.Args.Length == 2 && e.Args[0] == "--scan-report")
        {
            // Explicit diagnostic scan; never invokes download or installation.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var result = await Task.Run(() => WindowsUpdateEngine.Execute(new("scan")));
            System.IO.File.WriteAllText(e.Args[1], System.Text.Json.JsonSerializer.Serialize(result, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            Shutdown(result.Success ? 0 : 1);
            return;
        }

        if (e.Args.Any(a => a is "--worker" or "--boot-guard" or "--setup" or "--remove" or "--migrate-legacy"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                if (e.Args.Contains("--worker"))
                    await BackgroundService.Worker();
                else if (e.Args.Contains("--boot-guard"))
                {
                    BackgroundService.RequireProtected();
                    WindowsUpdatePolicy.Block();
                }
                else if (e.Args.Contains("--migrate-legacy"))
                {
                    BackgroundService.MigrateLegacy(AppContext.BaseDirectory);
                    MessageBox.Show("Legacy deployment migrated. Original tasks and settings preserved in the protected backup.");
                }
                else if (e.Args.Contains("--setup"))
                {
                    BackgroundService.Setup(AppContext.BaseDirectory);
                    MessageBox.Show("Background access installed.");
                }
                else
                {
                    BackgroundService.Remove();
                    MessageBox.Show("Tasks removed and original settings restored. Files and logs retained.");
                }
            }
            catch (Exception ex)
            {
                if (!e.Args.Contains("--worker") && !e.Args.Contains("--boot-guard"))
                    MessageBox.Show(ex.Message, "Win Update Gate");
                Shutdown(1);
                return;
            }

            Shutdown();
            return;
        }

        ThemeMode = ThemeMode.System;
        if (Preferences.Load().NeedsDisclaimer && !e.Args.Contains("--capture"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (new DisclaimerWindow().ShowDialog() != true)
            {
                Shutdown();
                return;
            }

            ShutdownMode = ShutdownMode.OnLastWindowClose;
        }

        Reply? dailyResult = null;
        if (e.Args.Contains("--daily"))
        {
            dailyResult = await BackgroundService.Call(new("scan"));
            if (!dailyResult.Success || dailyResult.Updates?.Count == 0)
            {
                Shutdown();
                return;
            }
        }

        var window = new MainWindow();
        if (dailyResult?.Updates is not null)
            window.Loaded += (_, _) => window.LoadRows(dailyResult.Updates, dailyResult.Message);
        if (Preview && e.Args.Contains("--dark"))
            window.Loaded += (_, _) => window.ApplyTheme("Dark");
        if (Preview && e.Args.Contains("--light"))
            window.Loaded += (_, _) => window.ApplyTheme("Light");
        if (Preview && e.Args.Contains("--settings"))
            window.Loaded += (_, _) => window.ShowPreviewPage("settings");
        if (e.Args.Contains("--capture"))
        {
            // Keep documentation captures off the user's desktop and taskbar.
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -32000;
            window.Top = -32000;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
        }
        if (e.Args.Contains("--capture"))
            window.ContentRendered += async (_, _) =>
            {
                await Task.Delay(300);
                var output = e.Args.Last();
                var content = (FrameworkElement)window.Content;
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(content);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using (var stream = System.IO.File.Create(output))
                    encoder.Save(stream);
                window.Close();
            };
        window.Show();
    }
}
