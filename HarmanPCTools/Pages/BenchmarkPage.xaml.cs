using System.Windows;
using System.Windows.Controls;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;
public partial class BenchmarkPage : UserControl
{
    private CancellationTokenSource? _run;
    public BenchmarkPage()
    {
        InitializeComponent();
        Unloaded += (_, _) => _run?.Cancel();
    }
    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (_run is not null) return;
        using var cancellation = new CancellationTokenSource();
        _run = cancellation;
        RunButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        HashText.Text = CopyText.Text = "—";
        BenchmarkStatus.Text = "Preparing buffers…";
        var progress = new Progress<string>(message => { if (_run == cancellation && !cancellation.IsCancellationRequested && IsLoaded) BenchmarkStatus.Text = message; });
        try
        {
            var result = await Task.Run(() => BenchmarkService.Run(cancellation.Token, progress), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsLoaded) return;
            HashText.Text = $"{result.HashMiBPerSecond:N0} MiB/s";
            CopyText.Text = $"{result.CopyMiBPerSecond:N0} MiB/s";
            History.Items.Insert(0, $"{result.CompletedAt:HH:mm:ss}     CPU {result.HashMiBPerSecond:N0} MiB/s     Memory {result.CopyMiBPerSecond:N0} MiB/s");
            while (History.Items.Count > 5) History.Items.RemoveAt(History.Items.Count - 1);
            BenchmarkStatus.Text = "Complete • measured on this PC";
        }
        catch (OperationCanceledException) { if (IsLoaded) BenchmarkStatus.Text = "Cancelled."; }
        catch { if (IsLoaded) BenchmarkStatus.Text = "Benchmark unavailable. Try again when the PC is idle."; }
        finally { _run = null; RunButton.IsEnabled = true; CancelButton.IsEnabled = false; }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => _run?.Cancel();
}
