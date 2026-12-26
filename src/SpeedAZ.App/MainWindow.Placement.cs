using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using SpeedAZ.Core;
using Screen = System.Windows.Forms.Screen;
using Rectangle = System.Drawing.Rectangle;

namespace SpeedAZ.App;

public partial class MainWindow
{
    private nint hwnd;
    private WindowPlacement? normalBounds;
    private bool maximized;

    internal Rectangle VisibleBounds => IsVisible && WindowState != WindowState.Minimized
        ? ReadBounds() : Rectangle.Empty;

    private Rectangle ReadBounds() => GetWindowRect(hwnd, out var r)
        ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;

    private void AttachPlacement()
    {
        normalBounds = Options.Window;
        SourceInitialized += (_, _) =>
        {
            hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd)?.AddHook(WindowMessage);
            var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == normalBounds?.Display);
            if (screen == null)
            {
                screen = Screen.FromPoint(System.Windows.Forms.Cursor.Position);
                normalBounds = null;
            }
            var area = screen.WorkingArea;
            // Move the HWND to the intended monitor before asking for its effective DPI.
            SetWindowPos(hwnd, 0, area.Left, area.Top, 0, 0, 0x15);
            double scale = Scale();
            UpdateMinimum(screen, scale);
            MoveTo(DesktopBounds.Restore(area, scale, normalBounds));
            if (normalBounds?.Maximized == true) WindowState = WindowState.Maximized;
        };
        Loaded += (_, _) => ClampWindow();
        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Minimized)
                maximized = WindowState == WindowState.Maximized;
            WindowFrame.Padding = maximized ? new Thickness(8) : new Thickness(0);
            MaxButton.Content = maximized ? "\uE923" : "\uE922";
            MaxButton.ToolTip = maximized ? "Restore" : "Maximize";
            System.Windows.Automation.AutomationProperties.SetName(MaxButton, (string)MaxButton.ToolTip);
        };
        LocationChanged += (_, _) => meter?.RefreshPosition();
        IsVisibleChanged += (_, _) => { if (!stopping) meter?.RefreshPosition(); };
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(RefreshMinimum);
        SystemEvents.DisplaySettingsChanged += DisplaysChanged;
    }

    private void DisplaysChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => { if (!stopping) ClampWindow(); });

    private nint WindowMessage(nint handle, int message, nint w, nint l, ref bool handled)
    {
        if (message is 0x0232 or 0x001A) // WM_EXITSIZEMOVE or WM_SETTINGCHANGE
            Dispatcher.InvokeAsync(ClampWindow);
        return 0;
    }

    private double Scale() => Math.Max(1, GetDpiForWindow(hwnd) / 96d);

    private void UpdateMinimum(Screen screen, double scale)
    {
        MinWidth = Math.Min(640, Math.Floor(screen.WorkingArea.Width / scale));
        MinHeight = Math.Min(480, Math.Floor(screen.WorkingArea.Height / scale));
    }

    private void RefreshMinimum()
    {
        if (hwnd != 0 && !stopping) UpdateMinimum(Screen.FromHandle(hwnd), Scale());
    }

    private void MoveTo(Rectangle rect) =>
        SetWindowPos(hwnd, 0, rect.Left, rect.Top, rect.Width, rect.Height, 0x14);

    private void ClampWindow()
    {
        if (hwnd == 0 || stopping || WindowState != WindowState.Normal) return;
        RefreshMinimum();
        var rect = ReadBounds();
        if (rect.IsEmpty) return;
        var fitted = DesktopBounds.Clamp(Screen.FromHandle(hwnd).WorkingArea, rect);
        if (rect != fitted) MoveTo(fitted);
        RememberBounds();
    }

    private void RememberBounds()
    {
        if (hwnd == 0 || WindowState != WindowState.Normal) return;
        var rect = ReadBounds();
        if (rect.IsEmpty) return;
        var screen = Screen.FromHandle(hwnd);
        double scale = Scale();
        normalBounds = new(screen.DeviceName, (rect.X - screen.WorkingArea.Left) / scale,
            (rect.Y - screen.WorkingArea.Top) / scale, rect.Width / scale, rect.Height / scale, false);
    }

    private void Minimize(object sender, RoutedEventArgs args) => SystemCommands.MinimizeWindow(this);
    private void Maximize(object sender, RoutedEventArgs args)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void CloseDashboard(object sender, RoutedEventArgs args) => Close();

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint handle);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint handle, out NativeRect bounds);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint handle, nint after,
        int x, int y, int width, int height, uint flags);
}
