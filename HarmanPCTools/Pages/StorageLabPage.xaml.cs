using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class StorageLabPage : UserControl
{
    private string? _folder;
    private CancellationTokenSource? _scan;
    public StorageLabPage()
    {
        InitializeComponent();
        Unloaded += (_, _) => _scan?.Cancel();
    }
    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select a local folder to inspect", Multiselect = false };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        _folder = dialog.FolderName;
        FolderText.Text = _folder;
        ScanButton.IsEnabled = true;
        TotalText.Text = CountText.Text = DuplicateText.Text = "—";
        LargeList.ItemsSource = CategoryList.ItemsSource = DuplicateList.ItemsSource = null;
        ScanStatus.Text = "Ready. Choose Scan folder to start.";
    }
    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_scan is not null || _folder is null) return;
        var root = _folder;
        bool duplicates = DuplicateCheck.IsChecked == true;
        using var cancellation = new CancellationTokenSource();
        _scan = cancellation;
        ChooseButton.IsEnabled = ScanButton.IsEnabled = DuplicateCheck.IsEnabled = false;
        CancelButton.IsEnabled = true;
        ScanStatus.Text = "Inspecting folder…";
        TotalText.Text = CountText.Text = DuplicateText.Text = "—";
        LargeList.ItemsSource = CategoryList.ItemsSource = DuplicateList.ItemsSource = null;
        var progress = new Progress<string>(message => { if (ReferenceEquals(_scan, cancellation) && !cancellation.IsCancellationRequested && IsLoaded) ScanStatus.Text = message; });
        try
        {
            var result = await Task.Run(() => StorageAnalyzerService.Scan(root, duplicates, cancellation.Token, progress), cancellation.Token);
            if (cancellation.IsCancellationRequested || !IsLoaded) return;
            TotalText.Text = CleanupService.FormatBytes(result.TotalBytes);
            CountText.Text = result.FilesScanned.ToString("N0");
            DuplicateText.Text = duplicates ? result.Duplicates.Count.ToString("N0") : "Not scanned";
            CategoryList.ItemsSource = result.Categories;
            LargeList.ItemsSource = result.Largest;
            DuplicateList.ItemsSource = result.Duplicates;
            ScanStatus.Text = $"{(result.Limited ? "Partial results: scan budget reached." : "Scan complete.")} {result.Skipped:N0} inaccessible, changed or linked entries skipped." + (duplicates ? " Duplicate list capped at 100 groups." : "");
        }
        catch (OperationCanceledException) { if (IsLoaded) ScanStatus.Text = "Scan cancelled. No files changed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        { if (IsLoaded) ScanStatus.Text = "Folder could not be inspected. Choose an accessible local folder."; }
        finally
        {
            _scan = null;
            ChooseButton.IsEnabled = ScanButton.IsEnabled = DuplicateCheck.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => _scan?.Cancel();
    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (LargeList.SelectedItem is not StorageFile file || !File.Exists(file.Path) || !StorageAnalyzerService.IsLocalPlainPath(file.Path)) return;
        try
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false };
            start.ArgumentList.Add("/select," + file.Path);
            Process.Start(start)?.Dispose();
        }
        catch { ScanStatus.Text = "Explorer could not open the selected path."; }
    }
}
