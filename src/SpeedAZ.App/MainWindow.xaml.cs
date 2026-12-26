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
        Closed += (_, _) =>
        {
            shutdown.Cancel();
            widget?.Close();
        };
    }

    private async void Start(object? sender, EventArgs args)
    {
        ContentRendered -= Start;
        try { await dashboard.MonitorAsync(shutdown.Token); }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
        finally { shutdown.Dispose(); }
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
