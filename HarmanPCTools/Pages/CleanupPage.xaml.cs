using System.Windows;
using System.Windows.Controls;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class CleanupPage : UserControl
{
    private readonly CleanupService _cleanup = new();
    private bool _busy;

    public CleanupPage()
    {
        InitializeComponent();
        TempPathText.Text = _cleanup.CanClean ? _cleanup.UserTempPath : "Custom or linked temp path: use Windows Storage Settings." ;
        Loaded += async (_, _) => await ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (_busy) return;
        _busy = true;
        ScanButton.IsEnabled = CleanButton.IsEnabled = false;
        TempSizeText.Text = "Calculating…";
        try { TempSizeText.Text = _cleanup.CanClean ? CleanupService.FormatBytes(await Task.Run(_cleanup.CalculateTempSize)) : "Unavailable"; }
        catch { TempSizeText.Text = "Unavailable"; }
        finally { _busy = false; ScanButton.IsEnabled = true; CleanButton.IsEnabled = _cleanup.CanClean; }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async void Clean_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !_cleanup.CanClean) return;
        MessageBoxResult result = MessageBox.Show(
            "Move eligible temporary files older than 24 hours to the Recycle Bin?\n\nLinked, system and inaccessible files are skipped. Windows may prompt separately for items it cannot recycle.",
            "Harman PC Toolkit",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        int count = _cleanup.DeleteUserTempFiles(out long freedBytes);
        await ScanAsync();

        MessageBox.Show(
            $"Cleanup finished.\n\nItems removed: {count}\nLogical file size moved: {CleanupService.FormatBytes(freedBytes)}",
            "Harman PC Toolkit");
    }

    private void Storage_Click(object sender, RoutedEventArgs e) =>
        WindowsToolsService.OpenSettings("ms-settings:storagesense", "Storage Settings");

    private void DiskCleanup_Click(object sender, RoutedEventArgs e) =>
        WindowsToolsService.Open("cleanmgr.exe");
}
