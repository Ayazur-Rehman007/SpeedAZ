using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using SpeedAZ.Core;
using Forms = System.Windows.Forms;

namespace SpeedAZ.App;

public partial class MainWindow : Window
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly CancellationTokenSource shutdown = new();
    private readonly Dashboard dashboard;
    private readonly Forms.NotifyIcon tray;
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly System.Drawing.Icon icon;
    private Widget? meter, widget;
    private Task<bool>? monitoring;
    private bool stopping;
    private bool closing;
    private bool explained;
    private Preferences Options => dashboard.Options;

    public MainWindow()
    {
        Preferences settings;
        try { settings = Preferences.Load(SettingsPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            settings = new();
            MessageBox.Show("Settings could not be loaded. SpeedAZ will use defaults.", "SpeedAZ");
        }

        dashboard = new(settings);
        InitializeComponent();
        AttachPlacement();
        DataContext = dashboard;
        SizeChanged += (_, _) => Chart.Height = Math.Clamp(ActualHeight - 526, 96, 440);
        using var stream = Application.GetResourceStream(new Uri("speedaz.ico", UriKind.Relative)).Stream;
        icon = new System.Drawing.Icon(stream, 32, 32);
        menu.Items.Add("Open SpeedAZ", null, (_, _) => OpenDashboard());
        var toggle = menu.Items.Add("Speed meter", null, (_, _) => ToggleMeter(this, new()));
        var pause = menu.Items.Add("Pause monitoring", null, (_, _) =>
            dashboard.Configure(Options, !dashboard.Paused));
        menu.Opening += (_, _) =>
        {
            toggle.Text = Options.Meter || Options.Widget ? "Hide speed meter" : "Show speed meter";
            pause.Text = dashboard.Paused ? "Resume monitoring" : "Pause monitoring";
        };
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Check for updates", null, async (_, _) =>
        {
            OpenSettings();
            await Dispatcher.InvokeAsync(() => UpdateCard.BringIntoView());
            await CheckAsync();
        });

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());
        tray = new Forms.NotifyIcon { Icon = icon, Text = "SpeedAZ", ContextMenuStrip = menu, Visible = true };
        SetTheme();
        tray.DoubleClick += (_, _) => OpenDashboard();
        StateChanged += (_, _) => { if (Options.MinimizeToTray && WindowState == WindowState.Minimized) Hide(); };
        Closing += OnClosing;
        SystemEvents.UserPreferenceChanged += ThemeChanged;
        dashboard.Sampled += () =>
        {
            if (IsVisible && Pages.SelectedIndex == 0) Chart.InvalidateVisual();
            meter?.RefreshPosition();
            widget?.RefreshPosition();
        };
        ModeList.ItemsSource = Enum.GetValues<Layout>();
        PositionList.ItemsSource = Enum.GetValues<Corner>();
        ThemeList.ItemsSource = new[]
        {
            new { Value = Appearance.Light, Name = "Light" },
            new { Value = Appearance.Dark, Name = "Dark" },
            new { Value = Appearance.System, Name = "Follow Windows system theme" }
        };
        SettingsGrid.SizeChanged += (_, _) =>
        {
            bool narrow = SettingsGrid.ActualWidth < 670;
            SettingsGrid.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(OverlaySettings, narrow ? 0 : 1);
            Grid.SetRow(OverlaySettings, narrow ? 1 : 0);
        };
        VersionLabel.Text = $"About SpeedAZ  ·  {Installed}";
        RetentionInput.IsEnabled = MonitorWorker.RetentionOverride == null;
        RetentionLabel.Text = MonitorWorker.RetentionOverride is int days
            ? $"SPEEDAZ_RETENTION_DAYS overrides this setting ({days} days)."
            : "Changes take effect after exiting and restarting SpeedAZ.";
        FromDate.SelectedDate = ToDate.SelectedDate = DateTime.Today;
        FromDate.DisplayDateEnd = ToDate.DisplayDateEnd = DateTime.Today;
        PeriodList.SelectionChanged += LoadReport;
        FromDate.SelectedDateChanged += LoadReport;
        ToDate.SelectedDateChanged += LoadReport;
        Editor.AddHandler(CheckBox.ClickEvent, new RoutedEventHandler((sender, args) =>
        {
            if (args.OriginalSource is CheckBox box && Editor.DataContext is Preferences)
            {
                box.GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateSource();
                SaveSwitches();
            }
        }));
        Pages.SelectionChanged += (_, e) =>
        {
            if (e.Source != Pages) return;
            if (SystemParameters.ClientAreaAnimation && Pages.SelectedContent is UIElement view)
                view.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(
                    .72, 1, TimeSpan.FromMilliseconds(140)) { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
            if (Pages.SelectedIndex == 2) Edit();
            if (Pages.SelectedIndex == 1) LoadReport();
            if (Pages.SelectedIndex == 0) Chart.InvalidateVisual();
        };
    }

    internal void Start(bool background)
    {
        if (!background) Show();
        RefreshOverlays();
        monitoring = dashboard.MonitorAsync(shutdown.Token);
        InitializeUpdates();
    }

    internal void OpenDashboard()
    {
        if (stopping) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Pages.SelectedIndex = 0;
        ClampWindow();
        Activate();
        Chart.InvalidateVisual();
    }

    internal void OpenSettings()
    {
        OpenDashboard();
        Pages.SelectedIndex = 2;
    }

    private async void OpenUpdates(object sender, RoutedEventArgs args)
    {
        OpenSettings();
        await Dispatcher.InvokeAsync(() => UpdateCard.BringIntoView());
    }

    private void OpenProject(object sender, RoutedEventArgs args)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://github.com/Ayazur-Rehman007/SpeedAZ" + ((Button)sender).Tag) { UseShellExecute = true });
        }
        catch (Win32Exception) { Notice.Text = "Could not open your browser."; }
    }

    private sealed record Choice(Guid? Id, string Name);

    private void Edit()
    {
        Editor.DataContext = null;
        var choices = dashboard.Adapters.Select(a => new Choice(a.Id, a.Label)).ToList();
        choices.Insert(0, new(null, "Automatic · Windows route"));
        if (Options.Manual is Guid id && choices.All(c => c.Id != id))
            choices.Add(new(id, "Selected adapter (offline)"));
        Networks.ItemsSource = choices;
        MonitorList.ItemsSource = Forms.Screen.AllScreens.Select(s => s.DeviceName).Prepend("Primary").ToArray();
        Editor.DataContext = Options with { Monitor = Options.Monitor == "" ? "Primary" : Options.Monitor };
        Networks.SelectedIndex = choices.FindIndex(c => c.Id == Options.Manual);
        Notice.Text = "";
    }

    private void SaveSwitches()
    {
        if (Editor.DataContext is not Preferences edit) return;
        // Do not apply partially typed targets or retention periods when a switch changes.
        Persist(Options with
        {
            StartAtLogin = edit.StartAtLogin, CloseToTray = edit.CloseToTray,
            MinimizeToTray = edit.MinimizeToTray, Meter = edit.Meter, Widget = edit.Widget,
            AutomaticUpdates = edit.AutomaticUpdates, IncludePreviews = edit.IncludePreviews,
            Topmost = edit.Topmost, Locked = edit.Locked, ShowLatency = edit.ShowLatency,
            ShowToday = edit.ShowToday, HideFullscreen = edit.HideFullscreen, Bits = edit.Bits,
            PingEnabled = edit.PingEnabled
        }, "Switches saved");
    }

    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (Editor.DataContext is not Preferences edit) return;
        edit.Target = edit.Target.Trim();
        if (!edit.Valid() || HasInvalidField(Editor))
        {
            Notice.Text = "Check the target and numeric ranges.";
            return;
        }
        if (edit.RetentionDays < Options.RetentionDays && MessageBox.Show(this,
            $"After restart, recorded days older than the last {edit.RetentionDays} days will be permanently removed. Continue?",
            "Shorten history retention", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        Persist(edit with { Manual = (Networks.SelectedItem as Choice)?.Id, X = Options.X, Y = Options.Y }, "Settings saved");
    }

    private void Persist(Preferences updated, string message)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (updated.StartAtLogin) key.SetValue("SpeedAZ", $"\"{Environment.ProcessPath}\" --background");
            else key.DeleteValue("SpeedAZ", false);
            Apply(updated);
            Notice.Text = message;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Notice.Text = "Windows could not save these preferences.";
        }
    }

    private static bool HasInvalidField(DependencyObject item)
    {
        if (Validation.GetHasError(item)) return true;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++)
            if (HasInvalidField(VisualTreeHelper.GetChild(item, i))) return true;
        return false;
    }

    private void Apply(Preferences value)
    {
        bool channelChanged = value.IncludePreviews != Options.IncludePreviews;
        bool themeChanged = value.Theme != Options.Theme;
        value.Save(SettingsPath);
        dashboard.Configure(value, dashboard.Paused);
        if (channelChanged) ResetUpdateChannel();
        if (themeChanged) SetTheme();
        RefreshOverlays();
        if (Editor.DataContext is Preferences edited)
        {
            edited.Meter = value.Meter;
            edited.Widget = value.Widget;
        }
    }

    internal void UpdateOverlay(Preferences value)
    {
        try { Apply(value); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Could not save overlay settings.", "SpeedAZ");
        }
    }

    private void ToggleMeter(object sender, RoutedEventArgs e) =>
        UpdateOverlay(Options with { Meter = !Options.Meter && !Options.Widget, Widget = false });

    private void RefreshOverlays()
    {
        if (Options.Meter) (meter ??= new Widget(this, dashboard, true)).Configure();
        else { meter?.Close(); meter = null; }
        if (Options.Widget) (widget ??= new Widget(this, dashboard, false)).Configure();
        else { widget?.Close(); widget = null; }
    }

    private void ThemeChanged(object sender, UserPreferenceChangedEventArgs args) =>
        Dispatcher.InvokeAsync(() => { if (!stopping && Options.Theme == Appearance.System) SetTheme(); });

    private bool isDark;

    private void ToggleTheme(object sender, RoutedEventArgs e)
    {
        var theme = isDark ? Appearance.Light : Appearance.Dark;
        UpdateOverlay(Options with { Theme = theme });
        if (Editor.DataContext is Preferences) ThemeList.SelectedValue = Options.Theme;
    }

    private void SetTheme()
    {
        bool dark = Options.Theme == Appearance.Dark || (Options.Theme == Appearance.System &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0);
        void Brush(string name, string night, string day)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : day));
            brush.Freeze();
            Application.Current.Resources[name] = brush;
        }
        Brush("Canvas", "#0B1220", "#F7F8FA");
        Brush("Panel", "#151F30", "#FFFFFF");
        Brush("Raised", "#1D293B", "#E8EFFB");
        Brush("Line", "#293548", "#E2E8F0");
        Brush("Ink", "#F1F5F9", "#172033");
        Brush("Muted", "#94A3B8", "#64748B");
        Brush("Down", "#2DD4BF", "#0D9488");
        Brush("Up", "#60A5FA", "#2563EB");
        Brush("Violet", "#C4B5FD", "#7C3AED");
        Brush("Connected", "#2DD4BF", "#059669");
        Brush("Warning", "#FBBF24", "#D97706");
        Brush("Error", "#FCA5A5", "#DC2626");
        Brush("DownText", "#2DD4BF", "#08776E");
        isDark = dark;
        ThemeButton.Content = dark ? "\uE706" : "\uE708";
        ThemeButton.ToolTip = dark ? "Switch to light theme" : "Switch to dark theme";
        System.Drawing.Color TrayColor(string key)
        {
            var color = ((SolidColorBrush)FindResource(key)).Color;
            return System.Drawing.Color.FromArgb(color.R, color.G, color.B);
        }
        menu.Renderer = new Forms.ToolStripProfessionalRenderer(
            new TrayColors(TrayColor("Panel"), TrayColor("Raised"), TrayColor("Line")));
        menu.ForeColor = TrayColor("Ink");
        foreach (Forms.ToolStripItem item in menu.Items) item.ForeColor = menu.ForeColor;
        Chart.InvalidateVisual();
    }


    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (closing) return;
        e.Cancel = true;
        RememberBounds();
        if (Options.CloseToTray)
        {
            Hide();
            if (!explained)
            {
                explained = true;
                tray.ShowBalloonTip(3500, "SpeedAZ is still running",
                    "Right-click the tray icon to pause monitoring or exit.", Forms.ToolTipIcon.Info);
            }
        }
        else ExitApplication();
    }

    internal async void ExitApplication() => await StopAsync();

    private async Task StopAsync(Action? install = null)
    {
        if (stopping) return;
        RememberBounds();
        bool savedSettings = true;
        stopping = true;
        updateTimer.Stop();
        operation?.Cancel();
        SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
        if (normalBounds != null)
        {
            var saved = Options with { Window = normalBounds with { Maximized = maximized } };
            try { saved.Save(SettingsPath); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                savedSettings = false;
                MessageBox.Show("Could not save window placement.", "SpeedAZ");
            }
        }
        shutdown.Cancel();
        tray.Visible = false;
        SystemEvents.UserPreferenceChanged -= ThemeChanged;
        meter?.Close();
        widget?.Close();
        await Task.Yield();
        bool savedHistory = monitoring == null || await monitoring;
        if (!savedHistory)
            MessageBox.Show("History could not be saved. Recent usage may be missing.", "SpeedAZ");
        updates.Dispose();
        shutdown.Dispose();
        tray.Dispose();
        menu.Dispose();
        icon.Dispose();
        if (install != null)
        {
            if (savedSettings && savedHistory)
            {
                try { install(); }
                catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
                {
                    MessageBox.Show("Setup did not start. Reopen SpeedAZ to retry.", "SpeedAZ");
                }
            }
            else MessageBox.Show("Update cancelled because local data could not be saved.", "SpeedAZ");
        }
        closing = true;
        Application.Current.Shutdown();
    }
}
