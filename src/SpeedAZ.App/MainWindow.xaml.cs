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
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpeedAZ", "settings.json");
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
        SetTheme();
        InitializeComponent();
        DataContext = dashboard;
        SizeChanged += (_, _) => Chart.Height = Math.Clamp(ActualHeight - 710, 72, 320);
        using var stream = Application.GetResourceStream(new Uri("speedaz.ico", UriKind.Relative)).Stream;
        icon = new System.Drawing.Icon(stream, 32, 32);
        menu.Items.Add("Open SpeedAZ", null, (_, _) => OpenDashboard());
        var toggle = menu.Items.Add("Speed meter", null, (_, _) => ToggleMeter(this, new()));
        var pause = menu.Items.Add("Pause monitoring", null, (_, _) =>
            dashboard.Configure(Options, !dashboard.Paused));
        menu.Opening += (_, _) =>
        {
            toggle.Text = Options.Meter ? "Hide speed meter" : "Show speed meter";
            pause.Text = dashboard.Paused ? "Resume monitoring" : "Pause monitoring";
        };
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("About SpeedAZ", null, (_, _) => About(this, new()));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());
        tray = new Forms.NotifyIcon { Icon = icon, Text = "SpeedAZ", ContextMenuStrip = menu, Visible = true };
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
        ThemeList.ItemsSource = Enum.GetValues<Appearance>();
        Pages.SelectionChanged += (_, e) =>
        {
            if (e.Source != Pages) return;
            if (Pages.SelectedIndex == 3) Edit();
            if (Pages.SelectedIndex == 0) Chart.InvalidateVisual();
        };
    }

    internal void Start(bool background)
    {
        if (!background) Show();
        RefreshOverlays();
        monitoring = dashboard.MonitorAsync(shutdown.Token);
    }

    internal void OpenDashboard()
    {
        if (stopping) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Pages.SelectedIndex = 0;
        Activate();
        Chart.InvalidateVisual();
    }

    internal void OpenSettings()
    {
        OpenDashboard();
        Pages.SelectedIndex = 3;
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

    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (Editor.DataContext is not Preferences edit) return;
        edit.Target = edit.Target.Trim();
        if (!edit.Valid() || HasInvalidField(Editor))
        {
            Notice.Text = "Check the target and numeric ranges.";
            return;
        }
        var updated = edit with { Manual = (Networks.SelectedItem as Choice)?.Id, X = Options.X, Y = Options.Y };
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (updated.StartAtLogin) key.SetValue("SpeedAZ", $"\"{Environment.ProcessPath}\" --background");
            else key.DeleteValue("SpeedAZ", false);
            Apply(updated);
            Notice.Text = "Settings saved";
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
        value.Save(SettingsPath);
        dashboard.Configure(value, dashboard.Paused);
        SetTheme();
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
        UpdateOverlay(Options with { Meter = !Options.Meter });

    private void RefreshOverlays()
    {
        if (Options.Meter) (meter ??= new Widget(this, dashboard, true)).Configure();
        else { meter?.Close(); meter = null; }
        if (Options.Widget) (widget ??= new Widget(this, dashboard, false)).Configure();
        else { widget?.Close(); widget = null; }
    }

    private void ThemeChanged(object sender, UserPreferenceChangedEventArgs args) =>
        Dispatcher.InvokeAsync(() => { if (!stopping && Options.Theme == Appearance.System) SetTheme(); });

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
        Brush("Canvas", "#091224", "#F1F5FB");
        Brush("Panel", "#111E34", "#FFFFFF");
        Brush("Raised", "#203450", "#DCE8F8");
        Brush("Line", "#243751", "#D5E0F0");
        Brush("Ink", "#F3F7FF", "#102441");
        Brush("Muted", "#A6BBD5", "#50647D");
        Brush("Down", "#42E6C0", "#006D5A");
        Brush("Up", "#69ACFF", "#135DBA");
        Brush("Violet", "#C6A5FF", "#7040AA");
        if (IsInitialized) Chart.InvalidateVisual();
    }

    private void About(object sender, RoutedEventArgs args)
    {
        var about = new Window
        {
            Title = "About SpeedAZ", Icon = Icon, Width = 390, Height = 305,
            Background = Background, Foreground = Foreground, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new StackPanel
            {
                Margin = new Thickness(24),
                Children =
                {
                    new Image { Source = Icon, Height = 70 },
                    new TextBlock { Text = "SpeedAZ  0.2.0 Alpha", FontSize = 22, Margin = new Thickness(0,16,0,10) },
                    new TextBlock { Text = "Local interface monitoring · Apache 2.0\nOnly active monitoring intervals count.\nNo telemetry or packet inspection.", TextWrapping = TextWrapping.Wrap }
                }
            }
        };
        about.ShowDialog();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (closing) return;
        e.Cancel = true;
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

    internal async void ExitApplication()
    {
        if (stopping) return;
        stopping = true;
        shutdown.Cancel();
        tray.Visible = false;
        SystemEvents.UserPreferenceChanged -= ThemeChanged;
        meter?.Close();
        widget?.Close();
        await Task.Yield();
        if (monitoring != null && !await monitoring)
            MessageBox.Show("History could not be saved. Recent usage may be missing.", "SpeedAZ");
        shutdown.Dispose();
        tray.Dispose();
        menu.Dispose();
        icon.Dispose();
        closing = true;
        Application.Current.Shutdown();
    }
}
