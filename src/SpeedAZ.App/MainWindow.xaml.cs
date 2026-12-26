using System.Windows;

namespace SpeedAZ.App;

public partial class MainWindow : Window
{
    private readonly Dashboard dashboard = new();
    private readonly CancellationTokenSource shutdown = new();
    private Window? widget;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = dashboard;
        ContentRendered += Start;
        Closing += Stop;
    }

    private Task<bool>? monitoring;
    private bool stopping;

    private void Start(object? sender, EventArgs args)
    {
        ContentRendered -= Start;
        monitoring = dashboard.MonitorAsync(shutdown.Token);
    }

    private async void Stop(object? sender, System.ComponentModel.CancelEventArgs args)
    {
        args.Cancel = true;
        if (stopping) return;
        stopping = true;
        shutdown.Cancel();
        widget?.Close();
        IsEnabled = false;
        await Task.Yield();
        if (monitoring != null && !await monitoring)
            MessageBox.Show("History could not be saved. Recent usage may be missing.", "SpeedAZ");
        shutdown.Dispose();
        Closing -= Stop;
        Close();
    }

    private void ToggleWidget(object sender, RoutedEventArgs args)
    {
        if (widget != null)
        {
            widget.Close();
            return;
        }
        widget = new Widget { DataContext = dashboard };
        widget.Closed += (_, _) => widget = null;
        widget.Show();
    }
}
