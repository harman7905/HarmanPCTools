using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class HardwarePage : UserControl
{
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _lifetime;
    private bool _inventoryBusy, _gpuBusy;
    public HardwarePage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += async (_, _) => await RefreshGpuAsync();
        Loaded += async (_, _) => { _lifetime = new(); await RefreshInventoryAsync(); };
        Unloaded += (_, _) => { _timer.Stop(); _lifetime?.Cancel(); _lifetime?.Dispose(); _lifetime = null; };
    }
    private async Task RefreshInventoryAsync()
    {
        if (_inventoryBusy || _lifetime is null) return;
        _inventoryBusy = true;
        InventoryButton.IsEnabled = false;
        var token = _lifetime.Token;
        InventoryStatus.Text = "Reading Windows component inventory…";
        try
        {
            var rows = await HardwareInventoryService.ReadInventoryAsync(token);
            if (token.IsCancellationRequested || !IsLoaded) return;
            InventoryList.ItemsSource = rows;
            InventoryStatus.Text = rows.Count > 0 ? $"{rows.Count} component records • sampled {DateTime.Now:HH:mm:ss}" : "Inventory is unavailable on this device.";
        }
        catch (OperationCanceledException) { }
        catch { if (!token.IsCancellationRequested && IsLoaded) InventoryStatus.Text = "Inventory unavailable. Refresh to retry."; }
        finally { _inventoryBusy = false; InventoryButton.IsEnabled = true; }
    }
    private async Task RefreshGpuAsync()
    {
        if (_gpuBusy || _lifetime is null) return;
        _gpuBusy = true;
        var token = _lifetime.Token;
        GpuButton.IsEnabled = false;
        GpuStatus.Text = "Reading driver sensors…";
        try
        {
            var rows = await HardwareInventoryService.ReadNvidiaAsync(token);
            if (token.IsCancellationRequested || !IsLoaded) return;
            GpuList.ItemsSource = rows;
            GpuStatus.Text = rows.Count > 0 ? $"Last sampled {DateTime.Now:HH:mm:ss}" : "NVIDIA telemetry is unavailable; no supported driver sensor data returned.";
            if (rows.Count == 0) { LiveCheck.IsChecked = false; _timer.Stop(); }
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (!token.IsCancellationRequested && IsLoaded) { GpuList.ItemsSource = null; GpuStatus.Text = "Driver sensor read failed."; LiveCheck.IsChecked = false; }
        }
        finally { _gpuBusy = false; GpuButton.IsEnabled = true; }
    }
    private async void Inventory_Click(object sender, RoutedEventArgs e) => await RefreshInventoryAsync();
    private async void Gpu_Click(object sender, RoutedEventArgs e) => await RefreshGpuAsync();
    private async void Live_Changed(object sender, RoutedEventArgs e)
    {
        if (_timer is null || !IsLoaded) return;
        if (LiveCheck.IsChecked == true) { _timer.Start(); await RefreshGpuAsync(); } else _timer.Stop();
    }
}
