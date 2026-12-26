using System.Windows;

namespace SpeedAZ.App;

public partial class App : Application
{
    private readonly Mutex instance = new(false, "SpeedAZ.Desktop.Singleton", out _);
    private readonly EventWaitHandle show = new(false, EventResetMode.AutoReset, "SpeedAZ.Desktop.Show");
    private readonly EventWaitHandle quit = new(false, EventResetMode.AutoReset, "SpeedAZ.Desktop.Exit");
    private RegisteredWaitHandle? activation, exit;
    private bool owned;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool stop = e.Args.Contains("--exit");
        try { owned = instance.WaitOne(0); }
        catch (AbandonedMutexException) { owned = true; }
        if (!owned || stop)
        {
            if (!owned) (stop ? quit : show).Set();
            Shutdown();
            return;
        }
        var window = new MainWindow();
        MainWindow = window;
        activation = Listen(show, window.OpenDashboard);
        exit = Listen(quit, window.ExitApplication);
        window.Start(e.Args.Contains("--background"));
    }

    private RegisteredWaitHandle Listen(WaitHandle signal, Action action) =>
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => Dispatcher.InvokeAsync(action),
            null, Timeout.Infinite, false);

    protected override void OnExit(ExitEventArgs e)
    {
        activation?.Unregister(null);
        exit?.Unregister(null);
        show.Dispose();
        quit.Dispose();
        if (owned) instance.ReleaseMutex();
        instance.Dispose();
        base.OnExit(e);
    }
}
