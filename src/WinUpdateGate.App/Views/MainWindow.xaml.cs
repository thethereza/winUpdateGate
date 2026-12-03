using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using WinUpdateGate.Core;
using WinUpdateGate.Services;
using WinUpdateGate.ViewModels;
using WinUpdateGate.Windows.Background;
using WinUpdateGate.Windows.Policy;

namespace WinUpdateGate.Views;
public partial class MainWindow : Window
{
    readonly UpdatesViewModel viewModel = new(false);
    List<UpdateRow> rows => viewModel.Rows;

    bool busy;
    int page;
    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyTheme(Preferences.Load().Theme);
        ScheduleHour.ItemsSource = Enumerable.Range(1, 12);
        ScheduleMinute.ItemsSource = Enumerable.Range(0, 12).Select(i => (i * 5).ToString("00")).ToArray();
        SchedulePeriod.ItemsSource = new[] { "AM", "PM" };
        var promptTime = DailyPromptTime.From24Hour(App.Preview ? "12:00" : BackgroundService.ReadSchedule());
        ScheduleHour.SelectedItem = promptTime.Hour;
        ScheduleMinute.SelectedItem = promptTime.Minute.ToString("00");
        SchedulePeriod.SelectedItem = promptTime.Period;
        var version = typeof(App).Assembly.GetName().Version;
        VersionLabel.Text = $"Version {version?.Major}.{version?.Minor}.{version?.Build}" + (App.Preview ? " · Preview" : "");
        UpdateProtection();
        if (App.Preview)
        {
            rows.AddRange(Samples().Where(x => !x.Hidden));
            Refresh();
            Status.Text = "Preview · sample updates, no system changes";
        }
        else
        {
            Status.Text = BackgroundService.Installed ? "Ready to scan this computer." : "Run Setup to enable background access. Preview mode is available without installation.";
        }
    }

    static List<UpdateRow> Samples() => UpdatesViewModel.Samples();
    internal void ShowPreviewPage(string name)
    {
        if (App.Preview && name == "settings")
            Navigation.SelectedIndex = 3;
    }

    void OpenRepositoryClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(ProjectLinks.Repository) { UseShellExecute = true });
        }
        catch (Exception ex)when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Status.Text = "Could not open the repository: " + ex.Message;
        }
    }

    internal void LoadRows(List<UpdateRow> updates, string message)
    {
        rows.Clear();
        rows.AddRange(updates);
        Status.Text = message;
        Refresh();
    }

    void UpdateProtection()
    {
        if (App.Preview)
        {
            Protection.Text = "Automatic updates blocked";
            RestartNotice.Text = "Restart pending · further installation is allowed, but Windows may require a restart first.";
            return;
        }

        Protection.Text = WindowsUpdatePolicy.ProtectionStatus();
        RestartNotice.Text = WindowsUpdatePolicy.RebootPending ? "Restart pending · further installation is allowed, but Windows may require a restart first." : "";
    }

    void Refresh()
    {
        if (UpdatesGrid is null)
            return;
        var text = SearchBox?.Text ?? "";
        viewModel.ApplyFilter(text, (CategoryFilter?.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "All categories");
        foreach (var row in rows)
        {
            row.PropertyChanged -= RowChanged;
            row.PropertyChanged += RowChanged;
        }

        UpdatesGrid.ItemsSource = viewModel.Items;
        Footer.Text = viewModel.Items.Count == 0 ? (rows.Count == 0 ? "No updates to display." : "No updates match your filters.") : $"{rows.Count(x => x.Selected)} selected · {viewModel.Items.Count} shown";
        if (page == 3)
            Footer.Text = "Updates are installed only when you select them.";
        UpdateSelectAll();
    }

    async Task<Reply> Run(Request request)
    {
        if (busy)
            return new(false, "An operation is already running.");
        if (App.Preview)
            return new(true, "Preview · no changes made", Samples().Where(x => page == 1 ? x.Hidden : !x.Hidden).ToList());
        busy = true;
        BusyIndicator.IsIndeterminate = true;
        BusyIndicator.Visibility = Visibility.Visible;
        Navigation.IsEnabled = false;
        SettingsPanel.IsEnabled = false;
        HistorySource.IsEnabled = false;
        Footer.Text = "Operation in progress…";
        UpdateSelectAll();
        ScanButton.IsEnabled = false;
        InstallButton.IsEnabled = false;
        HideButton.IsEnabled = false;
        try
        {
            Status.Text = "Connecting to background worker…";
            var r = await BackgroundService.Call(request, p => Dispatcher.Invoke(() => Status.Text = p));
            Status.Text = r.Success && (request.Operation is "scan" or "hidden") ? $"Last checked {DateTime.Now:g} · {r.Message.Split((char)10)[0]}" : r.Message.Split((char)10)[0];
            UpdateProtection();
            return r;
        }
        finally
        {
            busy = false;
            BusyIndicator.IsIndeterminate = false;
            BusyIndicator.Visibility = Visibility.Collapsed;
            Navigation.IsEnabled = true;
            SettingsPanel.IsEnabled = true;
            HistorySource.IsEnabled = true;
            ScanButton.IsEnabled = true;
            InstallButton.IsEnabled = page < 2;
            HideButton.IsEnabled = page < 2;
            Refresh();
            UpdateSelectAll();
        }
    }

    async Task LoadPage()
    {
        var r = await Run(new(page == 1 ? "hidden" : page == 2 ? (HistorySource.SelectedIndex == 1 ? "operations" : "history") : "scan"));
        if (r.Success && r.Updates is not null)
        {
            rows.Clear();
            rows.AddRange(r.Updates);
            Refresh();
        }
        else if (!r.Success)
            Footer.Text = "Scan failed · previous results retained.";
    }

    async void ScanClick(object sender, RoutedEventArgs e)
    {
        if (page == 3)
        {
            UpdateProtection();
            return;
        }

        await LoadPage();
    }

    async void Navigate(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (SettingsPanel is null)
            return;
        page = Navigation.SelectedIndex;
        PageTitle.Text = new[]
        {
            "Updates",
            "Hidden updates",
            "History",
            "Settings"
        }[page];
        SettingsPanel.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
        PageSubtitle.Visibility = page == 3 ? Visibility.Collapsed : Visibility.Visible;
        UpdateActions.Visibility = page == 3 ? Visibility.Collapsed : Visibility.Visible;
        StatusCard.Padding = new Thickness(page == 3 ? 12 : 20);
        StatusCard.Margin = new Thickness(0, page == 3 ? 12 : 0, 0, page == 3 ? 12 : 16);
        RestartNotice.Visibility = page == 3 ? Visibility.Collapsed : Visibility.Visible;
        UpdatesGrid.Visibility = page == 3 ? Visibility.Collapsed : Visibility.Visible;
        FilterPanel.Visibility = page == 3 ? Visibility.Collapsed : Visibility.Visible;
        CategoryFilter.Visibility = page < 2 ? Visibility.Visible : Visibility.Collapsed;
        HistorySource.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
        HideButton.Content = page == 1 ? "Restore selected" : "Hide selected";
        ScanButton.Content = page == 1 ? "Refresh hidden updates" : page == 2 ? "Refresh history" : page == 3 ? "Refresh status" : "Check for updates";
        InstallButton.IsEnabled = page < 2;
        HideButton.IsEnabled = page < 2;
        UpdateSelectAll();
        rows.Clear();
        Refresh();
        if (IsLoaded && page < 3)
            await LoadPage();
    }

    void FilterChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => Refresh();
    void CategoryChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => Refresh();
    async void HistoryChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (IsLoaded && page == 2)
            await LoadPage();
    }

    void RowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Footer.Text = $"{rows.Count(x => x.Selected)} selected · {viewModel.Items.Count} shown";
        UpdateSelectAll();
    }

    void SystemClick(object sender, RoutedEventArgs e)
    {
        ApplyTheme("System");
        (Preferences.Load()with
        {
            Theme = "System"
        }

        ).Save();
    }

    internal void ApplyTheme(string theme)
    {
        if (SystemParameters.HighContrast)
        {
            Resources["Surface"] = SystemColors.WindowBrush;
            Resources["Card"] = SystemColors.WindowBrush;
            Resources["Ink"] = SystemColors.WindowTextBrush;
            Resources["Muted"] = SystemColors.WindowTextBrush;
            Resources["Warning"] = SystemColors.WindowTextBrush;
            return;
        }

        bool dark = theme == "Dark";
        if (theme == "System")
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            dark = Convert.ToInt32(key?.GetValue("AppsUseLightTheme", 1)) == 0;
        }

        SetTheme(dark);
    }

    List<UpdateRow> Selection()
    {
        UpdatesGrid.CommitEdit();
        UpdatesGrid.CommitEdit();
        return rows.Where(x => x.Selected).ToList();
    }

    async void HideClick(object sender, RoutedEventArgs e)
    {
        var selected = Selection();
        if (selected.Count == 0)
            return;
        if (MessageBox.Show(this, $"{(page == 1 ? "Restore" : "Hide")} {selected.Count} selected update(s)?", "Win Update Gate", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;
        var r = await Run(new(page == 1 ? "restore" : "hide", selected));
        if (r.Success)
            await LoadPage();
    }

    async void InstallClick(object sender, RoutedEventArgs e)
    {
        var selected = Selection();
        if (selected.Count == 0)
            return;
        if (MessageBox.Show(this, $"Install {selected.Count} updates? Installation accepts their license terms. Windows may require a restart; this app will not restart automatically.", "Install updates", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;
        var r = await Run(new("install", selected));
        if (!r.Success && r.CanRetryUnblocked && MessageBox.Show(this, r.Message + "\n\nRetry with automatic-update protection temporarily removed? Windows automation may operate during this window. Protection will be restored afterward.", "Installation failed", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            r = await Run(new("install", selected, true));
        MessageBox.Show(this, r.Message, "Installation result");
        if (r.Success)
            await LoadPage();
    }

    async void BlockClick(object sender, RoutedEventArgs e) => await Run(new("block"));
    async void UnblockClick(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Allow automatic updates until protection is restored or Windows restarts?", "Temporarily unblock", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            await Run(new("unblock"));
    }

    void RestartClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true });
            Status.Text = "Opened Windows Update settings. No restart was requested.";
        }
        catch (Exception ex)when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Status.Text = "Could not open Windows Update settings: " + ex.Message;
        }
    }

    void UpdateSelectAll()
    {
        if (SelectAllBox is null || selectingAll)
            return;
        updatingSelectAll = true;
        try
        {
            SelectAllBox.Visibility = page < 2 ? Visibility.Visible : Visibility.Collapsed;
            SelectAllBox.IsEnabled = !busy && page < 2 && viewModel.Items.Count > 0;
            SelectAllBox.IsChecked = viewModel.VisibleSelectionState;
        }
        finally
        {
            updatingSelectAll = false;
        }
    }

    bool updatingSelectAll, selectingAll;
    void SelectAllChanged(object sender, RoutedEventArgs e)
    {
        if (updatingSelectAll || SelectAllBox is null || busy)
            return;
        selectingAll = true;
        try
        {
            UpdatesGrid.CommitEdit();
            UpdatesGrid.CommitEdit();
            viewModel.SetVisibleSelection(SelectAllBox.IsChecked == true);
        }
        finally
        {
            selectingAll = false;
            UpdateSelectAll();
        }
    }

    void DetailsClick(object sender, RoutedEventArgs e)
    {
        if (UpdatesGrid.SelectedItem is UpdateRow r)
            Process.Start(new ProcessStartInfo("https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(r.Title)) { UseShellExecute = true });
    }

    async void ScheduleClick(object sender, RoutedEventArgs e)
    {
        var time = new DailyPromptTime((int)ScheduleHour.SelectedItem, int.Parse((string)ScheduleMinute.SelectedItem), (string)SchedulePeriod.SelectedItem);
        await Run(new("schedule", Time: time.To24Hour()));
    }
    void LightClick(object sender, RoutedEventArgs e)
    {
        ApplyTheme("Light");
        (Preferences.Load()with
        {
            Theme = "Light"
        }

        ).Save();
    }

    void DarkClick(object sender, RoutedEventArgs e)
    {
        ApplyTheme("Dark");
        (Preferences.Load()with
        {
            Theme = "Dark"
        }

        ).Save();
    }

    void SetTheme(bool dark)
    {
        Resources["Warning"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? "#FFBD66" : "#A65D00"));
        Application.Current.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
        foreach (var i in new[]
        {
            ("Surface", dark ? "#15191F" : "#F4F6F9"),
            ("Card", dark ? "#202630" : "#FFFFFF"),
            ("Ink", dark ? "#F0F3F9" : "#202938"),
            ("Muted", dark ? "#AFBDD1" : "#657387")
        }

        )
            Resources[i.Item1] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(i.Item2));
    }

    void ExportClick(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.SaveFileDialog
        {
            FileName = "WinUpdateGate-diagnostics.txt",
            Filter = "Text files|*.txt"
        };
        if (d.ShowDialog(this) == true)
            File.WriteAllText(d.FileName, $"{DateTimeOffset.Now:O}\n{WindowsUpdatePolicy.ProtectionStatus()}\nRestart pending: {WindowsUpdatePolicy.RebootPending}\n{Status.Text}\n" + string.Join("\n", rows.Select(x => $"{x.Id} r{x.Revision} {x.Title} {x.State}")));
    }
}
