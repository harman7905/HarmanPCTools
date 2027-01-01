using System.Windows;
using System.Windows.Threading;
using HarmanPCTools.Services;

namespace HarmanPCTools;
public partial class PerformanceWidget : Window
{
    private readonly DispatcherTimer _timer;
    private readonly SystemMetricsService _metrics = new();
    private readonly Action _dashboard, _removeTray;
    private bool _busy, _closed;
    public PerformanceWidget(Action dashboard, Action removeTray)
    {
        _dashboard = dashboard;
        _removeTray = removeTray;
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) => { _timer.Start(); await RefreshAsync(); };
        Closed += (_, _) => { _closed = true; _timer.Stop(); };
        IsVisibleChanged += (_, _) => { if (_closed || !IsVisible) _timer.Stop(); else if (IsLoaded) _timer.Start(); };
    }
    private async Task RefreshAsync()
    {
        if (_busy || _closed || !IsVisible) return;
        _busy = true;
        try
        {
            var s = await Task.Run(_metrics.GetSnapshot);
            if (_closed || !IsVisible) return;
            CpuText.Text = $"{s.CpuUsage:0}%"; CpuBar.Value = s.CpuUsage;
            MemoryText.Text = s.TotalMemoryGb > 0 ? $"{s.MemoryUsage:0}%" : "—";
            MemoryBar.Value = s.TotalMemoryGb > 0 ? s.MemoryUsage : 0;
            PowerText.Text = $"Uptime {s.Uptime} • {(s.NetworkAvailable ? "Network connected" : "Offline")}";
            WidgetStatus.Text = $"Updated {DateTime.Now:HH:mm:ss}";
        }
        catch { if (!_closed) { WidgetStatus.Text = "Sample unavailable"; CpuText.Text = MemoryText.Text = "—"; CpuBar.Value = MemoryBar.Value = 0; } }
        finally { _busy = false; }
    }
    private void Dashboard_Click(object sender, RoutedEventArgs e) => _dashboard();
    private void RemoveTray_Click(object sender, RoutedEventArgs e) { _removeTray(); Close(); }
}
