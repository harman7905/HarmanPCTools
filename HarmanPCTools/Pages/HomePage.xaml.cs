using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HarmanPCTools.Models;
using System.Windows.Threading;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class HomePage : UserControl
{
    private readonly SystemMetricsService _metrics = new();
    private readonly DispatcherTimer _timer;
    private bool _sampling;
    private readonly Queue<double> _cpuHistory = new();

    public HomePage()
    {
        InitializeComponent();

        GreetingText.Text = GetGreeting();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += async (_, _) => await UpdateMetricsAsync();

        Loaded += async (_, _) =>
        {
            _timer.Start();
            await UpdateMetricsAsync();
        };

        Unloaded += (_, _) => _timer.Stop();
    }

    private async Task UpdateMetricsAsync()
    {
        if (_sampling) return;
        _sampling = true;
        try
        {
            var s = await Task.Run(_metrics.GetSnapshot);
            if (!IsLoaded) return;

            ApplySnapshot(s);
        }
        catch
        {
            if (!IsLoaded) return;
            CpuText.Text = "N/A";
            MemoryText.Text = "N/A";
            StorageText.Text = "N/A";
            FreeRamText.Text = "N/A";
            NetworkText.Text = "Unavailable";
            HealthText.Text = "●  Status unavailable";
            CpuBar.Value = MemoryBar.Value = StorageBar.Value = double.NaN;
            HomeCpuTrend.Points = new PointCollection();
            _cpuHistory.Clear();
            TrendStatus.Text = "Processor sample unavailable";
        }
        finally { _sampling = false; }
    }

    internal void ApplySnapshot(SystemSnapshot s)
    {
        CpuText.Text = $"{s.CpuUsage:0}%";
        MemoryText.Text = s.TotalMemoryGb > 0 ? $"{s.MemoryUsage:0}%" : "—";
        StorageText.Text = s.DriveTotalGb > 0 ? $"{s.StorageUsage:0}%" : "—";
        FreeRamText.Text = s.TotalMemoryGb > 0 ? $"{s.FreeMemoryGb:0.0} GB free" : "Unavailable";
        RamDetail.Text = s.TotalMemoryGb > 0 ? $"of {s.TotalMemoryGb:0.0} GB" : "";
        CpuBar.Value = s.CpuUsage;
        MemoryBar.Value = s.TotalMemoryGb > 0 ? s.MemoryUsage : double.NaN;
        StorageBar.Value = s.DriveTotalGb > 0 ? s.StorageUsage : double.NaN;
        MachineText.Text = s.MachineName;
        WindowsText.Text = s.WindowsVersion;
        UptimeText.Text = s.Uptime;
        NetworkText.Text = s.NetworkAvailable ? "Connected" : "Offline";
        GpuText.Text = s.GpuName;
        DriveText.Text = s.DriveTotalGb > 0 ? $"{s.DriveFreeGb:0.0} GB free of {s.DriveTotalGb:0.0} GB" : "Capacity unavailable";
        bool unavailable = s.TotalMemoryGb <= 0 || s.DriveTotalGb <= 0;
        bool stressed = s.CpuUsage >= 90 || s.MemoryUsage >= 92 || s.StorageUsage >= 95;
        HealthText.Text = unavailable ? "●  Partial metrics" : stressed ? "●  High utilization" : "●  Normal utilization";
        HealthText.SetResourceReference(TextBlock.ForegroundProperty, stressed || unavailable ? "WarningBrush" : "SuccessBrush");
        _cpuHistory.Enqueue(s.CpuUsage);
        if (_cpuHistory.Count > 30) _cpuHistory.Dequeue();
        var points = new PointCollection();
        int i = 0;
        foreach (double cpu in _cpuHistory)
            points.Add(new Point(599 - (_cpuHistory.Count - 1 - i++) * (598d / 29), 98 - Math.Clamp(cpu, 0, 100) * 0.96));
        HomeCpuTrend.Points = points;
        TrendStatus.Text = $"{s.ProcessorCount} logical processors • {s.CpuUsage:0}% current usage";
    }

    private static string GetGreeting()
    {
        int hour = DateTime.Now.Hour;
        return hour switch
        {
            < 12 => "Good morning",
            < 18 => "Good afternoon",
            _ => "Good evening"
        };
    }

    private void Advanced_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || Application.Current.MainWindow is not MainWindow window) return;
        if (tag == "Widget") window.ShowPerformanceWidget(); else window.NavigateTo(tag);
    }

    private void Performance_Click(object sender, RoutedEventArgs e) => Navigate("Performance");
    private void Gaming_Click(object sender, RoutedEventArgs e) => Navigate("Gaming");
    private void Cleanup_Click(object sender, RoutedEventArgs e) => Navigate("Cleanup");
    private void System_Click(object sender, RoutedEventArgs e) => Navigate("System");
    private void Network_Click(object sender, RoutedEventArgs e) => WindowsToolsService.Open("ms-settings:network");

    private void DownloadsOrganizer_Click(object sender, RoutedEventArgs e) => Navigate("Organizer");
    private void Tools_Click(object sender, RoutedEventArgs e) => Navigate("Tools");
    private void Startup_Click(object sender, RoutedEventArgs e) => Navigate("Startup");
    private void Customize_Click(object sender, RoutedEventArgs e) => Navigate("Customize");
    private void Fun_Click(object sender, RoutedEventArgs e) => Navigate("Fun");

    private void LaunchGta_Click(object sender, RoutedEventArgs e) => TryLaunch("GTA V", "steam://rungameid/271590");
    private void LaunchObs_Click(object sender, RoutedEventArgs e)
    {
        if (!ObsLaunchService.TryLaunchWithPrompt(out string? error))
            MessageBox.Show(error ?? "OBS Studio could not be launched.", "Harman PC Toolkit");
    }

    private void Downloads_Click(object sender, RoutedEventArgs e)
    {
        OpenFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads", "Downloads");
    }

    private void Screenshots_Click(object sender, RoutedEventArgs e)
    {
        OpenFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Pictures\\Screenshots", "Screenshots");
    }

    private void Navigate(string tag)
    {
        if (Application.Current.MainWindow is MainWindow window)
            window.NavigateTo(tag);
    }

    private static void TryLaunch(string name, string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not launch {name}.\n\n{ex.Message}", "Harman PC Toolkit");
        }
    }

    private static void OpenFolder(string path, string label)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open {label}.\n\n{ex.Message}", "Harman PC Toolkit");
        }
    }
}
