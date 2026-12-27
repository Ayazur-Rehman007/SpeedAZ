using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using SpeedAZ.Core;
using Rectangle = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace SpeedAZ.App;

public partial class Widget : Window
{
    private readonly MainWindow main;
    private readonly Dashboard model;
    private readonly bool aligned;
    private bool dragging;
    private bool moved;
    private System.Drawing.Point origin, grab;
    private Rectangle lastPlacement;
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
        Closed += (_, _) => handle = 0;
        void Add(string header, Action callback)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => callback();
            ContextMenu.Items.Add(item);
        }
        Add("Open SpeedAZ", main.OpenDashboard);
        Add("Settings", main.OpenSettings);
        Add("Hide meter", () => main.UpdateOverlay(aligned ? Options with { Meter = false } : Options with { Widget = false }));
        Add(aligned ? "Switch to draggable widget" : "Align to taskbar", () =>
            main.UpdateOverlay(Options with { Meter = !aligned, Widget = aligned, Locked = false }));
        if (!aligned)
        {
            Add("Lock position", () => main.UpdateOverlay(Options with { Locked = !Options.Locked }));
            var position = (MenuItem)ContextMenu.Items[^1];
            ContextMenu.Opened += (_, _) => position.Header = Options.Locked ? "Unlock position" : "Lock position";
            Add("Reset position", () => main.UpdateOverlay(Options with { X = null, Y = null }));
            Add("Compact", () => main.UpdateOverlay(Options with { Mode = Layout.Compact }));
            Add("Detailed", () => main.UpdateOverlay(Options with { Mode = Layout.Detailed }));
        }
        MouseMove += MoveWidget;
        MouseLeftButtonUp += (_, _) => EndDrag();
        LostMouseCapture += (_, _) => EndDrag();
        Add("Hide", () => main.UpdateOverlay(aligned ?
            Options with { Meter = false } : Options with { Widget = false }));
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            SetWindowLongW(handle, -20, GetWindowLongW(handle, -20) | 0x08000080);
        };
        SizeChanged += (_, _) => { if (!dragging && IsVisible) Dispatcher.InvokeAsync(Place); };
    }

    internal void Configure()
    {
        ToolTip = aligned ? "Taskbar meter · Right-click for floating mode" :
            Options.Locked ? "Locked · Right-click to unlock" : "Drag to move · Double-click to open";
        Topmost = aligned || Options.Topmost;
        Opacity = Options.Opacity;
        FontSize = Options.FontSize;
        bool detailed = !aligned && Options.Mode == Layout.Detailed;
        Download.MinWidth = Upload.MinWidth = Math.Ceiling(FontSize * 7.6);
        Row.Orientation = detailed ? Orientation.Vertical : Orientation.Horizontal;
        Upload.Margin = Ping.Margin = detailed ? new Thickness(0, 3, 0, 0) : new Thickness(13, 0, 0, 0);
        Today.Visibility = detailed && Options.ShowToday ? Visibility.Visible : Visibility.Collapsed;
        Ping.Visibility = Options.ShowLatency && Options.PingEnabled ? Visibility.Visible : Visibility.Collapsed;
        RefreshPosition();
    }

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { main.OpenDashboard(); return; }
        if (aligned || Options.Locked || !GetWindowRect(handle, out var r)) return;
        origin = System.Windows.Forms.Cursor.Position;
        grab = new(origin.X - r.Left, origin.Y - r.Top);
        moved = false;
        dragging = CaptureMouse();
        e.Handled = true;
    }

    private void MoveWidget(object sender, MouseEventArgs e)
    {
        if (!dragging || e.LeftButton != MouseButtonState.Pressed) return;
        var cursor = System.Windows.Forms.Cursor.Position;
        if (!moved && Math.Abs(cursor.X - origin.X) < 4 && Math.Abs(cursor.Y - origin.Y) < 4) return;
        if (!GetWindowRect(handle, out var r)) return;
        moved = true;
        var bounds = new Rectangle(cursor.X - grab.X, cursor.Y - grab.Y, r.Right - r.Left, r.Bottom - r.Top);
        var fitted = DesktopBounds.Clamp(Screen.FromPoint(cursor).WorkingArea, bounds);
        SetWindowPos(handle, 0, fitted.X, fitted.Y, 0, 0, 0x15);
    }

    private void EndDrag()
    {
        if (!dragging) return;
        dragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (moved && GetWindowRect(handle, out var r))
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
        if (handle == 0)
        {
            Show();
            UpdateLayout();
        }
        Place();
        if (!IsVisible && !lastPlacement.IsEmpty) Show();
    }

    private void Place()
    {
        if (handle == 0 || !GetWindowRect(handle, out var rect)) return;
        var screen = Target();
        var work = screen.WorkingArea;

        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
        double scale = Math.Max(1, GetDpiForWindow(handle) / 96d);
        var area = aligned ? DesktopBounds.Meter(work, new(width, height), Options.Position, scale,
            Options.OffsetX, Options.OffsetY, main.VisibleBounds) :
            DesktopBounds.Clamp(work, new Rectangle((int)(Options.X ?? work.Left + 12 * scale),
                (int)(Options.Y ?? work.Top + 50 * scale), width, height));
        lastPlacement = area;
        if (area.IsEmpty)
        {
            if (IsVisible) Hide();
            return;
        }
        if (rect.Left != area.X || rect.Top != area.Y)
            SetWindowPos(handle, 0, area.X, area.Y, 0, 0, 0x15);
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
