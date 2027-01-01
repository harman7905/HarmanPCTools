using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class PerformancePage : UserControl
{
    private PerformanceMonitorService _monitor = new();
    private readonly DispatcherTimer _timer;
    private readonly Queue<(double Cpu, double? Ram)> _history = new();
    private PerformanceReading? _latest;
    private bool _busy, _paused;
    private int _generation;
    internal int SampleCount => _history.Count;
    internal bool SamplingActive => _timer.IsEnabled;

    public PerformancePage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) => { _timer.Start(); await RefreshAsync(); };
        Unloaded += (_, _) => { _generation++; _timer.Stop(); };
    }

    private async Task RefreshAsync()
    {
        if (_busy || _paused || !IsLoaded) return;
        _busy = true;
        int generation = _generation;
        var monitor = _monitor;
        PerformanceReading? reading = null;
        try { reading = await Task.Run(monitor.Sample).ConfigureAwait(false); }
        catch { /* report unavailable sample on the UI dispatcher */ }

        // Explicitly marshal every UI update, including resume/error paths, to the
        // page dispatcher. Programmatic navigation can lack a synchronization context.
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        try
        {
            await Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    if (generation != _generation || _paused || !IsLoaded) return;
                    if (reading is not null)
                    {
                        try { ApplyReading(reading); return; }
                        catch (InvalidOperationException) { }
                    }
                    StatusText.Text = "A sample was unavailable. Retrying. Previous readings may be stale.";
                    _history.Clear();
                    CpuLine.Points = new PointCollection();
                    RamLine.Points = new PointCollection();
                }
                finally { _busy = false; }
            }).Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) { }
    }

    // Same rendering path used by live telemetry and the Windows regression test.

    internal void ApplyReading(PerformanceReading reading)
    {
        _latest = reading;
        var s = reading.System;
        CpuText.Text = $"{s.CpuUsage:0}%";
        CpuDetail.Text = $"{s.ProcessorCount} logical processors";
        RamText.Text = s.TotalMemoryGb > 0 ? $"{s.MemoryUsage:0}%" : "—";
        RamDetail.Text = s.TotalMemoryGb > 0 ? $"{s.FreeMemoryGb:0.0} GB available of {s.TotalMemoryGb:0.0} GB" : "Memory reading unavailable";
        PowerText.Text = reading.PowerStatus;
        UptimeText.Text = $"Uptime: {s.Uptime}";
        DownloadText.Text = PerformanceMonitorService.FormatRate(reading.DownloadBytesPerSecond);
        UploadText.Text = PerformanceMonitorService.FormatRate(reading.UploadBytesPerSecond);
        StatusText.Text = $"Last sampled {reading.SampledAt:HH:mm:ss} • Refresh every 2 seconds";
        _history.Enqueue((s.CpuUsage, s.TotalMemoryGb > 0 ? s.MemoryUsage : null));
        if (_history.Count > 30) _history.Dequeue();
        CpuLine.Points = Points(_history.Select(x => (double?)x.Cpu));
        // Do not draw an uninterrupted memory line through unavailable samples.
        RamLine.Points = Points(_history.Reverse().TakeWhile(x => x.Ram.HasValue).Reverse().Select(x => x.Ram));
        DriveList.ItemsSource = reading.Drives;
        DriveStatus.Text = reading.Drives.Count == 0 ? "No accessible fixed local volumes." : "";
        UpdateProcesses();
        ExportButton.IsEnabled = true;
    }

    private static PointCollection Points(IEnumerable<double?> samples)
    {
        var values = samples.ToArray();
        var points = new PointCollection();
        for (int i = 0; i < values.Length; i++)
            if (values[i] is double y)
                points.Add(new Point(579 - (values.Length - 1 - i) * (578d / 29), 119 - Math.Clamp(y, 0, 100) * 1.18));
        return points;
    }

    private void UpdateProcesses()
    {
        if (_latest is null || ProcessList is null || SortPicker is null) return;
        var list = _latest.Processes;
        ProcessDetail.Text = $"{list.Count} accessible processes • showing up to 10";
        var sorted = SortPicker.SelectedIndex == 1
            ? list.OrderByDescending(x => x.MemoryMb)
            : list.OrderByDescending(x => x.CpuPercent ?? -1).ThenByDescending(x => x.MemoryMb);
        ProcessList.ItemsSource = sorted.Take(10).ToArray();
    }

    private void Sort_Changed(object sender, SelectionChangedEventArgs e) => UpdateProcesses();

    private async void Pause_Click(object sender, RoutedEventArgs e)
    {
        _paused = !_paused;
        _generation++;
        PauseButton.Content = _paused ? "Resume" : "Pause";
        if (_paused)
        {
            _timer.Stop();
            StatusText.Text = "Paused • showing the last completed sample";
        }
        else
        {
            // Avoid a misleading long-interval delta after pausing.
            _monitor = new();
            _history.Clear();
            CpuLine.Points = new PointCollection();
            RamLine.Points = new PointCollection();
            StatusText.Text = "Resuming collection…";
            _timer.Start();
            await RefreshAsync();
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_latest is null) return;
        var dialog = new SaveFileDialog
        {
            Title = "Save local performance report",
            Filter = "Text report (*.txt)|*.txt",
            FileName = $"Harman-performance-{DateTime.Now:yyyyMMdd-HHmmss}.txt",
            AddExtension = true, DefaultExt = ".txt", OverwritePrompt = true
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, PerformanceMonitorService.CreateReport(_latest));
            MessageBox.Show("Performance report saved locally. Review it before sharing.", "Harman PC Toolkit");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { MessageBox.Show("The report could not be saved. Choose another location.", "Harman PC Toolkit"); }
    }
}
