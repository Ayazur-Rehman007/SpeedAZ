using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using SpeedAZ.Core;
using Screen = System.Windows.Forms.Screen;

namespace SpeedAZ.App;

public partial class Widget : Window
{
    private readonly MainWindow main;
    private readonly Dashboard model;
    private readonly bool aligned;
    private bool dragging;
    private nint handle;
    private Preferences Options => model.Options;

    internal Widget(MainWindow main, Dashboard model, bool aligned)
    {
        this.main = main;
        this.model = model;
        this.aligned = aligned;
        InitializeComponent();
        DataContext = model;
        ContextMenu = new ContextMenu();
        void Add(string header, Action callback)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => callback();
            ContextMenu.Items.Add(item);
        }
        Add("Open SpeedAZ", main.OpenDashboard);
        Add("Settings", main.OpenSettings);
        Add("Hide", () => main.UpdateOverlay(aligned ?
            Options with { Meter = false } : Options with { Widget = false }));
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            SetWindowLongW(handle, -20, GetWindowLongW(handle, -20) | 0x08000080);
        };
        SizeChanged += (_, _) => { if (!dragging && IsVisible) Place(); };
    }

    internal void Configure()
    {
        Topmost = aligned || Options.Topmost;
        Opacity = Options.Opacity;
        FontSize = Options.FontSize;
        bool detailed = !aligned && Options.Mode == Layout.Detailed;
        Row.Orientation = detailed ? Orientation.Vertical : Orientation.Horizontal;
        Upload.Margin = Ping.Margin = detailed ? new Thickness(0, 3, 0, 0) : new Thickness(13, 0, 0, 0);
        Today.Visibility = detailed && Options.ShowToday ? Visibility.Visible : Visibility.Collapsed;
        Ping.Visibility = Options.ShowLatency && Options.PingEnabled ? Visibility.Visible : Visibility.Collapsed;
        RefreshPosition();
    }

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { main.OpenDashboard(); return; }
        if (aligned || Options.Locked) return;
        dragging = true;
        try { DragMove(); }
        finally { dragging = false; }
        if (GetWindowRect(handle, out var r))
            main.UpdateOverlay(Options with { X = r.Left, Y = r.Top });
    }

    private Screen DisplayForMeter() =>
        Screen.AllScreens.FirstOrDefault(s => s.DeviceName == Options.Monitor) ?? Screen.PrimaryScreen!;

    private Screen Target() => aligned || Options.X == null || Options.Y == null
        ? DisplayForMeter() : Screen.FromPoint(new((int)Options.X, (int)Options.Y));

    internal void RefreshPosition()
    {
        if (dragging) return;
        var bounds = Target().Bounds;
        var foreground = GetForegroundWindow();
        if (Options.HideFullscreen && foreground != 0 && foreground != GetShellWindow() &&
            GetWindowRect(foreground, out var f) && f.Left <= bounds.Left && f.Top <= bounds.Top &&
            f.Right >= bounds.Right && f.Bottom >= bounds.Bottom)
        {
            if (IsVisible) Hide();
            return;
        }
        if (!IsVisible) Show();
        Place();
    }

    private void Place()
    {
        if (handle == 0 || !GetWindowRect(handle, out var rect)) return;
        var screen = Target();
        var work = screen.WorkingArea;
        var bounds = screen.Bounds;
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
        int inset = (int)Math.Ceiling(10 * GetDpiForWindow(handle) / 96d);
        bool left = Options.Position is Corner.BottomLeft or Corner.TopLeft;
        bool top = Options.Position is Corner.TopLeft or Corner.TopRight;
        if (work.Top > bounds.Top) top = true;
        if (work.Right < bounds.Right) left = false;
        if (work.Left > bounds.Left) left = true;
        int x = left ? work.Left + inset : work.Right - width - inset;
        int y = top ? work.Top + inset : work.Bottom - height - inset;
        if (!aligned)
        {
            x = (int)(Options.X ?? work.Left + inset);
            y = (int)(Options.Y ?? work.Top + 5 * inset);
        }
        x = Math.Clamp(x, work.Left + inset, Math.Max(work.Left + inset, work.Right - width - inset));
        y = Math.Clamp(y, work.Top + inset, Math.Max(work.Top + inset, work.Bottom - height - inset));
        if (rect.Left != x || rect.Top != y)
            SetWindowPos(handle, 0, x, y, 0, 0, 0x15); // no resize, activation or Z-order change
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(nint hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
