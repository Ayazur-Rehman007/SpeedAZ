using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SpeedAZ.Core;
using SpeedAZ.Data;

namespace SpeedAZ.App;

public partial class MainWindow
{
    private int reportGeneration;
    private SortedDictionary<DateOnly, Usage> report = [];

    private void ViewUsage(object sender, RoutedEventArgs e) => Pages.SelectedIndex = 1;

    private async void LoadReport(object? sender = null, RoutedEventArgs? e = null)
    {
        if (Pages.SelectedIndex != 1 || PeriodList.SelectedIndex < 0) return;
        int generation = ++reportGeneration;
        FromDate.DisplayDateEnd = ToDate.DisplayDateEnd = DateTime.Today;
        bool custom = PeriodList.SelectedIndex == 3;
        RangeFields.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = PeriodList.SelectedIndex switch
        {
            0 => today,
            1 => today.AddDays(-(((int)today.DayOfWeek + 6) % 7)),
            2 => today.AddDays(1 - today.Day),
            _ => DateOnly.FromDateTime(FromDate.SelectedDate ?? DateTime.Today)
        };
        var end = custom ? DateOnly.FromDateTime(ToDate.SelectedDate ?? DateTime.Today) : today;
        ExportButton.IsEnabled = false;
        DailyRows.ItemsSource = null;
        ReportSummary.Text = "";
        if (end < start || end > today || (custom && (FromDate.SelectedDate == null || ToDate.SelectedDate == null)))
        {
            RangeLabel.Text = "Choose dates in order, ending today or earlier.";
            return;
        }
        RangeLabel.Text = "Reading local history…";
        try
        {
            var days = await Task.Run(() => History.Daily(Path.Combine(Local, "usage.db"), start, end));
            if (generation != reportGeneration || stopping) return;
            if (end == today && dashboard.Today is Usage live && !dashboard.StorageFailed &&
                DateOnly.FromDateTime(DateTime.Today) == today) days[today] = live;
            report = days;
            RangeLabel.Text = $"{start:d} – {end:d}   ·   {days.Count} {(days.Count == 1 ? "recorded day" : "recorded days")}";
            if (days.Count == 0)
            {
                ReportSummary.Text = "No recorded usage for these dates.";
                return;
            }
            var sum = new Usage(days.Values.Sum(x => x.Download), days.Values.Sum(x => x.Upload));
            ReportSummary.Text = $"{Display.Amount(sum.Total)} total     ↓ {Display.Amount(sum.Download)}     ↑ {Display.Amount(sum.Upload)}";
            decimal peak = Math.Max(1, days.Values.Max(x => x.Total));
            DailyRows.ItemsSource = days.Reverse().Select(pair => new
            {
                Date = pair.Key.ToString("ddd, d MMM yyyy"),
                Down = Display.Amount(pair.Value.Download), Up = Display.Amount(pair.Value.Upload),
                Total = Display.Amount(pair.Value.Total),
                Share = (double)(pair.Value.Total / peak)
            }).ToArray();
            ExportButton.IsEnabled = true;
        }
        catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or IOException or UnauthorizedAccessException or ArithmeticException or FormatException or ArgumentException)
        {
            if (generation == reportGeneration) RangeLabel.Text = "History unavailable. Check local storage and refresh.";
        }
    }

    private async void ExportUsage(object sender, RoutedEventArgs e)
    {
        var save = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "SpeedAZ-usage.csv" };
        if (save.ShowDialog(this) != true) return;
        try
        {
            await File.WriteAllLinesAsync(save.FileName, report.Select(pair =>
                FormattableString.Invariant($"{pair.Key:yyyy-MM-dd},{pair.Value.Download},{pair.Value.Upload}"))
                .Prepend("Date,DownloadBytes,UploadBytes"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            RangeLabel.Text = "Could not save the CSV. Choose a writable folder.";
        }
    }
}
