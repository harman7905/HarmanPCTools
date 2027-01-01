using System.Windows;
using System.Windows.Controls;
using HarmanPCTools.Services;

namespace HarmanPCTools.Pages;

public partial class AppsPage : UserControl
{
    private IReadOnlyList<InstalledApp> _apps = [];
    private bool _busy;
    public AppsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await RefreshAsync();
    }
    private async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        RefreshButton.IsEnabled = false;
        AppStatus.Text = "Reading Windows registered applications…";
        try
        {
            _apps = await Task.Run(InstalledAppsService.Read);
            if (IsLoaded) ApplyFilter();
        }
        catch { if (IsLoaded) AppStatus.Text = "App inventory unavailable. Try refreshing."; }
        finally { _busy = false; RefreshButton.IsEnabled = true; }
    }
    private void ApplyFilter()
    {
        if (AppGrid is null || SearchText is null || SizeCheck is null || AppStatus is null || _busy && !IsLoaded) return;
        var filtered = InstalledAppsService.Filter(_apps, SearchText.Text, SizeCheck.IsChecked == true);
        AppGrid.ItemsSource = filtered;
        AppStatus.Text = $"{filtered.Count:N0} of {_apps.Count:N0} registered entries";
    }
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
    private void Search_Changed(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void Sort_Changed(object sender, RoutedEventArgs e) => ApplyFilter();
    private void Manage_Click(object sender, RoutedEventArgs e) => WindowsToolsService.OpenSettings("ms-settings:appsfeatures", "Installed apps");
}
