using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HarmanPCTools.Services;
using HarmanPCTools.Pages;

namespace HarmanPCTools;

public partial class MainWindow : Window
{
    private Button? _activeButton;
    private PerformanceWidget? _widget;
    private TrayIconService? _tray;
    private readonly bool _rememberNavigation;

    public MainWindow() : this(true) { }

    internal MainWindow(bool rememberNavigation)
    {
        _rememberNavigation = rememberNavigation;
        InitializeComponent();
        if (StoreEditionInfo.IsStoreBuild) Title = StoreEditionInfo.DisplayName + " • Titanium";
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        Closing += (_, e) =>
        {
            if (GameProfilesPage.Profiles.ActiveId is not null && !GameProfilesPage.Profiles.Stop())
            {
                if (MessageBox.Show("The session history could not be saved. Exit anyway?", "Harman PC Toolkit", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) e.Cancel = true;
            }
            if (!e.Cancel) _tray?.Disable();
        };
        Closed += (_, _) => { _widget?.Close(); _tray?.Dispose(); };
        var startPage = rememberNavigation && AppSettingsService.Current.OpenLastPageOnStartup
            ? AppSettingsService.Current.LastOpenedPage
            : "Home";
        var button = FindNavButton(startPage);
        NavigateTo(startPage, button);
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string tag)
            NavigateTo(tag, button);
    }

    public void NavigateTo(string tag)
    {
        Button? button = FindNavButton(tag);
        NavigateTo(tag, button);
    }

    public void NavigateTo(string tag, Button? button)
    {
        button ??= FindNavButton(tag);
        if (button is null) { tag = "Home"; button = HomeNav; }
        UserControl next;
        try
        {
            next = tag switch
        {
            "Home" => new HomePage(),
            "Performance" => new PerformancePage(),
            "Apps" => new AppsPage(),
            "StorageLab" => new StorageLabPage(),
            "GameProfiles" => new GameProfilesPage(),
            "Benchmarks" => new BenchmarkPage(),
            "Hardware" => new HardwarePage(),
            "Gaming" => new GamingPage(),
            "System" => new SystemPage(),
            "Cleanup" => new CleanupPage(),
            "Organizer" => new OrganizerPage(),
            "Tools" => new ToolsPage(),
            "Startup" => new StartupPage(),
            "Customize" => new CustomizePage(),
            "Fun" => new FunPage(),
            "Settings" => new SettingsPage(),
            "About" => new AboutPage(),
            _ => new HomePage()
            };
        }
        catch (Exception ex) when (ex is System.Windows.Markup.XamlParseException or InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            // Keep the current page and allow the user to retry; do not persist failed navigation.
            MessageBox.Show("This page could not be opened. Try again or return to Overview.", "Harman PC Toolkit", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        PageHost.Content = next;
        SetActive(button);
        PageNameText.Text = tag switch { "Home" => "Overview", "GameProfiles" => "Game Profiles", "StorageLab" => "Storage Lab", "Apps" => "App Inventory", _ => tag };
        if (_rememberNavigation) AppSettingsService.SetLastOpenedPage(tag);
    }

    private Button? FindNavButton(string tag) => tag switch
    {
        "Home" => HomeNav,
        "Performance" => PerformanceNav,
        "Apps" => AppsNav,
        "StorageLab" => StorageLabNav,
        "GameProfiles" => GameProfilesNav,
        "Benchmarks" => BenchmarksNav,
        "Hardware" => HardwareNav,
        "Gaming" => GamingNav,
        "System" => SystemNav,
        "Cleanup" => CleanupNav,
        "Organizer" => OrganizerNav,
        "Tools" => ToolsNav,
        "Startup" => StartupNav,
        "Customize" => CustomizeNav,
        "Fun" => FunNav,
        "Settings" => SettingsNav,
        "About" => AboutNav,
        _ => null
    };

    private void Search_Click(object sender, RoutedEventArgs e) => OpenSearch();

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            OpenSearch();
        }
    }

    private void OpenSearch()
    {
        var search = new ToolSearchWindow { Owner = this };
        if (search.ShowDialog() == true && search.SelectedPage is { } page)
            NavigateTo(page);
    }

    private void Titanium_Click(object sender, RoutedEventArgs e) => ThemeService.ApplyTheme(ThemeService.Themes[0]);

    private void Widget_Click(object sender, RoutedEventArgs e) => ShowPerformanceWidget();

    public void ShowPerformanceWidget()
    {
        if (_widget is not null) { _widget.Activate(); return; }
        try
        {
            _tray ??= new TrayIconService(this, ShowPerformanceWidget);
            _tray.Enable();
        }
        catch { /* The widget is still useful when the system tray is unavailable. */ }
        _widget = new PerformanceWidget(
            () => { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); NavigateTo("Performance"); },
            () => _tray?.Disable());
        _widget.Closed += (_, _) => _widget = null;
        _widget.Show();
    }

    private void SetActive(Button button)
    {
        if (_activeButton is not null)
            _activeButton.Style = (Style)FindResource("NavButton");

        button.Style = (Style)FindResource("NavButtonActive");
        _activeButton = button;
    }
}
