using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Semver;
using SpeedAZ.Infrastructure;

namespace SpeedAZ.App;

public partial class MainWindow
{
    private sealed record Schedule(DateTimeOffset? Last, DateTimeOffset Next, DateTimeOffset Retry);
    private static readonly string Local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpeedAZ");
    private static readonly string SettingsPath = Path.Combine(Local, "settings.json");
    private static readonly string StatePath = Path.Combine(Local, "updates.json");
    private static readonly string Staging = Path.Combine(Local, "Updates");
    private static readonly SemVersion Installed = SemVersion.Parse(
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0], SemVersionStyles.Strict);
    private readonly ReleaseClient updates = new();
    private readonly DispatcherTimer updateTimer = new() { Interval = TimeSpan.FromMinutes(15) };
    private Schedule schedule = new(null, default, default);
    private CancellationTokenSource? operation;
    private Release? available;
    private bool portable = true;

    private void InitializeUpdates()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SpeedAZ_is1");
            if (key?.GetValue("InstallLocation") is string location && location.Length > 0)
                portable = !string.Equals(Path.TrimEndingDirectorySeparator(location),
                    Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase);
            if (File.Exists(StatePath)) schedule = JsonSerializer.Deserialize<Schedule>(File.ReadAllText(StatePath)) ?? schedule;
            if (Directory.Exists(Staging) && !File.GetAttributes(Staging).HasFlag(FileAttributes.ReparsePoint))
                foreach (string file in new[] { "SpeedAZ-Setup-win-x64.exe", "SpeedAZ-Setup-win-x64.exe.part",
                                                "SpeedAZ-Portable-win-x64.zip.part" })
                    File.Delete(Path.Combine(Staging, file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException)
        {
            UpdateStatus.Text = "Some local update information could not be loaded.";
        }
        InstalledLabel.Text = $"Current version · {Installed} · {(portable ? "Portable" : "Installed")}";
        DownloadButton.Content = portable ? "Save portable ZIP" : "Download and install";
        ShowLastCheck();
        updateTimer.Tick += async (_, _) => await AutomaticCheckAsync();
        updateTimer.Start();
        _ = AutomaticCheckAsync();
    }

    private Task AutomaticCheckAsync() => Options.AutomaticUpdates && DateTimeOffset.UtcNow >= schedule.Next &&
        DateTimeOffset.UtcNow >= schedule.Retry ? CheckAsync() : Task.CompletedTask;

    private void ShowLastCheck() => CheckedLabel.Text = "Last successful check · " +
        (schedule.Last?.ToLocalTime().ToString("g") ?? "Never");

    private void ResetUpdateChannel()
    {
        operation?.Cancel();
        available = null;
        Pending.Visibility = Visibility.Collapsed;
        DownloadButton.Visibility = NotesPanel.Visibility = Visibility.Collapsed;
        LatestLabel.Text = "Latest available · Not checked";
        UpdateStatus.Text = "Channel changed. Check again.";
    }

    private void Busy(bool value)
    {
        CheckButton.IsEnabled = DownloadButton.IsEnabled = !value;
        CancelButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CancelClick(object sender, RoutedEventArgs e) => operation?.Cancel();
    private async void CheckClick(object sender, RoutedEventArgs e) => await CheckAsync();

    private async Task CheckAsync()
    {
        if (stopping || operation != null) return;
        if (DateTimeOffset.UtcNow < schedule.Retry)
        {
            UpdateStatus.Text = $"GitHub requested a pause. Retry after {schedule.Retry.LocalDateTime:g}.";
            return;
        }
        using var cancel = new CancellationTokenSource();
        operation = cancel;
        Busy(true);
        UpdateStatus.Text = "Checking official GitHub releases…";
        available = null;
        Pending.Visibility = Visibility.Collapsed;
        DownloadButton.Visibility = NotesPanel.Visibility = Visibility.Collapsed;
        LatestLabel.Text = "Latest available · Checking";
        var now = DateTimeOffset.UtcNow;
        schedule = schedule with { Next = now.AddDays(1) };
        try
        {
            var release = await updates.CheckAsync(Options.IncludePreviews, portable, cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            schedule = schedule with { Last = DateTimeOffset.UtcNow };
            ShowLastCheck();
            LatestLabel.Text = "Latest available · " + (release?.Version.ToString() ?? "None");
            if (release == null)
            {
                UpdateStatus.Text = "No matching published x64 release on this channel.";
                return;
            }
            NotesText.Text = release.Notes.Length > 8000 ? release.Notes[..8000] : release.Notes;
            NotesPanel.Visibility = Visibility.Visible;
            if (release.Version.ComparePrecedenceTo(Installed) <= 0)
            {
                UpdateStatus.Text = "No newer version available.";
                return;
            }
            available = release;
            Pending.Visibility = Visibility.Visible;
            DownloadButton.Visibility = Visibility.Visible;
            UpdateStatus.Text = $"Version {release.Version} is available.";
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or
            InvalidDataException or OperationCanceledException or ObjectDisposedException)
        {
            LatestLabel.Text = "Latest available · Unknown";
            UpdateStatus.Text = cancel.IsCancellationRequested ? "Cancelled." :
                updates.RetryAt > DateTimeOffset.UtcNow ? $"GitHub limit. Retry after {updates.RetryAt.LocalDateTime:g}." :
                "Could not read releases. Check your connection and retry later.";
        }
        finally
        {
            schedule = schedule with { Retry = updates.RetryAt };
            try
            {
                Directory.CreateDirectory(Local);
                File.WriteAllText(StatePath + ".tmp", JsonSerializer.Serialize(schedule));
                File.Move(StatePath + ".tmp", StatePath, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                UpdateStatus.Text += " Check time could not be saved.";
            }
            operation = null;
            Busy(false);
        }
    }

    private async void DownloadClick(object sender, RoutedEventArgs e)
    {
        if (available is not Release candidate || operation != null || stopping) return;
        using var cancel = new CancellationTokenSource();
        operation = cancel;
        Busy(true);
        DownloadProgress.Value = 0;
        DownloadProgress.Visibility = Visibility.Visible;
        UpdateStatus.Text = "Downloading and checking SHA-256…";
        string? temporary = null;
        try
        {
            var result = await updates.DownloadAsync(candidate, Installed, Staging,
                new Progress<int>(p => DownloadProgress.Value = p), cancel.Token);
            temporary = result.Path;
            cancel.Token.ThrowIfCancellationRequested();
            if (portable)
            {
                var picker = new SaveFileDialog { FileName = candidate.FileName, Filter = "Portable ZIP|*.zip" };
                if (picker.ShowDialog(this) == true)
                {
                    cancel.Token.ThrowIfCancellationRequested();
                    await Task.Run(() => File.Copy(result.Path, picker.FileName, false));
                    UpdateStatus.Text = "ZIP saved. Exit and extract into a new folder.";
                }
                else UpdateStatus.Text = "Cancelled.";
                return;
            }
            if (MessageBox.Show(this, $"Install SpeedAZ {candidate.Version}?\n\nSHA-256 verified. The publisher is unsigned. SpeedAZ will save history, close and launch setup.",
                "Confirm update", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                UpdateStatus.Text = "Installation cancelled.";
                return;
            }
            cancel.Token.ThrowIfCancellationRequested();
            string setup = Path.Combine(Staging, candidate.FileName);
            File.Move(result.Path, setup);
            temporary = setup;
            // Retain Windows Internet zone checks for a program downloaded by HttpClient.
            File.WriteAllText(setup + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
            await using var locked = new FileStream(setup, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous);
            var hash = await SHA256.HashDataAsync(locked, cancel.Token);
            if (Convert.ToHexString(hash) != result.Hash) throw new InvalidDataException();
            cancel.Token.ThrowIfCancellationRequested();
            await StopAsync(() =>
            {
                using var process = Process.Start(new ProcessStartInfo(setup)
                {
                    UseShellExecute = true, WorkingDirectory = Staging, Arguments = "/SPEEDAZUPDATE=1 /NORESTART"
                }) ?? throw new InvalidOperationException();
                temporary = null;
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or IOException or
            UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException or NotSupportedException)
        {
            UpdateStatus.Text = ex switch
            {
                OperationCanceledException when cancel.IsCancellationRequested => "Cancelled.",
                InvalidDataException => "Verification failed. Nothing installed.",
                _ => "Download or save failed. Check connectivity, disk space and permissions."
            };
        }
        finally
        {
            if (temporary != null)
                try { File.Delete(temporary); }
                catch (Exception e2) when (e2 is IOException or UnauthorizedAccessException)
                { UpdateStatus.Text += " Temporary file cleanup deferred."; }
            operation = null;
            DownloadProgress.Visibility = Visibility.Collapsed;
            Busy(false);
        }
    }
}
